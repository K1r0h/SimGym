using System;
using System.Collections.Generic;
using System.Linq;
using AnoMech.Core.EnemyActions;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.SimObjects;
using AnoMech.Core.UserActions;
using static AnoMech.Core.EnemyActions.EnemyActionEffects;
using static AnoMech.Core.EnemyActions.Targets;
using static AnoMech.Core.EnemyActions.Severity;
using static AnoMech.Scenarios.Tea.TeaConstants;

namespace AnoMech.Scenarios.Tea;

public static class TeaActions
{
    private static readonly VulnSpec MagicallyVulnerable = VulnerableTo(StatusId.MagicVulnerabilityUp).VulnerableTo(StatusId.VulnerabilityUp);
    private static readonly VulnSpec PhysicallyVulnerable = VulnerableTo(StatusId.PhysicalVulnerabilityUp).VulnerableTo(StatusId.VulnerabilityUp);

    // Water Resistance Down II makes the next water hit lethal; a tank lives through it on an invuln, which only
    // tank mitigation checks see.
    private static readonly VulnSpec TankWater = VulnerableTo(StatusId.WaterResistanceDownII, 1f);
    private static readonly VulnSpec Water = VulnerableTo(StatusId.WaterResistanceDownII);
    private static readonly IEnemyActionEffect WaterResistanceDown = ApplyStatus(StatusId.WaterResistanceDownII, 4f);

    private static readonly AreaSpec ProteanCone = new() { CastTypeOverride = CastType.Cone, Size = MathF.PI / 12f };

    // Lethal, though a tank lives through it on an invuln.
    private static IEnemyActionEffect LethalShortOfAnInvuln(VulnSpec spec)
        => new TankOrOtherEffect(LethalShortOfInvuln(spec), Damage(spec, Lethal));

    private static IEnemyActionEffect WaterDamage(Severity? severity = null)
        => new TankOrOtherEffect(Damage(TankWater, severity), Damage(Water, severity));

    // The mitigation asked of a human tank comes from each hit's size in real pulls on level 80 sync, before
    // mitigation and on 46.5k HP, less a little: the sim has no healers' shields or party mitigation to help. A tank
    // who lives through a hit at full HP with nothing up isn't asked for any.

    // -- P1 --
    public static readonly EnemyAction LivingLiquidAttack = AutoAttack(ActionId.LivingLiquidAttack, 0.52f);
    public static readonly EnemyAction LiquidHandAttack = AutoAttack(ActionId.LiquidHandAttack, 0.53f);
    public static readonly EnemyAction JagdDollAttack = AutoAttack(ActionId.JagdDollAttack, 0.52f);

    // Both cleaves are 90° wide: their tank takes them, anyone else in one dies. Each is about 25.7k, 55% of a tank's
    // HP: real tanks live through one at full HP on nothing, but an auto-attack of about 23% lands on each side of it,
    // which comes to 101%. The sim doesn't add hits up, so any one button is asked here instead.
    private static readonly Severity Swipe = TankBuster.MinMit(0.1f);

    public static readonly EnemyAction FluidSwing = new(ActionId.FluidSwing)
    {
        Cast = new() { AnimationLock = 2.1f },
        Area = new() { Size = MathF.PI / 4f },
        Effects = [On(OnlyCastTarget, Damage(Swipe), WaterResistanceDown), On(ExceptCastTarget, Damage(Lethal))],
        Timing = new() { ImpactDelay = 0.80f },
    };

    public static readonly EnemyAction FluidStrike = new(ActionId.FluidStrike)
    {
        Cast = new() { AnimationLock = 2.1f },
        Area = new() { Size = MathF.PI / 4f },
        Effects = [On(OnlyCastTarget, Damage(Swipe), WaterResistanceDown), On(ExceptCastTarget, Damage(Lethal))],
        Timing = new() { ImpactDelay = 0.78f },
    };

    // On the tank Fluid Swing has just hit: the two come to about 51k, 1.1x a tank's HP. Any one button.
    public static readonly EnemyAction FluidStrikeOnFluidSwing = FluidStrike with
    {
        Effects = [On(OnlyCastTarget, Damage(Swipe), WaterResistanceDown), On(ExceptCastTarget, Damage(Lethal))],
        DeathExplanation = "took Fluid Swing and Fluid Strike together",
    };

    public static readonly EnemyAction Cascade = Raidwide(ActionId.Cascade, 4.1f, 1.60f) with { Effects = [WaterDamage()] };

    // What it does is the damage check's to say.
    public static readonly EnemyAction CascadeEnrage = Visual(ActionId.CascadeEnrage, 4.1f);

    // The real damage grows with the gap between Living Liquid's and Liquid Hand's HP; both stay at 100% here.
    public static readonly EnemyAction HandOfPain = Raidwide(ActionId.HandOfPain, 2.1f, 1.27f);

    public static readonly EnemyAction HandOfParting = Raidwide(ActionId.HandOfParting, 2.1f, 0.99f);
    public static readonly EnemyAction HandOfPrayer = Raidwide(ActionId.HandOfPrayer, 2.1f, 0.94f);

    // Wrong spacing hits everyone for about 80k, past anyone's HP.
    public static readonly EnemyAction HandOfPartingApart = HandOfParting with
    {
        Effects = [Damage(Lethal)],
        DeathExplanation = "Living Liquid and Liquid Hand were apart",
    };

    public static readonly EnemyAction HandOfPrayerTogether = HandOfPrayer with
    {
        Effects = [Damage(Lethal)],
        DeathExplanation = "Living Liquid and Liquid Hand were together",
    };

    // Lethal short of an invuln, under which the MT may take the first one and still be thrown 30y.
    public static readonly EnemyAction ProteanWaveTornadoVisible = new(ActionId.ProteanWaveTornadoVisible)
    {
        Cast = new() { AnimationLock = 2.1f },
        Area = ProteanCone,
        Effects = [LethalShortOfAnInvuln(Water), WaterResistanceDown, Knockback(KnockbackId.ProteanWave, ignoresKbi: false)],
        Timing = new() { ImpactDelay = 1.10f },
    };

    // Kills everyone it hits, so the real cast's knockback is left out.
    public static readonly EnemyAction ProteanWaveBossVisible = ProteanWaveTornadoVisible with
    {
        ActionId = ActionId.ProteanWaveBossVisible,
        Effects = [Damage(Water, Lethal)],
    };

    public static readonly EnemyAction ProteanWaveHelperVisible = ProteanWaveBossVisible with
    {
        ActionId = ActionId.ProteanWaveHelperVisible,
        Cast = new() { AnimationLock = 1.9f },
    };

    public static readonly EnemyAction ProteanWaveTornadoInvisible = Protean(ActionId.ProteanWaveTornadoInvisible, 2.1f, 0.78f);
    // Living Liquid's shadow of its own cast cone kills like the cast one, without the knockback.
    public static readonly EnemyAction ProteanWaveBossInvisible = Protean(ActionId.ProteanWaveBossInvisible, 3.1f, 0.82f) with
    {
        Effects = [Damage(Water, Lethal), WaterResistanceDown],
    };

    // Each goes at one of the four closest: they take it, anyone else in it dies.
    public static readonly EnemyAction ProteanWaveHelperInvisible = Protean(ActionId.ProteanWaveHelperInvisible, 1.9f, 0.80f) with
    {
        Effects = [On(OnlyCastTarget, WaterDamage(), WaterResistanceDown), On(ExceptCastTarget, Damage(Lethal))],
    };

    // The holder's own 9,999,999 to everyone within 8y of them, holder first, going off with the Exhaust that
    // overloads it.
    public static readonly EnemyAction ExhaustOverload = new(ActionId.ExhaustOverload)
    {
        Cast = new() { AnimationLock = 0.6f },
        Area = new() { AdjustTargets = Picked((ctx, hits) => [ctx.Caster, .. hits]) },
        Effects = [Damage(Lethal)],
        Timing = new() { ImpactDelay = 0.49f },
        DeathExplanation = "a second Luminous Aetheroplasm went off",
    };

    // A second Luminous Aetheroplasm sets its holder off.
    public static readonly EnemyAction Exhaust = new(ActionId.Exhaust)
    {
        Cast = new() { AnimationLock = 0.6f },
        Effects = [Damage(), new LuminousOverloadEffect(ExhaustOverload)],
        Timing = new() { ImpactDelay = 0.62f },
    };

    // The fed doll goes down with it.
    public static readonly EnemyAction ReducibleComplexity = Raidwide(ActionId.ReducibleComplexity, 2.1f, 0.93f) with
    {
        Effects = [Damage(), DefeatCaster()],
    };

    // A doll fed at 25% HP or more hits everyone past anyone's HP, harder the more HP it has.
    public static readonly EnemyAction ReducibleComplexityTooHigh = ReducibleComplexity with
    {
        Effects = [Damage(Lethal), DefeatCaster()],
        DeathExplanation = "A Jagd Doll was fed at 25% HP or more",
    };

    public static readonly EnemyAction Pressurize = Visual(ActionId.Pressurize, 2.1f);

    // Touching an Embolus wipes the raid.
    public static readonly EnemyAction Outburst = new(ActionId.Outburst)
    {
        Cast = new() { AnimationLock = 2.1f },
        Effects = [Damage(Water, Lethal)],
        Timing = new() { ImpactDelay = 0.58f },
    };

    // Lethal: a hit nobody should take.
    public static readonly EnemyAction Sluice = new(ActionId.Sluice)
    {
        Cast = new() { AnimationLock = 1.1f },
        Effects = [Damage(Water, Lethal)],
        Timing = new() { ImpactDelay = 0.84f }, // TODO: verify with replay
    };

    public static readonly EnemyAction Splash = Raidwide(ActionId.Splash, 1.1f, 0.54f) with { Effects = [WaterDamage()] };

    // Its holder takes it, about 39k, 84% of a tank's HP; anyone else within 6y dies short of an invuln.
    public static readonly EnemyAction Drainage = new(ActionId.Drainage)
    {
        Cast = new() { AnimationLock = 1.1f },
        Effects = [On(OnlyCastTarget, Damage(TankWater, TankBuster)), On(ExceptCastTarget, LethalShortOfAnInvuln(VulnSpec.None))],
        Timing = new() { ImpactDelay = 0.51f },
    };

    public static readonly EnemyAction LiquidGaol = Visual(ActionId.LiquidGaol, 2.1f);

    // -- Limit Cut --
    public static readonly EnemyAction HawkBlaster = new(ActionId.HawkBlaster)
    {
        Cast = new() { AnimationLock = 1.1f },
        Effects = [Damage(Lethal)],
        Timing = new() { ImpactDelay = 0.63f },
    };

    public static readonly EnemyAction AlphaSword = new(ActionId.AlphaSword)
    {
        Cast = new() { AnimationLock = 1.5f },
        Area = new() { Size = MathF.PI / 4f },
        Effects =
        [
            Damage(PhysicallyVulnerable), 
            ApplyStatus(StatusId.MagicVulnerabilityUp, 10f, amplitude: 88),
            ApplyStatus(StatusId.PhysicalVulnerabilityUp, 17f, amplitude: 88),
            Knockback(KnockbackId.AlphaSword, ignoresKbi: false),
        ],
        Timing = new() { ImpactDelay = 0.31f },
    };

    public static readonly EnemyAction SuperBlasstyCharge = new(ActionId.SuperBlasstyCharge)
    {
        Cast = new() { AnimationLock = 2.1f },
        Effects =
        [
            Damage(PhysicallyVulnerable),
            ApplyStatus(StatusId.MagicVulnerabilityUp, 10f, amplitude: 88),
            ApplyStatus(StatusId.PhysicalVulnerabilityUp, 17f, amplitude: 88),
            On(NotFacingCaster, Knockback(KnockbackId.SuperBlasstyCharge, ignoresKbi: false)),
        ],
        Timing = new() { ImpactDelay = 0.53f },
    };

    public static readonly EnemyAction JKick = new(ActionId.JKick)
    {
        Cast = new() { AnimationLock = 3.1f },
        Effects = [Damage()],
        Timing = new() { ImpactDelay = 1.16f },
    };

    public static readonly EnemyAction EyeOfTheChakram = new(ActionId.EyeOfTheChakram)
    {
        Cast = new() { AnimationLock = 2.1f },
        Effects = [Damage(Lethal)],
        Timing = new() { ImpactDelay = 1.15f },
    };

    // A player standing in both stacks: retail kills everyone in both stacks. Simplified here to kill
    // only that player.
    public static readonly EnemyAction Enumeration = new(ActionId.Enumeration)
    {
        Cast = new() { AnimationLock = 1.1f },
        Area = new() { AdjustTargets = Targets.Enumeration(3) },
        Effects = [Damage(Lethal)],
        Timing = new() { ImpactDelay = 0.62f },
        DeathExplanation = "an Enumeration takes exactly 3, and nobody in both",
    };

    public static readonly EnemyAction SuperJumpHit = new(ActionId.SuperJumpHit)
    {
        Cast = new() { AnimationLock = 2.1f, FaceTarget = false },
        Effects = [On(OnlyCastTarget, Damage()), On(ExceptCastTarget, Damage(Lethal))],
        Timing = new() { ImpactDelay = 0.98f },
    };

    // UNVERIFIED: 90 degrees wide.
    public static readonly EnemyAction ApocalypticRayHit = new(ActionId.ApocalypticRayHit)
    {
        Cast = new() { AnimationLock = 1.1f },
        Area = new() { Size = MathF.PI / 4f },
        Effects = [Damage(Lethal)],
        Timing = new() { ImpactDelay = 0.18f },
    };

    // -- Boss-body casts --
    public static readonly EnemyAction WormholeFormation = BodyCast(ActionId.WormholeFormation, 3.1f);
    public static readonly EnemyAction LinkUp = BodyCast(ActionId.LinkUp, 2.1f);
    public static readonly EnemyAction VoidOfRepentance = BodyCast(ActionId.VoidOfRepentance, 2.1f);
    public static readonly EnemyAction SuperJump = BodyCast(ActionId.SuperJump, 0.2f);
    public static readonly EnemyAction ApocalypticRay = BodyCast(ActionId.ApocalypticRay, 7.1f);
    public static readonly EnemyAction MissileCommand = BodyCast(ActionId.MissileCommand, 3.1f);

    private static EnemyAction BodyCast(uint actionId, float animationLock) => new(actionId)
    {
        Cast = new() { AnimationLock = animationLock },
        Effects = [Unknown3D()],
    };

    public static readonly EnemyAction LimitCutP3 = new(ActionId.LimitCutP3)
    {
        Cast = new() { AnimationLock = 3.1f },
        Timing = new() { ImpactDelay = 0.97f },
        Effects = [SetCasterAnimationState(1, 1)],
    };

    public static readonly EnemyAction SacramentWormhole = new(ActionId.SacramentWormhole)
    {
        Cast = new() { AnimationLock = 2.1f },
        Effects = [Damage(Lethal)],
        Timing = new() { ImpactDelay = 0.6f },
    };

    // It knocks back; UNVERIFIED that it does so only when the target isn't facing Cruise Chaser.
    public static readonly EnemyAction SuperBlasstyChargeP3 = SuperBlasstyCharge with
    {
        ActionId = ActionId.SuperBlasstyChargeP3,
        Cast = new() { AnimationLock = 1.7f },
    };

    public static readonly EnemyAction Confession = new(ActionId.Confession)
    {
        Cast = new() { AnimationLock = 1.1f },
        Effects = [Damage(Lethal)],
        Timing = new() { ImpactDelay = 0.6f },
        DeathExplanation = "a wormhole nobody soaked",
    };

    public static readonly EnemyAction Repentance1 = Repentance(ActionId.Repentance1);
    public static readonly EnemyAction Repentance2 = Repentance(ActionId.Repentance2);
    public static readonly EnemyAction Repentance3 = Repentance(ActionId.Repentance3);

    private static EnemyAction Repentance(uint actionId) => new(actionId)
    {
        Cast = new() { AnimationLock = 1.1f },
        Effects =
        [
            Damage(MagicallyVulnerable),
            ApplyStatus(StatusId.MagicVulnerabilityUp, 10f, amplitude: 88),
            ApplyStatus(StatusId.VulnerabilityUp, 3f, amplitude: 88),
        ],
        Timing = new() { ImpactDelay = 0.15f },
    };
    
    public static readonly EnemyAction IncineratingHeat = new(ActionId.IncineratingHeat)
    {
        Cast = new() { AnimationLock = 2.1f, FaceTarget = false },
        Effects = [Damage(split: Distribution.Stack(8))],
        Timing = new() { ImpactDelay = 1.10f },
    };

    // -- P2 --
    public static readonly EnemyAction CruiseChaserAttack = AutoAttack(ActionId.CruiseChaserAttack, 0.53f);

    public static readonly EnemyAction BruteJusticeAttack = AutoAttack(ActionId.BruteJusticeAttack, 0.80f);

    public static readonly EnemyAction Whirlwind = Raidwide(ActionId.Whirlwind, 3.1f, 1.24f);

    // With the Plasma Shield still standing Cruise Chaser hits with Damage Up, past anyone's HP.
    public static readonly EnemyAction WhirlwindEmpowered = Whirlwind with
    {
        Effects = [Damage(Lethal)],
        DeathExplanation = "the Plasma Shield was still up",
    };

    public static readonly EnemyAction JudgmentNisi = Visual(ActionId.JudgmentNisi, 2.1f);

    public static readonly EnemyAction OpticalSight = Visual(ActionId.OpticalSight, 4.1f);

    public static readonly EnemyAction Photon = Visual(ActionId.Photon, 3.1f);

    public static readonly EnemyAction Verdict = Visual(ActionId.Verdict, 2.1f);

    public static readonly EnemyAction LimitCutP2 = Visual(ActionId.LimitCutP2, 3.1f);

    public static readonly EnemyAction Flarethrower = Visual(ActionId.Flarethrower, 0.2f);

    // Sets everyone's HP to 1, which the sim has no HP to show.
    public static readonly EnemyAction PhotonHit = new(ActionId.PhotonHit)
    {
        Cast = new() { AnimationLock = 0.6f },
        Effects = [Damage(Harmless)],
        Timing = new() { ImpactDelay = 0.62f },
    };

    public static readonly EnemyAction HawkBlasterP2 = LethalCircle(ActionId.HawkBlasterP2);

    // 90 degrees wide. Nobody stands in it in real clears, its bait included.
    public static readonly EnemyAction SpinCrusher = new(ActionId.SpinCrusher)
    {
        Cast = new() { AnimationLock = 3.1f },
        Area = new() { Size = MathF.PI / 4f },
        Effects = [Damage(Lethal)],
        Timing = new() { ImpactDelay = 0.5f },
    };

    private static readonly VulnSpec WaterTwice = VulnerableTo(StatusId.WaterResistanceDownIIP2);

    private static readonly VulnSpec LightningTwice = VulnerableTo(StatusId.LightningResistanceDownII);

    public static readonly EnemyAction CrashingWave = new(ActionId.CrashingWave)
    {
        Cast = new() { AnimationLock = 2.1f },
        Effects = [Damage(WaterTwice, split: Distribution.Stack(3))],
        Timing = new() { ImpactDelay = 0.6f },
    };

    public static readonly EnemyAction CrashingThunder = new(ActionId.CrashingThunder)
    {
        Cast = new() { AnimationLock = 2.1f },
        Effects = [Damage(LightningTwice, split: Distribution.Exactly(2))],
        Timing = new() { ImpactDelay = 0.6f },
    };

    // Its target and anyone within 6y of them. UNVERIFIED: the animation lock.
    public static readonly EnemyAction DrainageP2 = new(ActionId.DrainageP2)
    {
        Cast = new() { AnimationLock = 0.6f },
        Effects = [Damage(Lethal)],
        Timing = new() { ImpactDelay = 0.49f },
        DeathExplanation = "stood too near a Liquid Rage as it woke",
    };

    // A holder gone before the stack wipes the party.
    public static readonly EnemyAction PunishingWave = Raidwide(ActionId.PunishingWave, 1.1f, 0.6f) with
    {
        Effects = [Damage(Lethal)],
        DeathExplanation = "Compressed Water's holder died before its stack",
    };

    public static readonly EnemyAction PunishingThunder = PunishingWave with
    {
        ActionId = ActionId.PunishingThunder,
        DeathExplanation = "Compressed Lightning's holder died before its stack",
    };

    public static readonly EnemyAction EarthMissile = LethalCircle(ActionId.EarthMissile);

    public static readonly EnemyAction HiddenMinefield = LethalCircle(ActionId.HiddenMinefield);

    // The marked tank alone.
    public static readonly EnemyAction EarthMissileIce = new(ActionId.EarthMissileIce)
    {
        Cast = new() { AnimationLock = 1.1f },
        Effects = [On(OnlyCastTarget, Damage()), On(ExceptCastTarget, Damage(Lethal))],
        Timing = new() { ImpactDelay = 0.62f },
    };

    // A tank walking onto a mine takes it on mitigation: the pair comes to about 1.55x a tank's HP
    // before it. Anyone else in reach dies.
    public static readonly EnemyAction HiddenMine = new(ActionId.HiddenMine)
    {
        Cast = new() { AnimationLock = 1.1f },
        Effects = [Damage(TankBuster.MinMit(0.36f))],
        Timing = new() { ImpactDelay = 0.31f },
    };

    // A real party mostly dies to a mine left alone, tanks aside; the sim takes everyone.
    public static readonly EnemyAction HiddenMineShrapnel = Raidwide(ActionId.HiddenMineShrapnel, 1.1f, 0.6f) with
    {
        Effects = [Damage(Lethal)],
        DeathExplanation = "a Hidden Mine nobody popped",
    };

    // UNVERIFIED: 90 degrees wide. Its bait takes Fire Resistance Down II, and anyone else in it dies.
    public static readonly EnemyAction FlarethrowerCone = new(ActionId.FlarethrowerCone)
    {
        Cast = new() { AnimationLock = 2.1f },
        Area = new() { Size = MathF.PI / 4f },
        Effects =
        [
            On(OnlyCastTarget, Damage(VulnerableTo(StatusId.FireResistanceDownII)), ApplyStatus(StatusId.FireResistanceDownII, 6f)),
            On(ExceptCastTarget, Damage(Lethal)),
        ],
        Timing = new() { ImpactDelay = 0.85f },
    };

    public static readonly EnemyAction PropellerWind = new(ActionId.PropellerWind)
    {
        Cast = new() { AnimationLock = 3.1f },
        Effects = [Damage(Lethal)],
        Timing = new() { ImpactDelay = 0.6f },
        DeathExplanation = "Cruise Chaser could see them past the Gelid Gaol",
    };

    public static readonly EnemyAction Gavel = Raidwide(ActionId.Gavel, 2.1f, 1.32f);

    // A player's own: on touching a different nisi, or for everyone once Gavel finds one wrong.
    public static readonly EnemyAction FinalSentence = new(ActionId.FinalSentence)
    {
        Cast = new() { AnimationLock = 0.1f },
        Effects = [Damage(Lethal)],
        Timing = new() { ImpactDelay = 0.8f },
    };

    // Shared by the two tanks, about 43k each: 92% of a tank's HP.
    public static readonly EnemyAction DoubleRocketPunch = new(ActionId.DoubleRocketPunch)
    {
        Cast = new() { AnimationLock = 2.1f },
        Effects = [Damage(TankBuster, split: Distribution.Stack(2))],
        Timing = new() { ImpactDelay = 1.11f },
    };

    // Its farthest player takes it; anyone it lands on beside them dies. UNVERIFIED in P2: the animation lock.
    // The leap plays from where he stood; the server moves him onto the spot this long after.
    public const float SuperJumpLands = 0.93f;

    public static readonly EnemyAction SuperJumpLanding = new(ActionId.SuperJumpLanding)
    {
        Cast = new() { AnimationLock = 2.1f, FaceTarget = false },
        Effects = [On(OnlyCastTarget, Damage()), On(ExceptCastTarget, Damage(Lethal))],
        Timing = new() { ImpactDelay = 0.98f },
    };

    // UNVERIFIED: the animation lock.
    public static readonly EnemyAction SevereContamination = Raidwide(ActionId.SevereContamination, 2.1f, 0.49f) with
    {
        Effects = [Damage(Lethal)],
        DeathExplanation = "a Liquid Rage was left standing",
    };

    // The slowest real kill beats them inside the last 0.3s, so they stay cancellable until they go out.
    public static readonly EnemyAction FinalSentenceEnrage = Visual(ActionId.FinalSentenceEnrage, 2.1f) with { Timing = AsItGoesOut };

    public static readonly EnemyAction EternalDarknessP2 = Visual(ActionId.EternalDarknessP2, 2.1f) with { Timing = AsItGoesOut };

    private static TimingSpec AsItGoesOut => new() { ResolveSnapshotOffset = CastSpec.ActionEffectOffset };

    private static EnemyAction LethalCircle(uint actionId) => new(actionId)
    {
        Cast = new() { AnimationLock = 1.1f },
        Effects = [Damage(Lethal)],
        Timing = new() { ImpactDelay = 0.5f },
    };

    // -- Temporal Stasis --
    public static readonly EnemyAction TemporalStasis = Visual(ActionId.TemporalStasis, 5.1f);

    // UNVERIFIED: 90 degrees wide. Cruise Chaser fires it on himself along his facing, having turned to
    // `bait`: the bait takes it unless a Flarethrower already burnt them, and anyone else in it dies.
    public static EnemyAction AlphaSwordP3(SimCharacter bait) => new(ActionId.AlphaSwordP3)
    {
        Cast = new() { AnimationLock = 1.1f },
        Area = new() { Size = MathF.PI / 4f },
        Effects =
        [
            On(Only(bait), Damage(PhysicallyVulnerable.VulnerableTo(StatusId.FireResistanceDownII)), ApplyStatus(StatusId.MagicVulnerabilityUp, 5f), ApplyStatus(StatusId.PhysicalVulnerabilityUp, 5f)),
            On(AllBut(bait), Damage(Lethal)),
        ],
        Timing = new() { ImpactDelay = 0.3f },
    };

    // About 90 degrees wide: everyone in it takes it, and a second one on its Fire Resistance Down II kills.
    public static readonly EnemyAction FlarethrowerP3 = new(ActionId.FlarethrowerP3)
    {
        Cast = new() { AnimationLock = 2.1f },
        Area = new() { Size = MathF.PI / 4f },
        Effects = [Damage(MagicallyVulnerable.VulnerableTo(StatusId.FireResistanceDownII)), ApplyStatus(StatusId.FireResistanceDownII, 6f)],
        Timing = new() { ImpactDelay = 0.8f },
    };

    // Brute Justice fires it on himself along his facing, having turned to `bait`: the bait takes
    // it, and anyone else in it dies.
    public static EnemyAction FlarethrowerStasis(SimCharacter bait) => FlarethrowerP3 with
    {
        Effects =
        [
            On(Only(bait), Damage(MagicallyVulnerable.VulnerableTo(StatusId.FireResistanceDownII)), ApplyStatus(StatusId.FireResistanceDownII, 6f)),
            On(AllBut(bait), Damage(Lethal)),
        ],
    };

    public static readonly EnemyAction PlaintOfSeverity = new(ActionId.PlaintOfSeverity)
    {
        Cast = new() { AnimationLock = 1.1f },
        Effects = [Damage(MagicallyVulnerable), ApplyStatus(StatusId.MagicVulnerabilityUp, 4f), ApplyStatus(StatusId.PhysicalVulnerabilityUp, 11f)],
        Timing = new() { ImpactDelay = 0.66f },
    };

    // On a tethered pair alone: `shown` damage each, or both die when `broken` says how the pair broke
    // its tether's rule.
    public static EnemyAction PlaintOfSurety(SimCharacter first, SimCharacter second, string? broken, uint shown = 1) => new(ActionId.PlaintOfSurety)
    {
        Cast = new() { AnimationLock = 1.1f },
        Area = new() { AdjustTargets = Picked((_, hits) => hits.Where(h => h == first || h == second).ToList()) },
        Effects = [Damage(broken is null ? Harmless.Showing(shown) : Lethal)],
        Timing = new() { ImpactDelay = 0.66f },
        DeathExplanation = broken,
    };

    // -- P3 --
    public static readonly EnemyAction AlexanderPrimeAttack = AutoAttack(ActionId.AlexanderPrimeAttack, 0.5f);

    // About 64k, 1.38x a tank's HP. Real invulnerabilities still count after the bar ends, up to the ActionEffect.
    public static readonly EnemyAction ChasteningHeat = new(ActionId.ChasteningHeat)
    {
        Cast = new() { AnimationLock = 2.1f },
        Effects = [Damage(TankBuster.MinMit(0.25f)), ApplyStatus(StatusId.MagicVulnerabilityUp, 10f)],
        Timing = new() { ImpactDelay = 0.80f, ResolveSnapshotOffset = CastSpec.ActionEffectOffset },
    };

    // UNVERIFIED: 90 degrees wide. On Chastening Heat's Magic Vulnerability Up it takes an invuln.
    public static readonly EnemyAction DivineSpear = new(ActionId.DivineSpear)
    {
        Cast = new() { AnimationLock = 2.1f },
        Area = new() { Size = MathF.PI / 4f },
        Effects = [Damage(VulnerableTo(StatusId.MagicVulnerabilityUp, 1f), TankBuster)],
        Timing = new() { ImpactDelay = 0.80f },
    };

    public static readonly EnemyAction InceptionFormation = Visual(ActionId.InceptionFormation, 3.1f);

    public static readonly EnemyAction InceptionVisual = Visual(ActionId.InceptionVisual, 3.1f);

    public static readonly EnemyAction JudgmentCrystal = Visual(ActionId.JudgmentCrystal, 3.1f);

    public static readonly EnemyAction UndyingAffection = Visual(ActionId.UndyingAffection, 3.1f);

    public static readonly EnemyAction TetrashatterVisual = Visual(ActionId.TetrashatterVisual, 1.1f);

    // Its animation hides Alexander Prime until he reappears for Sacrament.
    public static readonly EnemyAction Inception = Visual(ActionId.Inception, 4.1f);

    public static readonly EnemyAction SummonAlexander = Visual(ActionId.SummonAlexander, 4.1f);

    public static readonly EnemyAction DivineJudgment = Visual(ActionId.DivineJudgment, 2.1f);

    public static readonly EnemyAction DivineJudgmentSuccess = Visual(ActionId.DivineJudgmentSuccess, 2.1f);

    public static readonly EnemyAction DivineJudgmentCountdown = Visual(ActionId.DivineJudgmentCountdown, 13.4f);

    // On Physical Vulnerability Up the landing is a tank's to take: about 28k on a tank, 60% of their HP, 43k on anyone else.
    public static readonly EnemyAction SuperJumpLandingVulnerable = SuperJumpLanding with
    {
        Effects = [On(OnlyCastTarget, Damage(TankBuster)), On(ExceptCastTarget, Damage(Lethal))],
    };

    // Its own player takes it. UNVERIFIED: anyone else in it dies.
    public static readonly EnemyAction JudgmentCrystalAoe = new(ActionId.JudgmentCrystalAoe)
    {
        Cast = new() { AnimationLock = 2.1f },
        Effects = [On(OnlyCastTarget, Damage()), On(ExceptCastTarget, Damage(Lethal))],
        Timing = new() { ImpactDelay = 0.6f },
        DeathExplanation = "stood in another player's Judgment Crystal",
    };

    // Its own player takes it, weakened by the orb's Damage Down. UNVERIFIED: anyone else in it dies.
    public static readonly EnemyAction Aetheroplasm = new(ActionId.Aetheroplasm)
    {
        Cast = new() { AnimationLock = 1.3f },
        Effects = [On(OnlyCastTarget, Damage()), On(ExceptCastTarget, Damage(Lethal))],
        Timing = new() { ImpactDelay = 0.31f },
        DeathExplanation = "caught in another player's Plasmasphere",
    };

    // Before its first shrink it hits its own player for about 40k: past any non-tank's HP.
    public static readonly EnemyAction AetheroplasmUnshrunk = Aetheroplasm with
    {
        Effects = [On(OnlyCastTarget, Damage(TankBuster)), On(ExceptCastTarget, Damage(Lethal))],
        DeathExplanation = "caught in a Plasmasphere that hadn't shrunk",
    };

    // Two orbs' blasts overlapping: 5-18k on everyone, who live through it, and death for the two who set them off.
    public static EnemyAction ElectromagneticBurst(SimCharacter first, SimCharacter second) => Raidwide(ActionId.ElectromagneticBurst, 1.1f, 0.6f) with
    {
        Effects = [On(Only(first), Damage(Lethal)), On(Only(second), Damage(Lethal)), Damage()],
        DeathExplanation = "their Plasmasphere went off over another",
    };

    // An orb nobody set off goes off over everyone: 11-35k in real pulls. Its own player, who let it,
    // dies here.
    public static readonly EnemyAction Burst = Raidwide(ActionId.Burst, 1.1f, 0.4f) with
    {
        Effects = [On(OnlyCastTarget, Damage(Lethal)), On(ExceptCastTarget, Damage(MagicallyVulnerable))],
        DeathExplanation = "an orb nobody set off burst",
    };

    // About 150k on everyone: a tank's LB3 takes enough off, nothing short of it does.
    public static readonly EnemyAction DivineJudgmentRaidwide = new(ActionId.DivineJudgmentRaidwide)
    {
        Cast = new() { AnimationLock = 3.1f },
        Effects = [Damage(Normal.MinMit(0.8f)), ApplyStatus(StatusId.DownForTheCount, 57f, atImpact: true)],
        Timing = new() { ImpactDelay = 0.18f },
        DeathExplanation = "no tank LB3 for Divine Judgment",
    };

    // Every shatter hits everyone, harder the closer: about 52.9k less 2.37k a yalm, never under 3.3k.
    // What a player takes from the four adds up and kills past their HP; a tank lives through it on the
    // mitigation that keeps the sum under it. UNVERIFIED inside 10y, where one crystal may hit harder still.
    public static EnemyAction Tetrashatter(Dictionary<SimCharacter, float> taken) => new(ActionId.Tetrashatter)
    {
        Cast = new() { AnimationLock = 2.1f },
        Effects = [new TetrashatterEffect(taken, 52900f, 2370f)],
        Timing = new() { ImpactDelay = 0.80f },
        DeathExplanation = "the Judgment Crystals' shatters added up past their HP",
    };

    // A crystal set off on its own blows up telegraphed, out of the True Heart's reach: everyone takes
    // about 86.7k less 3.96k a yalm, never under 3.3k, added to what `taken` holds. `cause` names what
    // set it off; `spent` runs at its snapshot. UNVERIFIED inside 10y, where real hits at 6-8y ran
    // anywhere from 41k to 61k.
    public static EnemyAction TetrashatterFail(Dictionary<SimCharacter, float> taken, string cause, Action spent) => new(ActionId.TetrashatterFail)
    {
        Cast = new() { AnimationLock = 2.1f },
        Effects = [new TetrashatterEffect(taken, 86700f, 3960f, spent)],
        Timing = new() { ImpactDelay = 1.21f },
        DeathExplanation = cause,
    };

    // Each hit adds to what its target took from the shatters before it.
    private sealed class TetrashatterEffect(Dictionary<SimCharacter, float> taken, float atCentre, float perYalm, Action? spent = null) : IEnemyActionEffect
    {
        public void Apply(EnemyActionContext ctx, IReadOnlyList<SimCharacter> hits)
        {
            spent?.Invoke();
            foreach (var target in hits)
            {
                var dx = target.Position.X - ctx.Origin.Position.X;
                var dz = target.Position.Z - ctx.Origin.Position.Z;
                var sum = taken[target] = taken.GetValueOrDefault(target) + MathF.Max(3300f, atCentre - perYalm * MathF.Sqrt(dx * dx + dz * dz));
                var hp = HitPoints(target);
                var severity = sum < hp ? Normal : DamageCheck.IsTank(target) ? TankBuster.MinMit(1f - hp / sum) : Lethal;
                Damage(severity).Apply(ctx, [target]);
            }
        }

        // Real max HP at the fight's item level.
        private static float HitPoints(SimCharacter target) => (target as ISimPartyMember)?.Role switch
        {
            PartyRole.MainTank or PartyRole.OffTank => 46500f,
            PartyRole.MeleeDpsA or PartyRole.MeleeDpsB => 32300f,
            PartyRole.PhysRangedDps => 32200f,
            _ => 29300f,
        };
    }

    public static readonly EnemyAction TrueHeartSuccess = new(ActionId.TrueHeartSuccess)
    {
        Cast = new() { AnimationLock = 1.1f },
        Effects = [ApplyStatus(StatusId.EnigmaCodex, 0f)],
    };

    public static readonly EnemyAction SacramentInception = new(ActionId.SacramentInception)
    {
        Cast = new() { AnimationLock = 2.1f },
        Effects = [Damage(Lethal)],
        Timing = new() { ImpactDelay = 0.6f },
    };

    // Without the gold heart's flight nothing shows where it comes from, so the party can but guess
    // where to stand clear. Whoever `mistakes` names, whose crystal kept the heart from turning gold,
    // dies to it wherever they stand, which the real one doesn't do. `why` says how the heart failed.
    public static EnemyAction SacramentUnforeseen(string? why, IReadOnlyDictionary<SimCharacter, string> mistakes) => SacramentInception with
    {
        Area = new() { AdjustTargets = Picked((_, hits) => hits.Union(mistakes.Keys.Where(m => m.IsAlive())).ToList()) },
        Effects = [new MistakesKill(mistakes), Damage(Lethal)],
        DeathExplanation = Because("the True Heart never turned gold to show where Sacrament would come from", why),
    };

    private sealed class MistakesKill(IReadOnlyDictionary<SimCharacter, string> mistakes) : IEnemyActionEffect
    {
        public void Apply(EnemyActionContext ctx, IReadOnlyList<SimCharacter> hits)
        {
            foreach (var target in hits)
                if (mistakes.TryGetValue(target, out var mistake)) ctx.Kill(target, mistake);
        }
    }

    private static string Because(string what, string? why) => why is null ? what : $"{what} ({why})";

    // Alexander Prime powered up by the True Heart: 130-145k, past anyone's HP.
    public static EnemyAction PlaintOfSeverityPoweredUp(string? why) => PlaintOfSeverity with
    {
        Effects = [Damage(Lethal)],
        DeathExplanation = Because("the True Heart reached Alexander Prime", why),
    };

    // UNVERIFIED: that fewer than three in it die.
    public static readonly EnemyAction PlaintOfSolidarity = new(ActionId.PlaintOfSolidarity)
    {
        Cast = new() { AnimationLock = 1.1f },
        Effects =
        [
            Damage(MagicallyVulnerable, split: Distribution.Stack(3)),
            ApplyStatus(StatusId.MagicVulnerabilityUp, 4f),
            ApplyStatus(StatusId.PhysicalVulnerabilityUp, 11f),
        ],
        Timing = new() { ImpactDelay = 0.66f },
    };

    // 93-168k each on Alexander Prime powered up by the True Heart, however many share it.
    public static EnemyAction PlaintOfSolidarityPoweredUp(string? why) => PlaintOfSolidarity with
    {
        Effects = [Damage(Lethal)],
        DeathExplanation = Because("the True Heart reached Alexander Prime", why),
    };

    public static readonly EnemyAction MegaHoly = Raidwide(ActionId.MegaHoly, 2.1f, 1.19f);

    public static readonly EnemyAction JStorm = Raidwide(ActionId.JStorm, 2.1f, 1.16f);

    public static readonly EnemyAction JWave = Raidwide(ActionId.JWave, 1.1f, 0.6f);

    public static readonly EnemyAction EternalDarknessP3 = Raidwide(ActionId.EternalDarknessP3, 3.1f, 0.6f) with
    {
        Effects = [Damage(Lethal)],
        DeathExplanation = "Cruise Chaser wasn't down in time",
    };

    // For a run with damage checks, which say what it does.
    public static readonly EnemyAction EternalDarknessP3Checked = Visual(ActionId.EternalDarknessP3, 3.1f);

    // -- P4 --
    public static readonly EnemyAction PerfectAlexanderAttack = AutoAttack(ActionId.PerfectAlexanderAttack, 0.53f);

    // On a tank still carrying Ordained Punishment's vulnerability.
    public static readonly EnemyAction PerfectAlexanderAttackUnswapped = PerfectAlexanderAttack with
    {
        Effects = [Damage(Lethal)],
        DeathExplanation = "the tanks didn't swap after Ordained Punishment",
    };

    public static readonly EnemyAction TheFinalWord = Visual(ActionId.TheFinalWord, 3.1f);

    public static readonly EnemyAction OrdainedMotion = Visual(ActionId.OrdainedMotion, 2.1f);

    public static readonly EnemyAction OrdainedStillness = Visual(ActionId.OrdainedStillness, 2.1f);

    public static readonly EnemyAction OrdainedMotionSuccess = Visual(ActionId.OrdainedMotionSuccess, 0.6f);

    public static readonly EnemyAction OrdainedStillnessSuccess = Visual(ActionId.OrdainedStillnessSuccess, 0.6f);

    public static readonly EnemyAction OrdainedMotionFail = new(ActionId.OrdainedMotionFail)
    {
        Effects = [Damage(Lethal)],
        Timing = new() { ImpactDelay = 0.6f },
        DeathExplanation = "stood still through Ordained Motion",
    };

    public static readonly EnemyAction OrdainedStillnessFail = new(ActionId.OrdainedStillnessFail)
    {
        Effects = [Damage(Lethal)],
        Timing = new() { ImpactDelay = 0.6f },
        DeathExplanation = "moved during Ordained Stillness",
    };

    public static readonly EnemyAction DivineRetributionLight = new(ActionId.DivineRetributionLight)
    {
        Effects = [Damage(Lethal)],
        Timing = new() { ImpactDelay = 0.5f },
    };

    public static readonly EnemyAction DivineRetributionDark = DivineRetributionLight with { ActionId = ActionId.DivineRetributionDark };

    public static readonly EnemyAction OpticalSightSpread = Visual(ActionId.OpticalSightSpread, 2.1f);

    public static readonly EnemyAction OpticalSightStack = Visual(ActionId.OpticalSightStack, 2.1f);

    public static readonly EnemyAction IndividualReprobation = new(ActionId.IndividualReprobation)
    {
        Effects = [Damage(MagicallyVulnerable), ApplyStatus(StatusId.MagicVulnerabilityUp, 4f)],
        Timing = new() { ImpactDelay = 0.5f },
    };

    // A heavy raidwide and a long Damage Down that kill most, so it wipes.
    public static readonly EnemyAction Faithlessness = Raidwide(ActionId.Faithlessness, 0.6f, 0.6f) with
    {
        Effects = [Damage(Lethal)],
        DeathExplanation = "an Optical Sight stack was taken alone",
    };

    // Taken alone it sets off Faithlessness; two in it die, though real pairs often survive the hit.
    public static readonly EnemyAction CollectiveReprobation = new(ActionId.CollectiveReprobation)
    {
        Effects =
        [
            Damage(MagicallyVulnerable, split: Distribution.Stack(3)),
            ApplyStatus(StatusId.MagicVulnerabilityUp, 4f),
        ],
        Timing = new() { ImpactDelay = 0.5f },
    };

    public static readonly EnemyAction FateProjectionLeap = Visual(ActionId.FateProjectionLeap, 2.5f);

    public static readonly EnemyAction FateProjectionAlpha = Visual(ActionId.FateProjectionAlpha, 2.1f);

    public static readonly EnemyAction FateCalibrationAlpha = Visual(ActionId.FateCalibrationAlpha, 2.1f);

    public static readonly EnemyAction FateProjectionBeta = Visual(ActionId.FateProjectionBeta, 2.1f);

    public static readonly EnemyAction FateCalibrationBeta = Visual(ActionId.FateCalibrationBeta, 2.1f);

    public static readonly EnemyAction AlphaFirstOrdainedTell = Visual(ActionId.AlphaFirstOrdainedTell, 0.6f);

    public static readonly EnemyAction AlphaSecondOrdainedTell = Visual(ActionId.AlphaSecondOrdainedTell, 0.6f);

    // Sacrament's cross from its clone; the future's own fx only show it.
    public static readonly EnemyAction Sacrament = new(ActionId.Sacrament)
    {
        Cast = new() { AnimationLock = 1.1f },
        Effects = [Damage(Lethal)],
        Timing = new() { ImpactDelay = 0.5f },
    };

    // Only the defamation player may be in it.
    public static readonly EnemyAction PlaintOfObloquy = new(ActionId.PlaintOfObloquy)
    {
        Cast = new() { AnimationLock = 1.1f },
        Effects =
        [
            On(OnlyCastTarget, Damage(MagicallyVulnerable), ApplyStatus(StatusId.MagicVulnerabilityUp, 4f), ApplyStatus(StatusId.PhysicalVulnerabilityUp, 11f)),
            On(ExceptCastTarget, Damage(Lethal)),
        ],
        Timing = new() { ImpactDelay = 0.66f },
        DeathExplanation = "stood in the defamation",
    };

    public static readonly EnemyAction OrdainedCapitalPunishment = Visual(ActionId.OrdainedCapitalPunishment, 2.1f);

    // Shared by whoever stands in it; alone, a human tank needs an invuln.
    public static readonly EnemyAction OrdainedCapitalPunishmentHit = new(ActionId.OrdainedCapitalPunishmentHit)
    {
        Effects = [Damage(MagicallyVulnerable, TankBuster.MinMit(0.3f), split: Distribution.Stack(2, understacked: TankBuster.MinMit(1f)))],
        Timing = new() { ImpactDelay = 0.5f },
    };

    // Its target alone; the Physical Vulnerability Up it leaves makes the tanks swap. A target dead by
    // the time it lands takes it into the void.
    public static readonly EnemyAction OrdainedPunishment = new(ActionId.OrdainedPunishment)
    {
        Cast = new() { AnimationLock = 2.1f },
        Area = new() { AdjustTargets = Picked((ctx, hits) => ctx.Target?.IsAlive() == true ? hits : []) },
        Effects =
        [
            On(OnlyCastTarget, Damage(MagicallyVulnerable, TankBuster.MinMit(0.3f)), ApplyStatus(StatusId.PhysicalVulnerabilityUp, 30f)),
            On(ExceptCastTarget, Damage(Lethal)),
        ],
        Timing = new() { ImpactDelay = 0.5f },
    };

    // Its bait alone.
    public static readonly EnemyAction JJump = new(ActionId.JJump)
    {
        Cast = new() { AnimationLock = 1.1f },
        Effects =
        [
            On(OnlyCastTarget, Damage(PhysicallyVulnerable), ApplyStatus(StatusId.PhysicalVulnerabilityUp, 5f)),
            On(ExceptCastTarget, Damage(Lethal)),
        ],
        Timing = new() { ImpactDelay = 0.5f },
    };

    // Safe within 8y of its clone.
    public static readonly EnemyAction RadiantSacrament = new(ActionId.RadiantSacrament)
    {
        Cast = new() { AnimationLock = 1.1f },
        Area = new() { Size = 8f },
        Effects = [Damage(Lethal)],
        Timing = new() { ImpactDelay = 0.5f },
    };

    public static readonly EnemyAction AlmightyJudgment = Visual(ActionId.AlmightyJudgment, 2.1f);

    public static readonly EnemyAction AlmightyJudgmentTile = Visual(ActionId.AlmightyJudgmentTile, 0.6f);

    public static readonly EnemyAction AlmightyJudgmentBlast = LethalCircle(ActionId.AlmightyJudgmentBlast);

    // The whole party's stack: short of all eight, everyone in it dies, though real parties of seven survive it.
    public static readonly EnemyAction IrresistibleGrace = new(ActionId.IrresistibleGrace)
    {
        Cast = new() { AnimationLock = 2.1f },
        Effects = [Damage(split: Distribution.Stack(8))],
        Timing = new() { ImpactDelay = 0.5f },
    };

    public static readonly EnemyAction TemporalInterference = Visual(ActionId.TemporalInterference, 2.1f);

    // What it does is the damage check's to say.
    public static readonly EnemyAction TemporalPrison = Visual(ActionId.TemporalPrison, 2.1f);

    private static EnemyAction AutoAttack(uint actionId, float impactDelay) => new(actionId)
    {
        Cast = new() { AnimationLock = 0.1f },
        Effects = [Damage()],
        Timing = new() { ImpactDelay = impactDelay },
    };

    private static EnemyAction Protean(uint actionId, float animationLock, float impactDelay) => new(actionId)
    {
        Cast = new() { AnimationLock = animationLock },
        Area = ProteanCone,
        Effects = [WaterDamage(), WaterResistanceDown],
        Timing = new() { ImpactDelay = impactDelay },
    };

    private static EnemyAction Visual(uint actionId, float animationLock) => new(actionId)
    {
        Cast = new() { AnimationLock = animationLock },
    };

    // Survivable by everyone.
    private static EnemyAction Raidwide(uint actionId, float animationLock, float impactDelay, VulnSpec? vulns = null) => new(actionId)
    {
        Cast = new() { AnimationLock = animationLock },
        Effects = [Damage(vulns ?? VulnSpec.None)],
        Timing = new() { ImpactDelay = impactDelay },
    };
}

// A holder already carrying Luminous Aetheroplasm goes off with the hit; anyone else takes it.
internal sealed class LuminousOverloadEffect(EnemyAction explosion) : IEnemyActionEffect
{
    public void Apply(EnemyActionContext ctx, IReadOnlyList<SimCharacter> hits)
    {
        var party = ctx.Party;
        foreach (var target in hits)
        {
            if (ctx.IsKilled(target) || !target.IsAlive()) continue;
            // Once this resolve is done, so the explosion can't claim its kills.
            if (target.HasStatus(StatusId.LuminousAetheroplasm))
                ctx.Events.Add(0f, () =>
                {
                    if (target.IsAlive()) party.Act(target, explosion);
                });
            else
                ctx.AddStatus(target, StatusId.LuminousAetheroplasm, 5f);
        }
    }
}

// `tank` on the tanks it reaches, `other` on everyone else.
internal sealed class TankOrOtherEffect(IEnemyActionEffect tank, IEnemyActionEffect other) : IEnemyActionEffect
{
    public void Apply(EnemyActionContext ctx, IReadOnlyList<SimCharacter> hits)
    {
        tank.Apply(ctx, hits.Where(DamageCheck.IsTank).ToList());
        other.Apply(ctx, hits.Where(h => !DamageCheck.IsTank(h)).ToList());
    }
}
