using System;
using System.Linq;
using AnoMech.Core.EnemyActions;
using AnoMech.Core.Game;
using static AnoMech.Core.EnemyActions.Distribution;
using static AnoMech.Core.EnemyActions.EnemyActionEffects;
using static AnoMech.Core.EnemyActions.Targets;
using static AnoMech.Core.EnemyActions.Severity;
using static AnoMech.Scenarios.Fru.FruConstants;

namespace AnoMech.Scenarios.Fru;

public static class FruActions
{
    private static readonly VulnSpec VulnToMagic = VulnerableTo(StatusId.MagicVulnerabilityUp);
    private static readonly VulnSpec VulnToMagicFire = VulnToMagic.VulnerableTo(StatusId.FireResistanceDownII);

    public static readonly EnemyAction Lightsteep = new(ActionId.Lightsteep)
    {
        Cast = new() { AnimationLock = 2.1f },
        Effects = [Damage(Lethal)],
        Timing = new() { ImpactDelay = 0.67f },
        DeathExplanation = "a fifth Lightsteeped stack exploded",
    };

    private static readonly IEnemyActionEffect AddLightsteeped = ApplyStatus(StatusId.Lightsteeped, 36f, atImpact: true);

    private static IEnemyActionEffect ApplyPhysicalVuln(float duration, bool atImpact = false)
        => ApplyStatus(StatusId.PhysicalVulnerabilityUp, duration, atImpact, amplitude: 3000);

    // amplitude UNVERIFIED: assumed the same as the physical one, which retail sends with the same byte.
    private static IEnemyActionEffect ApplyMagicVuln(float duration, bool atImpact = false, bool inActionEffect = true)
        => ApplyStatus(StatusId.MagicVulnerabilityUp, duration, atImpact, amplitude: 3000, inActionEffect: inActionEffect);

    // amplitude UNVERIFIED: retail's byte; resistance downs don't decode like vulns.
    private static IEnemyActionEffect ApplyFireResistanceDown(float duration, bool atImpact = false)
        => ApplyStatus(StatusId.FireResistanceDownII, duration, atImpact, amplitude: 72);

    // The mitigation asked of a human tank comes from each hit's size in real pulls, before mitigation and
    // on 234k HP, less a little: the sim has no healers' shields or party mitigation to help. A tank who
    // lives through a hit at full HP with nothing up isn't asked for any, nor for auto-attacks (about 60k).

    // Just over a tank's HP: any one button.
    private static readonly Severity AnyMitigation = TankBuster.MinMit(0.1f);

    // -- P1 --

    private static readonly VulnSpec VulnToPhysical = VulnerableTo(StatusId.PhysicalVulnerabilityUp);

    // Cone width UNVERIFIED: real hits and misses fit any half-angle from 11.25° to 15°.
    public static readonly EnemyAction CyclonicBreakBait = new(ActionId.CyclonicBreakBait)
    {
        Cast = new() { AnimationLock = 2.1f },
        Area = new() { Size = MathF.PI / 16f },
        Effects = [Damage(VulnToPhysical), ApplyPhysicalVuln(1.96f)],
        Timing = new() { ImpactDelay = 0.63f },
    };

    // Retail hits hard and leaves Damage Down rather than killing outright.
    public static readonly EnemyAction CyclonicBreakRepeat = new(ActionId.CyclonicBreakRepeat)
    {
        Cast = new() { AnimationLock = 2.1f },
        Area = new() { Size = MathF.PI / 16f },
        Effects = [Damage(Lethal)],
        Timing = new() { ImpactDelay = 0.63f },
    };

    // Lethal alone is a simplification: retail sometimes leaves a lone target alive.
    public static readonly EnemyAction Sinsmoke = new(ActionId.Sinsmoke)
    {
        Cast = new() { AnimationLock = 0.6f, FaceTarget = false },
        Effects = [Damage(VulnToMagic, split: Stack(2)), ApplyMagicVuln(1.96f)],
        Timing = new() { ImpactDelay = 0.67f },
    };

    public static readonly EnemyAction Sinsmite = new(ActionId.Sinsmite)
    {
        Cast = new() { AnimationLock = 0.6f, FaceTarget = false },
        Effects = [Damage(VulnToMagic), ApplyMagicVuln(1.96f)],
        Timing = new() { ImpactDelay = 0.63f },
    };

    public static readonly EnemyAction PowderMarkTrail = new(ActionId.PowderMarkTrail)
    {
        Cast = new() { AnimationLock = 2.44f },
        // About 655k.
        Effects = [Damage(TankBuster.MinMit(0.5f)), ApplyStatus(StatusId.PowderMarkTrail, 16f), ApplyPhysicalVuln(14f, atImpact: true)],
        Timing = new() { ImpactDelay = 0.8f },
    };

    public static readonly EnemyAction BurnMark = new(ActionId.BurnMark)
    {
        Cast = new() { AnimationLock = 0.6f },
        // About 265k. Tanks who stand together take both, about 530k, and live on it: real pairs do so with
        // half or more of it mitigated.
        Effects = [Damage(VulnerableTo(StatusId.BurnMarkHit, requiredMitigation: 0.5f), AnyMitigation), ApplyStatus(StatusId.BurnMarkHit, 1f)],
        Timing = new() { ImpactDelay = 0.63f },
        DeathExplanation = "the tanks take one Burn Mark each, or both together with a lot of mitigation, 10y from everyone else",
    };

    public static readonly EnemyAction BlastingZone = new(ActionId.BlastingZone)
    {
        Cast = new() { AnimationLock = 2.44f },
        Effects = [Damage(Lethal)],
        Timing = new() { ImpactDelay = 0.81f },
    };

    public static readonly EnemyAction SinboundFire = new(ActionId.SinboundFire)
    {
        Cast = new() { AnimationLock = 2.1f, FaceTarget = false },
        Effects = [Damage(VulnToMagic, split: Stack(4)), ApplyMagicVuln(1.96f)],
        Timing = new() { ImpactDelay = 0.71f },
    };

    public static readonly EnemyAction SinboundThunder = new(ActionId.SinboundThunder)
    {
        Cast = new() { AnimationLock = 2.1f, FaceTarget = false },
        Effects = [Damage(VulnToMagic), ApplyMagicVuln(1.96f)],
        Timing = new() { ImpactDelay = 0.63f },
    };

    // The four Burnt Strikes and the two Burnouts. Impact UNVERIFIED but for Turn of the Heavens' fire
    // one: nobody was hit by the others.
    private static EnemyAction BurntStrike(uint actionId) => new(actionId)
    {
        Cast = new() { AnimationLock = 4.1f, FaceTarget = false },
        Effects = [Damage(Lethal)],
        Timing = new() { ImpactDelay = 1.13f },
    };

    private static EnemyAction Burnout(uint actionId) => new(actionId)
    {
        Effects = [Damage(Lethal)],
        Timing = new() { ImpactDelay = 1.13f },
    };

    // Pushes each player straight away from the line. Knockback immunity doesn't stop it: Inner
    // Strength never has; UNVERIFIED for Arm's Length and Surecast, which nobody has tried.
    private static EnemyAction Blastburn(uint actionId) => new(actionId)
    {
        Effects = [On(RightOfOrigin, Knockback(KnockbackId.BlastburnRight)), On(LeftOfOrigin, Knockback(KnockbackId.BlastburnLeft))],
        Timing = new() { ImpactDelay = 1.05f },
    };

    public static readonly EnemyAction TurnBurntStrikeLightning = BurntStrike(ActionId.TurnBurntStrikeLightning);
    public static readonly EnemyAction TurnBurntStrikeFire = BurntStrike(ActionId.TurnBurntStrikeFire);
    public static readonly EnemyAction TurnBurnout = Burnout(ActionId.TurnBurnout);
    public static readonly EnemyAction TurnBlastburn = Blastburn(ActionId.TurnBlastburn);

    // Retail leaves Damage Down on whoever lives through it, as they mostly do.
    private static EnemyAction Brightfire(uint actionId) => new(actionId)
    {
        Cast = new() { AnimationLock = 2.1f },
        Effects = [Damage(Lethal)],
        Timing = new() { ImpactDelay = 0.93f },
    };

    public static readonly EnemyAction BrightfireSmall = Brightfire(ActionId.BrightfireSmall);
    public static readonly EnemyAction BrightfireLarge = Brightfire(ActionId.BrightfireLarge);

    public static readonly EnemyAction FloatingFetters = new(ActionId.FloatingFetters)
    {
        Cast = new() { AnimationLock = 2.1f },
        Effects = [ApplyStatus(StatusId.FloatingFetters, 3.95f, statusParam: FloatingFettersParam), SetCasterModelState(28)],
        Timing = new() { ImpactDelay = 0.49f },
    };

    // Only its look: a helper's action follows with the damage.
    private static EnemyAction SolemnCharge(uint actionId) => new(actionId)
    {
        Cast = new() { AnimationLock = 3.1f },
        Effects = [SetCasterModelState(0)],
        Timing = new() { ImpactDelay = 1.47f },
    };

    public static readonly EnemyAction BoundSolemnCharge = SolemnCharge(ActionId.BoundSolemnCharge);

    public static readonly EnemyAction BoundSinsmoke = new(ActionId.BoundSinsmoke)
    {
        Cast = new() { FaceTarget = false },
        Effects = [Damage(VulnToMagic, split: Stack(4)), ApplyMagicVuln(1.96f)],
        Timing = new() { ImpactDelay = 0.61f },
    };

    public static readonly EnemyAction FaithSolemnChargeFire = SolemnCharge(ActionId.FaithSolemnChargeFire);
    public static readonly EnemyAction FaithSolemnChargeLightning = SolemnCharge(ActionId.FaithSolemnChargeLightning);

    // The vulnerability outlasts the next charge, so nobody can be hit by two in a row.
    public static readonly EnemyAction FaithSinblaze = new(ActionId.FaithSinblaze)
    {
        Area = new() { Size = MathF.PI / 4f },
        Effects = [Damage(VulnToMagic, split: Stack(4)), ApplyMagicVuln(3.95f)],
        Timing = new() { ImpactDelay = 0.71f },
    };

    public static readonly EnemyAction FaithSinsmite = new(ActionId.FaithSinsmite)
    {
        Cast = new() { AnimationLock = 3.1f },
        Effects = [Damage(VulnToMagic), ApplyMagicVuln(3.95f)],
        Timing = new() { ImpactDelay = 0.54f },
    };

    // Comes out of the tethered player, who is never hit by it.
    public static readonly EnemyAction FaithBowShock = new(ActionId.FaithBowShock)
    {
        Area = new() { Size = MathF.PI / 3f, AdjustTargets = ExceptOriginator },
        Effects = [Damage(VulnToMagic), ApplyMagicVuln(3.95f)],
        Timing = new() { ImpactDelay = 0.63f },
        DeathExplanation = "one Bow Shock each: spread around the tethered player",
    };

    public static readonly EnemyAction TowersBurntStrikeFire = BurntStrike(ActionId.TowersBurntStrikeFire);
    public static readonly EnemyAction TowersBurntStrikeLightning = BurntStrike(ActionId.TowersBurntStrikeLightning);
    public static readonly EnemyAction TowersBlastburn = Blastburn(ActionId.TowersBlastburn);
    public static readonly EnemyAction TowersBurnout = Burnout(ActionId.TowersBurnout);

    private static EnemyAction TowerExplosion(uint actionId) => new(actionId)
    {
        Cast = new() { AnimationLock = 2.1f },
        Effects = [Damage()],
        Timing = new() { ImpactDelay = 0.66f },
    };

    // By how many must soak it, from one.
    public static readonly EnemyAction[] FireExplosions =
    [
        TowerExplosion(ActionId.FireExplosionOne), TowerExplosion(ActionId.FireExplosionTwo),
        TowerExplosion(ActionId.FireExplosionThree), TowerExplosion(ActionId.FireExplosionFour),
    ];

    public static readonly EnemyAction[] LightningExplosions =
    [
        TowerExplosion(ActionId.LightningExplosionOne), TowerExplosion(ActionId.LightningExplosionTwo),
        TowerExplosion(ActionId.LightningExplosionThree), TowerExplosion(ActionId.LightningExplosionFour),
    ];

    // Retail leaves a few alive. The lightning one is UNVERIFIED: only the fire one has gone off.
    private static EnemyAction UnmitigatedExplosion(uint actionId) => new(actionId)
    {
        Cast = new() { AnimationLock = 2.1f },
        Effects = [Damage(Lethal)],
        Timing = new() { ImpactDelay = 0.81f },
        DeathExplanation = "too few in a tower",
    };

    public static readonly EnemyAction FireUnmitigatedExplosion = UnmitigatedExplosion(ActionId.FireUnmitigatedExplosion);
    public static readonly EnemyAction LightningUnmitigatedExplosion = UnmitigatedExplosion(ActionId.LightningUnmitigatedExplosion);

    public static readonly EnemyAction FatebreakerAutoAttack = new(ActionId.FatebreakerAutoAttack)
    {
        Cast = new() { AnimationLock = 0.1f },
        Effects = [Damage(TankBuster)],
        Timing = new() { ImpactDelay = 0.8f },
    };

    // About half of those alive live through it in retail, in pulls already lost.
    public static readonly EnemyAction FatedBurnMark = new(ActionId.FatedBurnMark)
    {
        Effects = [Damage(Lethal)],
        Timing = new() { ImpactDelay = 0.69f },
        DeathExplanation = "a player tethered by Bound of Faith died",
    };

    public static readonly EnemyAction BurnishedGlory = new(ActionId.BurnishedGlory)
    {
        Cast = new() { AnimationLock = 2.44f },
        Effects = [Damage(), ApplyStatus(StatusId.BurnishedGloryBleeding, 15f, atImpact: true, amplitude: DamageOverTimeAmplitude)],
        Timing = new() { ImpactDelay = 1.26f },
    };

    // -- P2 --

    public static readonly EnemyAction UsurperAutoAttack = new(ActionId.UsurperAutoAttack)
    {
        Cast = new() { AnimationLock = 0.1f },
        Effects = [Damage(TankBuster)],
        Timing = new() { ImpactDelay = 0.8f },
    };

    // About 520k each. UNVERIFIED: only ten seen without an invulnerability, which real tanks press for both.
    private static readonly Severity QuadrupleSlapHit = TankBuster.MinMit(0.5f);

    public static readonly EnemyAction QuadrupleSlapFirst = new(ActionId.QuadrupleSlapFirst)
    {
        Cast = new() { AnimationLock = 1.6f },
        Effects = [Damage(QuadrupleSlapHit), ApplyStatus(StatusId.QuadrupleSlapVulnerability, 15f)],
        Timing = new() { ImpactDelay = 0.76f },
    };

    // UNVERIFIED how much more the vulnerability asks for: nobody has taken this one with it and no
    // invulnerability.
    public static readonly EnemyAction QuadrupleSlapSecond = new(ActionId.QuadrupleSlapSecond)
    {
        Cast = new() { AnimationLock = 3.1f },
        Effects = [Damage(QuadrupleSlapHit)],
        Timing = new() { ImpactDelay = 0.81f },
    };

    // Six have lived through it with two already down; UNVERIFIED how few can.
    public static readonly EnemyAction HallowedRay = new(ActionId.HallowedRay)
    {
        Cast = new() { AnimationLock = 3.1f },
        Effects = [Damage(split: Stack(6))],
        Timing = new() { ImpactDelay = 1.05f },
    };

    public static readonly EnemyAction AbsoluteZero = new(ActionId.AbsoluteZero)
    {
        Cast = new() { AnimationLock = 2.1f },
        Effects = [Damage()],
        Timing = new() { ImpactDelay = 0.34f },
    };

    public static readonly EnemyAction SwellingFrost = new(ActionId.SwellingFrost)
    {
        Cast = new() { AnimationLock = 2.1f },
        Effects = [Knockback(KnockbackId.SwellingFrost), ApplyStatus(StatusId.DeepFreeze, 15.74f)],
        Timing = new() { ImpactDelay = 0.7f },
    };

    // Retail leaves Damage Down on whoever lives through it, as the few hit have.
    public static readonly EnemyAction SinboundBlizzard = new(ActionId.SinboundBlizzard)
    {
        Cast = new() { AnimationLock = 2.1f },
        Area = new() { Size = MathF.PI / 18f },
        Effects = [Damage(Lethal)],
        Timing = new() { ImpactDelay = 0.67f },
    };

    // Retail leaves Damage Down on whoever lives through it, as the one hit has.
    public static readonly EnemyAction HiemalStorm = new(ActionId.HiemalStorm)
    {
        Cast = new() { AnimationLock = 2.1f },
        Effects = [Damage(Lethal)],
        Timing = new() { ImpactDelay = 0.36f },
    };

    public static readonly EnemyAction HiemalRay = new(ActionId.HiemalRay)
    {
        Cast = new() { AnimationLock = 2.1f, FaceTarget = false },
        Effects = [Damage()],
        Timing = new() { ImpactDelay = 0.41f },
    };

    // Kills everyone; the veil always breaks first.
    public static readonly EnemyAction EndlessIceAge = new(ActionId.EndlessIceAge)
    {
        Effects = [Damage(Lethal)],
    };

    // -- P2 Diamond Dust --

    public static readonly EnemyAction DiamondDust = new(ActionId.DiamondDust)
    {
        Cast = new() { AnimationLock = 2.6f },
        Effects = [Damage()],
        Timing = new() { ImpactDelay = 1.18f },
    };

    public static readonly EnemyAction AxeKick = new(ActionId.AxeKick)
    {
        Cast = new() { AnimationLock = 2.1f },
        Effects = [Damage(Lethal)],
        Timing = new() { ImpactDelay = 1.09f },
    };

    public static readonly EnemyAction ScytheKick = new(ActionId.ScytheKick)
    {
        Cast = new() { AnimationLock = 2.1f },
        Area = new() { Size = 4f },
        Effects = [Damage(Lethal)],
        Timing = new() { ImpactDelay = 1.09f },
    };

    public static readonly EnemyAction HouseOfLightDiamondDust = new(ActionId.HouseOfLightDiamondDust)
    {
        Cast = new() { AnimationLock = 2.1f },
        Area = new() { Size = MathF.PI / 12f },
        Effects = [Damage(VulnToMagic), ApplyMagicVuln(1.96f)],
        Timing = new() { ImpactDelay = 0.62f },
    };

    public static readonly EnemyAction FrigidStone = new(ActionId.FrigidStone)
    {
        Cast = new() { AnimationLock = 2.1f },
        Effects = [Damage(VulnToMagic), ApplyMagicVuln(1.96f)],
        Timing = new() { ImpactDelay = 0.26f },
    };

    public static readonly EnemyAction IcicleImpact = new(ActionId.IcicleImpact)
    {
        Cast = new() { AnimationLock = 2.1f },
        Effects = [Damage(Lethal)],
        Timing = new() { ImpactDelay = 0.93f },
    };

    public static readonly EnemyAction FrigidNeedleCircle = new(ActionId.FrigidNeedleCircle)
    {
        Cast = new() { AnimationLock = 1.1f },
        Effects = [Damage(Lethal)],
        Timing = new() { ImpactDelay = 0.93f },
    };

    public static readonly EnemyAction FrigidNeedleCross = new(ActionId.FrigidNeedleCross)
    {
        Cast = new() { AnimationLock = 1.1f },
        Effects = [Damage(Lethal)],
        Timing = new() { ImpactDelay = 0.93f },
    };

    public static readonly EnemyAction HeavenlyStrike = new(ActionId.HeavenlyStrike)
    {
        Cast = new() { AnimationLock = 3.1f },
        Effects = [Damage(), Knockback(KnockbackId.HeavenlyStrike, knockbackDelay: 0.78f)],
        Timing = new() { ImpactDelay = 0.9f },
    };

    public static readonly EnemyAction SinboundHoly = new(ActionId.SinboundHoly)
    {
        Cast = new() { AnimationLock = 1.6f, FaceTarget = false },
        Effects = [Damage(VulnToMagic, split: Stack(4)), ApplyMagicVuln(0.96f)],
        Timing = new() { ImpactDelay = 0.64f },
    };

    public static readonly EnemyAction ShiningArmor = new(ActionId.ShiningArmor)
    {
        Cast = new() { AnimationLock = 2.1f },
        Effects = [Gaze(lookAway: true)],
        Timing = new() { ImpactDelay = 0.49f },
        DeathExplanation = "looked at the gaze",
    };

    // The range-30 halves hit everything but the 90° behind the Mirror; the range-40 halves hit
    // only that 90°.
    private static EnemyAction TwinFront(uint actionId, float animationLock, float impactDelay) => new(actionId)
    {
        Cast = new() { AnimationLock = animationLock },
        Area = new() { Size = 3f * MathF.PI / 4f },
        Effects = [Damage(Lethal)],
        Timing = new() { ImpactDelay = impactDelay },
    };

    private static EnemyAction TwinBack(uint actionId, float animationLock, float impactDelay) => new(actionId)
    {
        Cast = new() { AnimationLock = animationLock },
        Area = new() { Size = MathF.PI / 4f, Rotation = MathF.PI },
        Effects = [Damage(Lethal)],
        Timing = new() { ImpactDelay = impactDelay },
    };

    public static readonly EnemyAction TwinStillnessFirst = TwinFront(ActionId.TwinStillnessFirst, 2.1f, 1.1f);
    public static readonly EnemyAction TwinStillnessSecond = TwinBack(ActionId.TwinStillnessSecond, 3.1f, 0.9f);
    public static readonly EnemyAction TwinSilenceFirst = TwinBack(ActionId.TwinSilenceFirst, 2.1f, 1.1f);
    public static readonly EnemyAction TwinSilenceSecond = TwinFront(ActionId.TwinSilenceSecond, 3.1f, 0.81f);

    // -- P2 Mirror, Mirror --

    public static readonly EnemyAction MirrorMirror = new(ActionId.MirrorMirror)
    {
        Cast = new() { AnimationLock = 2.1f },
    };

    private static EnemyAction ReflectedScytheKick(uint actionId) => new(actionId)
    {
        Cast = new() { AnimationLock = 2.1f },
        Area = new() { Size = 4f },
        Effects = [Damage(Lethal)],
        Timing = new() { ImpactDelay = 0.63f },
    };

    public static readonly EnemyAction ReflectedScytheKickBlue = ReflectedScytheKick(ActionId.ReflectedScytheKickBlue);
    public static readonly EnemyAction ReflectedScytheKickRed = ReflectedScytheKick(ActionId.ReflectedScytheKickRed);

    // -- P2 Light Rampant --

    public static readonly EnemyAction LightRampant = new(ActionId.LightRampant)
    {
        Cast = new() { AnimationLock = 3.1f },
        Effects = [Damage()],
        Timing = new() { ImpactDelay = 1.19f },
    };

    public static readonly EnemyAction BrightHunger = new(ActionId.BrightHunger)
    {
        Cast = new() { AnimationLock = 2.1f },
        Effects = [Damage(), AddLightsteeped],
        Timing = new() { ImpactDelay = 0.65f },
    };

    public static readonly EnemyAction BrightHungerCenter = BrightHunger with
    {
        Effects = [Damage(split: Stack(4)), AddLightsteeped],
    };

    public static readonly EnemyAction LuminousHammer = new(ActionId.LuminousHammer)
    {
        Cast = new() { AnimationLock = 1.6f, FaceTarget = false },
        Effects = [Damage(VulnToMagic), ApplyMagicVuln(0.96f)],
        Timing = new() { ImpactDelay = 0.64f },
    };

    public static readonly EnemyAction PowerfulLight = new(ActionId.PowerfulLight)
    {
        Cast = new() { AnimationLock = 2.1f, FaceTarget = false },
        Effects = [Damage(split: Stack(4)), AddLightsteeped],
        Timing = new() { ImpactDelay = 0.65f },
    };

    public static readonly EnemyAction Burst = new(ActionId.Burst)
    {
        Cast = new() { AnimationLock = 2.1f },
        Effects = [Damage(Lethal)],
        Timing = new() { ImpactDelay = 0.79f },
    };

    // Retail hits hard and leaves Damage Down rather than killing outright.
    public static readonly EnemyAction RefulgentFate = new(ActionId.RefulgentFate)
    {
        Cast = new() { AnimationLock = 2.1f },
        Effects = [Damage(Lethal)],
        Timing = new() { ImpactDelay = 0.66f },
        DeathExplanation = "an Everlasting Light chain broke",
    };

    public static readonly EnemyAction InescapableIllumination = new(ActionId.InescapableIllumination)
    {
        Cast = new() { AnimationLock = 2.1f },
        Effects = [Damage(Lethal)],
        Timing = new() { ImpactDelay = 0.63f },
        DeathExplanation = "a tower went unsoaked",
    };

    public static readonly EnemyAction BanishPairs = new(ActionId.BanishPairs)
    {
        Cast = new() { AnimationLock = 2.1f, FaceTarget = false },
        Effects = [Damage(VulnToMagic, split: Stack(2)), ApplyMagicVuln(1.96f)],
        Timing = new() { ImpactDelay = 0.63f },
    };

    public static readonly EnemyAction BanishSpread = new(ActionId.BanishSpread)
    {
        Cast = new() { AnimationLock = 2.1f, FaceTarget = false },
        Effects = [Damage(VulnToMagic), ApplyMagicVuln(1.96f)],
        Timing = new() { ImpactDelay = 0.63f },
    };

    public static readonly EnemyAction HouseOfLight = new(ActionId.HouseOfLight)
    {
        Cast = new() { AnimationLock = 2.1f },
        Effects = [Damage(VulnToMagic), ApplyMagicVuln(1.96f), AddLightsteeped],
        Timing = new() { ImpactDelay = 0.64f },
    };

    public static readonly EnemyAction Junction = new(ActionId.Junction)
    {
        Cast = new() { AnimationLock = 2.1f },
        Effects = [Damage()],
        Timing = new() { ImpactDelay = 0.54f },
    };

    // -- P3 --

    public static readonly EnemyAction OracleAutoAttack = new(ActionId.OracleAutoAttack)
    {
        Cast = new() { AnimationLock = 0.1f },
        Effects = [Damage(TankBuster)],
        Timing = new() { ImpactDelay = 0.8f },
    };

    // Retail leaves everyone on 1 HP; the sim has no HP to take.
    public static readonly EnemyAction HellsJudgment = new(ActionId.HellsJudgment)
    {
        Cast = new() { AnimationLock = 3.1f },
        Effects = [Damage()],
        Timing = new() { ImpactDelay = 0.8f },
    };

    // A cleave the tanks may share; real main tanks take it alone on their cooldowns. UNVERIFIED how
    // wide it is: nobody has stood within 79° of its middle without being its target.
    public static readonly EnemyAction BlackHalo = new(ActionId.BlackHalo)
    {
        Cast = new() { AnimationLock = 3.1f },
        Area = new() { Size = MathF.PI / 4f },
        // About 700k alone. UNVERIFIED: half of it each when shared, seen once.
        Effects = [Damage(split: ByHeadcount((1, TankBuster.MinMit(0.55f)), (2, TankBuster.MinMit(0.2f))))],
        Timing = new() { ImpactDelay = 0.76f },
    };

    public static readonly EnemyAction MemorysEnd = new(ActionId.MemorysEnd)
    {
        Cast = new() { AnimationLock = 2.1f },
        Effects = [Damage()],
        Timing = new() { ImpactDelay = 0.18f },
    };

    public static readonly EnemyAction UltimateRelativity = new(ActionId.UltimateRelativity)
    {
        Cast = new() { AnimationLock = 4.1f },
        Effects = [Damage()],
        Timing = new() { ImpactDelay = 1.2f },
    };

    public static readonly EnemyAction DarkFire = new(ActionId.DarkFire)
    {
        Cast = new() { AnimationLock = 1.1f, FaceTarget = false },
        Effects =
        [
            Damage(VulnToMagicFire),
            ApplyMagicVuln(0.95f),
            ApplyFireResistanceDown(11.95f, atImpact: true),
        ],
        Timing = new() { ImpactDelay = 0.64f },
    };

    public static readonly EnemyAction DarkBlizzard = new(ActionId.DarkBlizzard)
    {
        Cast = new() { AnimationLock = 1.1f, FaceTarget = false },
        Area = new() { Size = 3f },
        Effects = [Damage(Lethal)],
        Timing = new() { ImpactDelay = 0.62f },
    };

    public static readonly EnemyAction UnholyDarkness = new(ActionId.UnholyDarkness)
    {
        Cast = new() { AnimationLock = 1.1f, FaceTarget = false },
        Effects = [Damage(VulnToMagic, split: Stack(5)), ApplyMagicVuln(0.95f)],
        Timing = new() { ImpactDelay = 0.76f },
    };

    public static readonly EnemyAction SpellInWaitingRefrain = new(ActionId.SpellInWaitingRefrain)
    {
        Cast = new() { AnimationLock = 3.1f },
        Timing = new() { ImpactDelay = 1.14f },
        Effects = [ApplyStatus(StatusId.SpellInWaitingRefrain, 0f)],
    };

    public static readonly EnemyAction DarkWaterCast = new(ActionId.DarkWaterCast)
    {
        Cast = new() { AnimationLock = 3.1f },
        Timing = new() { ImpactDelay = 1.15f },
        Effects = [RemoveStatus(StatusId.SpellInWaitingRefrain)],
    };

    public static readonly EnemyAction DarkWater = new(ActionId.DarkWater)
    {
        Cast = new() { AnimationLock = 1.1f, FaceTarget = false },
        Effects = [Damage(VulnToMagic, split: Stack(4)), ApplyMagicVuln(0.96f)],
        Timing = new() { ImpactDelay = 0.51f },
    };

    public static readonly EnemyAction DarkEruption = new(ActionId.DarkEruption)
    {
        Cast = new() { AnimationLock = 1.1f, FaceTarget = false },
        Effects = [Damage(VulnToMagic), ApplyMagicVuln(0.96f)],
        Timing = new() { ImpactDelay = 0.65f },
    };

    // Comes out of its holder, who isn't caught by it.
    public static readonly EnemyAction Shadoweye = new(ActionId.Shadoweye)
    {
        Cast = new() { AnimationLock = 1.1f },
        Area = new() { AdjustTargets = ExceptOriginator },
        Effects = [Gaze(lookAway: true)],
        DeathExplanation = "looked at the gaze",
    };

    public static readonly EnemyAction Quicken = new(ActionId.Quicken) { Cast = new() { AnimationLock = 1.1f, FaceTarget = false } };
    public static readonly EnemyAction Slow = new(ActionId.Slow) { Cast = new() { AnimationLock = 1.1f, FaceTarget = false } };

    public static readonly EnemyAction SinboundMeltdownFirst = new(ActionId.SinboundMeltdownFirst)
    {
        Cast = new() { AnimationLock = 2.1f },
        Effects = [Damage(VulnToMagicFire), ApplyFireResistanceDown(11.96f)],
        Timing = new() { ImpactDelay = 0.64f },
    };

    public static readonly EnemyAction SinboundMeltdownRest = new(ActionId.SinboundMeltdownRest)
    {
        Cast = new() { AnimationLock = 1.1f },
        Effects = [Damage(Lethal)],
        Timing = new() { ImpactDelay = 0.62f },
    };

    public static readonly EnemyAction ShellCrusher = new(ActionId.ShellCrusher)
    {
        Cast = new() { AnimationLock = 3.1f },
        Effects = [Damage(split: Stack(8))],
        Timing = new() { ImpactDelay = 0.86f },
    };

    public static readonly EnemyAction Apocalypse = new(ActionId.Apocalypse)
    {
        Cast = new() { AnimationLock = 2.1f },
        Effects = [Damage(Lethal)],
        Timing = new() { ImpactDelay = 0.63f },
    };

    public static readonly EnemyAction SpiritTaker = new(ActionId.SpiritTaker)
    {
        Cast = new() { AnimationLock = 2.8f },
        Effects = [Damage(), On(ExceptCastTarget, Knockback(KnockbackId.SpiritTaker))],
        Timing = new() { ImpactDelay = 0.88f },
    };

    public static readonly EnemyAction DarkestDance = new(ActionId.DarkestDance)
    {
        Cast = new() { AnimationLock = 2.8f },
        // About 650k.
        Effects = [Damage(TankBuster.MinMit(0.55f)), ApplyPhysicalVuln(3.78f, atImpact: true)],
        Timing = new() { ImpactDelay = 1.15f },
    };

    public static readonly EnemyAction DarkestDanceKnockback = new(ActionId.DarkestDanceKnockback)
    {
        Cast = new() { AnimationLock = 3.3f },
        Effects = [Damage(), Knockback(KnockbackId.DarkestDance)],
        Timing = new() { ImpactDelay = 0.82f },
    };

    public static readonly EnemyAction ShockwavePulsar = new(ActionId.ShockwavePulsar)
    {
        Cast = new() { AnimationLock = 3.1f },
        Effects = [Damage()],
        Timing = new() { ImpactDelay = 1.09f },
    };

    // -- P4 --

    private static readonly IEnemyActionEffect DamageFragment = OnNpcs(BNpcBaseId.FragmentOfFate, Damage());

    public static readonly EnemyAction AkhRhai = new(ActionId.AkhRhai)
    {
        Cast = new() { AnimationLock = 0.6f },
        Effects = [Damage(Lethal)],
        Timing = new() { ImpactDelay = 0.18f },
    };

    public static readonly EnemyAction DarklitDragonsong = new(ActionId.DarklitDragonsong)
    {
        Cast = new() { AnimationLock = 3.1f },
        Effects = [Damage(), DamageFragment],
        Timing = new() { ImpactDelay = 1.21f },
    };

    public static readonly EnemyAction PathOfLight = new(ActionId.PathOfLight)
    {
        Cast = new() { AnimationLock = 2.1f },
        Effects = [Damage(), ApplyMagicVuln(1.96f), ApplyStatus(StatusId.Lightsteeped, 12f, atImpact: true)],
        Timing = new() { ImpactDelay = 0.67f },
    };

    public static readonly EnemyAction BrightHungerDarklit = BrightHunger with
    {
        Effects = [Damage(split: Stack(2)), AddLightsteeped],
    };

    private static EnemyAction HallowedWings(uint actionId) => new(actionId)
    {
        Cast = new() { AnimationLock = 3.1f },
        Effects = [Damage(Lethal), DamageFragment],
        Timing = new() { ImpactDelay = 1.77f },
    };

    public static readonly EnemyAction HallowedWingsLeft = HallowedWings(ActionId.HallowedWingsLeft);
    public static readonly EnemyAction HallowedWingsRight = HallowedWings(ActionId.HallowedWingsRight);

    public static readonly EnemyAction SomberDanceFar = new(ActionId.SomberDanceFar)
    {
        Cast = new() { AnimationLock = 3.3f },
        // About 270k.
        Effects = [Damage(AnyMitigation), ApplyPhysicalVuln(3.96f, atImpact: true)],
        Timing = new() { ImpactDelay = 1.16f },
    };

    // About 250k: tanks have lived through it on nothing, but for the first one's vulnerability.
    public static readonly EnemyAction SomberDanceNear = new(ActionId.SomberDanceNear)
    {
        Cast = new() { AnimationLock = 2.8f },
        Effects = [Damage(VulnerableTo(StatusId.PhysicalVulnerabilityUp, requiredMitigation: 1f), TankBuster)],
        Timing = new() { ImpactDelay = 1.30f },
    };

    // About 170k in all, four times in 3.2s. No one hit kills a tank, but the four do: two tanks need some
    // mitigation through them, one alone a lot more (a real one has lived on 42%).
    private static readonly Distribution AkhMornStack = ByHeadcount((1, TankBuster.MinMit(0.4f)), (2, AnyMitigation), (3, TankBuster), (4, Normal));

    public static readonly EnemyAction AkhMornUsurperHit = new(ActionId.AkhMornUsurperHit)
    {
        Cast = new() { AnimationLock = 1.1f },
        Effects = [
            Damage(VulnerableTo(StatusId.DarknessDesign), split: AkhMornStack),
            ApplyStatus(StatusId.LightsDesign, 3.96f, atImpact: true)
        ],
        Timing = new() { ImpactDelay = 0.63f },
    };

    public static readonly EnemyAction AkhMornOracleHit = new(ActionId.AkhMornOracleHit)
    {
        Cast = new() { AnimationLock = 1.1f },
        Effects = [
            Damage(VulnerableTo(StatusId.LightsDesign), split: AkhMornStack),
            ApplyStatus(StatusId.DarknessDesign, 3.96f, atImpact: true)
        ],
        Timing = new() { ImpactDelay = 0.63f },
    };

    public static readonly EnemyAction UsurperAutoAttackP4 = new(ActionId.UsurperAutoAttackP4)
    {
        Cast = new() { AnimationLock = 0.1f },
        Effects = [Damage(TankBuster)],
        Timing = new() { ImpactDelay = 0.81f },
    };

    public static readonly EnemyAction GreatWyrmAutoAttack = new(ActionId.GreatWyrmAutoAttack)
    {
        Cast = new() { AnimationLock = 0.1f },
        Effects = [Damage(TankBuster)],
        Timing = new() { ImpactDelay = 0.63f },
    };

    // Five have lived through it, and six have lost three; UNVERIFIED how few can.
    public static readonly EnemyAction MornAfah = new(ActionId.MornAfah)
    {
        Cast = new() { AnimationLock = 1.1f },
        Effects = [Damage(split: Stack(5))],
        Timing = new() { ImpactDelay = 0.63f },
    };

    public static readonly EnemyAction Knockdown = new(ActionId.Knockdown)
    {
        Cast = new() { AnimationLock = 2.1f },
        Effects = [ApplyStatus(StatusId.DownForTheCount, 67.4f)],
        Timing = new() { ImpactDelay = 0.53f },
    };

    public static readonly EnemyAction CrystallizeTimeUsurper = new(ActionId.CrystallizeTimeUsurper)
    {
        Cast = new() { AnimationLock = 3.1f },
    };

    public static readonly EnemyAction CrystallizeTimeOracle = new(ActionId.CrystallizeTimeOracle)
    {
        Cast = new() { AnimationLock = 4.1f },
        Effects = [Damage(), DamageFragment],
        Timing = new() { ImpactDelay = 1.15f },
    };

    public static readonly EnemyAction EdgeOfOblivion = new(ActionId.EdgeOfOblivion)
    {
        Cast = new() { AnimationLock = 2.1f },
        Effects = [Damage()],
        Timing = new() { ImpactDelay = 0.94f },
    };

    // The Fragment keeps retail's battalion 0, and a friendly caster's ActionEffect plays no
    // animation; a hostile helper on its spot casts this beside the Fragment's own cast to show it.
    public static readonly EnemyAction EdgeOfOblivionAnimation = EdgeOfOblivion with { Area = new() { AdjustTargets = Nobody }, Effects = [] };

    public static readonly EnemyAction Maelstrom = new(ActionId.Maelstrom)
    {
        Cast = new() { AnimationLock = 1.1f },
        Effects = [Damage(Lethal), DamageFragment],
        Timing = new() { ImpactDelay = 0.93f },
    };

    // Only a Wyrmclaw holder survives the blast, and it takes the Wyrmclaw off.
    public static readonly EnemyAction LongingOfTheLost = new(ActionId.LongingOfTheLost)
    {
        Cast = new() { AnimationLock = 2.1f },
        Effects = [Damage(ProtectedBy(StatusId.Wyrmclaw), Lethal), RemoveStatus(StatusId.Wyrmclaw, atImpact: true)],
        Timing = new() { ImpactDelay = 0.62f },
    };

    public static readonly EnemyAction JoylessDragonsong = new(ActionId.JoylessDragonsong)
    {
        Cast = new() { AnimationLock = 2.1f },
        Effects = [Damage(Lethal)],
        Timing = new() { ImpactDelay = 0.8f },
        DeathExplanation = "a dragon head kept a catch",
    };

    // Hits its holder too; only the others are pushed, away from the holder.
    public static readonly EnemyAction DarkAero = new(ActionId.DarkAero)
    {
        Cast = new() { AnimationLock = 1.1f, FaceTarget = false },
        Effects = [Damage(), ApplyMagicVuln(0.95f), On(ExceptCastTarget, Knockback(KnockbackId.DarkAero, 0.81f))],
        Timing = new() { ImpactDelay = 0.61f },
    };

    public static readonly EnemyAction TidalLightFirst = new(ActionId.TidalLightFirst)
    {
        Cast = new() { AnimationLock = 2.1f },
        Effects = [Damage(Lethal), DamageFragment],
        Timing = new() { ImpactDelay = 0.93f },
    };

    public static readonly EnemyAction TidalLightRest = new(ActionId.TidalLightRest)
    {
        Cast = new() { AnimationLock = 2.1f },
        Effects = [Damage(Lethal), DamageFragment],
        Timing = new() { ImpactDelay = 0.93f },
    };

    public static readonly EnemyAction Quietus = new(ActionId.Quietus)
    {
        Cast = new() { AnimationLock = 1.1f },
        Effects = [Damage(), DamageFragment],
        Timing = new() { ImpactDelay = 0.62f },
    };

    // The sheet's bar is too short to take the ActionEffect offset off; retail shows it whole.
    public static readonly EnemyAction HallowedWingsSwap = new(ActionId.HallowedWingsSwap)
    {
        Cast = new() { AnimationLock = 1.4f, CastSecondsOverride = 0.2f },
    };

    // Hits and pushes everyone in its 40y x 50y rectangle, in order of distance along the Usurper's
    // facing. The front four take the wing, the first as a tank buster, die to it if they still
    // carry the first wing's Magic Vuln Up, and gain it; the rest take a lighter hit. Without it no
    // tank needs mitigation (about 100k in front). With it real tanks take about 420k in front and live on
    // their 40% cooldown, and about 130k behind.
    public static readonly EnemyAction HallowedWingsKnockback = new(ActionId.HallowedWingsKnockback)
    {
        Cast = new() { AnimationLock = 2.1f },
        Effects =
        [
            On(Front(4), 
                    Damage(VulnerableTo(StatusId.MagicVulnerabilityUp, tankMitigation: 0f),
                        split: WildCharge(front: 1, frontHit: new(VulnerableTo(StatusId.MagicVulnerabilityUp, tankMitigation: 0.4f), TankBuster))),
                    ApplyMagicVuln(6f, atImpact: true, inActionEffect: false)
            ),
            On(BehindFront(4), Damage()),
            Knockback(KnockbackId.HallowedWings, 1.36f, ignoresKbi: false),
            DamageFragment,
        ],
        Timing = new() { ImpactDelay = 1.8f },
    };

    // -- P5 --

    // Pandora's own swing (PandoraAttack) hits no one; a helper lands this on each tank.
    public static readonly EnemyAction PandoraAutoAttack = new(ActionId.PandoraAutoAttack)
    {
        Cast = new() { AnimationLock = 0.6f, FaceTarget = false },
        Effects = [Damage()],
        Timing = new() { ImpactDelay = 0.64f },
    };

    public static readonly EnemyAction FulgentBlade = new(ActionId.FulgentBlade)
    {
        Cast = new() { AnimationLock = 3.1f },
        Effects = [Damage()],
        Timing = new() { ImpactDelay = 1.12f },
    };

    public static readonly EnemyAction PathOfLightFirst = new(ActionId.PathOfLightFirst)
    {
        Cast = new() { OmenDelay = 5f, AnimationLock = 2.1f },
        Effects = [Damage(Lethal)],
    };

    public static readonly EnemyAction PathOfDarknessFirst = PathOfLightFirst with { ActionId = ActionId.PathOfDarknessFirst };

    public static readonly EnemyAction PathOfLightRest = new(ActionId.PathOfLightRest)
    {
        Cast = new() { AnimationLock = 2.1f },
        Effects = [Damage(Lethal)],
        Timing = new() { ImpactDelay = 0.63f },
    };

    public static readonly EnemyAction PathOfDarknessRest = PathOfLightRest with
    {
        ActionId = ActionId.PathOfDarknessRest,
        Timing = new() { ImpactDelay = 0.62f },
    };

    // Both stacks land on one tick: whoever stands in both dies to the second.
    public static readonly EnemyAction AkhMornPandoraLeft = new(ActionId.AkhMornPandoraLeft)
    {
        Cast = new() { AnimationLock = 2.1f, FaceTarget = false },
        Effects = [Damage(VulnToMagic, split: Stack(4)), ApplyMagicVuln(0.95f)],
        Timing = new() { ImpactDelay = 0.34f },
    };

    public static readonly EnemyAction AkhMornPandoraRight = AkhMornPandoraLeft with
    {
        ActionId = ActionId.AkhMornPandoraRight,
        Timing = new() { ImpactDelay = 0.36f },
    };

    // A tank's invulnerability holds whatever a wing does to them, both cleaves and a buster on top included.
    private static VulnSpec OrInvulnerable(VulnSpec vulns)
        => vulns.ProtectedBy(StatusId.HallowedGround).ProtectedBy(StatusId.Holmgang).ProtectedBy(StatusId.LivingDead).ProtectedBy(StatusId.Superbolide);

    // About 450k before mitigation in real pulls, on 234k HP: a tank has to halve it or be invulnerable.
    private static readonly Severity WingsHit = TankBuster.MinMit(0.5f);

    // 120° either side of a line 60° off the boss's facing; the boss keeps facing the tank, as
    // the cleave resource carries the turn itself.
    public static readonly EnemyAction WingsCleaveLight = new(ActionId.WingsCleaveLight)
    {
        Cast = new() { AnimationLock = 3.6f, Rotation = MathF.PI / 3f },
        Area = new() { Size = 2f * MathF.PI / 3f },
        Effects = [Damage(OrInvulnerable(VulnerableTo(StatusId.PhysicalVulnerabilityUp)), WingsHit), ApplyPhysicalVuln(3.96f, atImpact: true)],
        Timing = new() { ImpactDelay = 0.82f },
    };

    public static readonly EnemyAction WingsCleaveDark = WingsCleaveLight with
    {
        ActionId = ActionId.WingsCleaveDark,
        Cast = new() { AnimationLock = 3.6f, Rotation = -MathF.PI / 3f },
        Timing = new() { ImpactDelay = 0.8f },
    };

    public static readonly EnemyAction WingsBusterLight = new(ActionId.WingsBusterLight)
    {
        Cast = new() { AnimationLock = 1.1f, FaceTarget = false },
        Effects = [Damage(OrInvulnerable(VulnToMagic), WingsHit), ApplyMagicVuln(3.96f, atImpact: true)],
        Timing = new() { ImpactDelay = 0.63f },
    };

    public static readonly EnemyAction WingsBusterDark = WingsBusterLight with
    {
        ActionId = ActionId.WingsBusterDark,
        Timing = new() { ImpactDelay = 0.46f },
    };

    public static readonly EnemyAction ParadiseTowerExplosion = new(ActionId.ParadiseTowerExplosion)
    {
        Cast = new() { AnimationLock = 2.1f },
        Effects = [Damage(VulnToMagic), ApplyMagicVuln(6.96f, atImpact: true)],
        Timing = new() { ImpactDelay = 0.64f },
    };

    public static readonly EnemyAction ParadiseTowerFailure = new(ActionId.ParadiseTowerFailure)
    {
        Cast = new() { AnimationLock = 2.1f },
        Effects = [Damage(Lethal)],
        DeathExplanation = "tower soaked by fewer than two",
        Timing = new() { ImpactDelay = 0.67f },
    };

    // A line stack; only its front bait takes the resistance down. A second hit of the same colour
    // kills, and so does both lines of one round.
    private static EnemyAction CruelPath(uint actionId, ushort resistanceDown) => new(actionId)
    {
        Cast = new() { AnimationLock = 2.1f },
        Effects =
        [
            Damage(VulnToMagic.VulnerableTo(resistanceDown), split: Stack(4)),
            ApplyMagicVuln(0.96f),
            On(Front(1), ApplyStatus(resistanceDown, 15.95f, atImpact: true)),
        ],
        Timing = new() { ImpactDelay = 0.95f },
    };

    public static readonly EnemyAction CruelPathOfLight = CruelPath(ActionId.CruelPathOfLight, StatusId.LightResistanceDown);
    public static readonly EnemyAction CruelPathOfDarkness = CruelPath(ActionId.CruelPathOfDarkness, StatusId.DarkResistanceDown);

    public static readonly EnemyAction CruelPathOfLightEcho = new(ActionId.CruelPathOfLightEcho)
    {
        Cast = new() { AnimationLock = 2.1f },
        Effects = [Damage(Lethal)],
        Timing = new() { ImpactDelay = 0.54f },
    };

    public static readonly EnemyAction CruelPathOfDarknessEcho = CruelPathOfLightEcho with { ActionId = ActionId.CruelPathOfDarknessEcho };

    // Takes a tank's limit break, or an invuln for its holder. UNVERIFIED how much less exactly: worked
    // out from what it did to parties under one, and the weakest jobs' share asked of tanks too.
    public static readonly EnemyAction PandorasBox = new(ActionId.PandorasBox)
    {
        Cast = new() { AnimationLock = 6.1f },
        Effects = [Damage(Normal.MinMit(0.75f))],
        Timing = new() { ImpactDelay = 2.62f },
    };
}
