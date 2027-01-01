using System;
using AnoMech.Core.Game.Ai;
using AnoMech.Core.SimObjects;
using AnoMech.Core.UserActions;

namespace AnoMech.Scenarios.Tea.P1LivingLiquid;

// Level 80 bot mitigation for P1 (Living Liquid and Liquid Hand), on the phase's clock, and when there is time to be raised.
internal static class TeaP1Mitigation
{
    // Reprisal, Feint and Addle are 10 s at level 80 (15 s is a level 98 trait); keep each within 10 s of its hit.
    private const uint Reprisal = 7535, Feint = 7549, Addle = 7560;
    // UNVERIFIED at level 80: Troubadour's recast (120 s before the level 88 trait) and reduction (10% vs 15%).
    private const uint Troubadour = 7405;
    // UNVERIFIED at level 80: Divine Veil's self-triggering shield.
    private const uint ShakeItOff = 7388, DivineVeil = 3540, Holmgang = 43, HallowedGround = 30;
    private const uint Rampart = 7531, Vengeance = 44, ThrillOfBattle = 40, RawIntuition = 3551;
    private const uint Sentinel = 17, Bulwark = 22, Sheltron = 3542;
    // UNVERIFIED at level 80: Plenary Indulgence's 10% mitigation. Divine Benison has 1 charge (30 s).
    private const uint Plenary = 7433, Temperance = 16536, MedicaII = 133, DivineBenison = 7432, AfflatusRapture = 16534;
    // Recitation is 90 s at level 80; UNVERIFIED: Deployment Tactics' recast (120 s before the level 88 trait).
    private const uint SacredSoil = 188, FeyIllumination = 16538, Succor = 186, Indomitability = 3583;
    private const uint WhisperingDawn = 16537, Consolation = 16546, Recitation = 16542, Adloquium = 185, DeploymentTactics = 3585;

    private static readonly PlannedMitigation[] Party =
    [
        // Cascade 1
        new(15.0f, JobId.Scholar, Succor),
        new(16.0f, JobId.Scholar, SacredSoil),
        new(16.5f, JobId.WhiteMage, MedicaII),
        new(17.0f, JobId.Paladin, DivineVeil),

        // Hand of Parting/Prayer, Exhaust 1, and Hand of Pain 1
        new(36.0f, JobId.Scholar, Succor),

        // Jagd Doll feeds (Reducible Complexity) and Exhaust 2
        new(44.0f, JobId.WhiteMage, MedicaII),
        new(44.5f, JobId.Scholar, WhisperingDawn),
        new(46.5f, JobId.Scholar, SacredSoil),

        // Boss Proteans 1; Vengeance has already fallen off so Shake It Off won't dispel it.
        new(68.0f, JobId.Scholar, Succor),
        new(68.5f, JobId.WhiteMage, MedicaII),
        new(69.0f, JobId.Warrior, ShakeItOff),

        // Six Splashes, Drainage, and Cascade 2
        new(77.5f, JobId.Scholar, Recitation),
        new(77.8f, JobId.Scholar, Adloquium),
        new(78.4f, JobId.Scholar, DeploymentTactics),
        new(78.5f, JobId.WhiteMage, Temperance),
        new(79.0f, JobId.Scholar, FeyIllumination),
        new(79.0f, JobId.Bard, Troubadour),
        new(79.5f, JobId.Scholar, SacredSoil),
        new(80.0f, JobId.WhiteMage, Plenary),
        new(80.5f, JobId.WhiteMage, MedicaII),
        new(82.5f, JobId.Scholar, Indomitability),
        new(83.5f, JobId.WhiteMage, AfflatusRapture),
        new(85.0f, JobId.Scholar, Succor),

        // Boss Proteans 2 and Tornado Proteans 2
        new(105.0f, JobId.Scholar, Succor),
        new(105.5f, JobId.Scholar, WhisperingDawn),
        new(106.0f, JobId.WhiteMage, MedicaII),
        new(109.5f, JobId.Scholar, SacredSoil),

        // Second set of six Splashes and final Fluid Swing
        new(124.0f, JobId.Scholar, Succor),
        new(124.5f, JobId.Scholar, Consolation),
        new(125.0f, JobId.WhiteMage, MedicaII),
        new(128.0f, JobId.Scholar, Indomitability),
        new(129.0f, JobId.WhiteMage, AfflatusRapture),
        new(130.0f, JobId.Scholar, Consolation),
    ];

    private static readonly PlannedMitigation[] OnLivingLiquid =
    [
        // Fluid Swing 1
        new(8.5f, JobId.Warrior, RawIntuition, IfHolding: true),
        new(9.0f, JobId.WhiteMage, DivineBenison, OnTank: true),

        // Cascade 1
        new(14.5f, JobId.Warrior, Reprisal),
        new(14.5f, JobId.BlackMage, Addle),

        // Fluid Swing 2, Fluid Strike if holding both, and Tornado Protean 1 with Water Resistance Down II
        new(34.5f, JobId.Warrior, Holmgang, IfHolding: true),

        // Fluid Swing 3
        new(52.0f, JobId.Warrior, Vengeance, IfHolding: true),
        new(52.5f, JobId.Warrior, RawIntuition, IfHolding: true),
        new(54.0f, JobId.WhiteMage, DivineBenison, OnTank: true),

        // Six Splashes and Drainage
        new(79.5f, JobId.Warrior, Reprisal),
        new(79.5f, JobId.Dragoon, Feint),
        new(83.5f, JobId.Warrior, Rampart),
        new(83.8f, JobId.Warrior, ThrillOfBattle),
        new(84.0f, JobId.Warrior, RawIntuition),

        // Cascade 2
        new(86.5f, JobId.Paladin, Reprisal),
        new(86.5f, JobId.Monk, Feint),

        // Tornado Proteans 2
        new(111.0f, JobId.Warrior, RawIntuition),

        // Second set of six Splashes and final Fluid Swing
    ];

    private static readonly PlannedMitigation[] OnLiquidHand =
    [
        // Fluid Strike 1, when the off tank still holds Liquid Hand
        new(34.5f, JobId.Paladin, Rampart, IfHolding: true),
        new(35.0f, JobId.Paladin, Sheltron, IfHolding: true),

        // Fluid Strike 2
        new(53.0f, JobId.Paladin, Sentinel, IfHolding: true),
        new(53.5f, JobId.Paladin, Bulwark, IfHolding: true),

        // Drainage: 39k raw, mitigated in all but one of 15 kills. Hallowed Ground wouldn't be back for Chastening Heat.
        new(83.5f, JobId.Paladin, Sentinel, IfNotHolding: true),
        new(84.0f, JobId.Paladin, Sheltron),

        // Tornado Proteans 2
        new(111.0f, JobId.Paladin, Sheltron),

        // Late autos
        new(125.5f, JobId.Paladin, Rampart),
    ];

    // After Cascade 1, after Boss Proteans 1, and after Cascade 2.
    private static readonly float[] Gaps = [22.0f, 75.5f, 93.5f];

    public static void Schedule(SimWorld world, Func<SimEnemy?> livingLiquid, Func<SimEnemy?> liquidHand,
        Func<SimCharacter?> livingLiquidTank, Func<SimCharacter?> liquidHandTank,
        float startsAt = 0f, float until = float.PositiveInfinity)
    {
        PlannedMitigation[] Before(PlannedMitigation[] plan) => Array.FindAll(plan, press => press.At < until);
        BotMitigation.Schedule(world, startsAt, Before(Party), livingLiquid, livingLiquidTank);
        BotMitigation.Schedule(world, startsAt, Before(OnLivingLiquid), livingLiquid, livingLiquidTank);
        BotMitigation.Schedule(world, startsAt, Before(OnLiquidHand), liquidHand, liquidHandTank);
        foreach (var gap in Gaps)
            if (gap > startsAt && gap < until) world.Raises.Gap(gap - startsAt, TeaConstants.Geometry.ArenaRadius);
    }
}
