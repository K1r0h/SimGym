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

    // -- P1 --
    public static readonly EnemyAction LivingLiquidAttack = AutoAttack(ActionId.LivingLiquidAttack, 0.52f);
    public static readonly EnemyAction LiquidHandAttack = AutoAttack(ActionId.LiquidHandAttack, 0.53f);
    public static readonly EnemyAction JagdDollAttack = AutoAttack(ActionId.JagdDollAttack, 0.52f);

    // Both cleaves are 90° wide: their tank takes them, anyone else in one dies.
    public static readonly EnemyAction FluidSwing = new(ActionId.FluidSwing)
    {
        Cast = new() { AnimationLock = 2.1f },
        Area = new() { Size = MathF.PI / 4f },
        Effects = [On(OnlyCastTarget, Damage(TankBuster), WaterResistanceDown), On(ExceptCastTarget, Damage(Lethal))],
        Timing = new() { ImpactDelay = 0.80f },
    };

    public static readonly EnemyAction FluidStrike = new(ActionId.FluidStrike)
    {
        Cast = new() { AnimationLock = 2.1f },
        Area = new() { Size = MathF.PI / 4f },
        Effects = [On(OnlyCastTarget, Damage(TankBuster), WaterResistanceDown), On(ExceptCastTarget, Damage(Lethal))],
        Timing = new() { ImpactDelay = 0.78f },
    };

    public static readonly EnemyAction Cascade = Raidwide(ActionId.Cascade, 4.1f, 1.60f) with { Effects = [WaterDamage()] };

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
        Area = new() { AdjustTargets = CasterFirst },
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

    // Its holder takes it; anyone else within 6y dies short of an invuln.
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
