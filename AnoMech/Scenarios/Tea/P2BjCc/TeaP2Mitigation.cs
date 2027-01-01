using System;
using AnoMech.Core.Game.Ai;
using AnoMech.Core.SimObjects;
using AnoMech.Core.UserActions;

namespace AnoMech.Scenarios.Tea.P2BjCc;

// Level 80 bot mitigation for P2 (Brute Justice and Cruise Chaser), on the phase's clock, and when there is time to be raised.
internal static class TeaP2Mitigation
{
    // Reprisal, Feint and Addle are 10 s at level 80 (15 s is a level 98 trait); keep each within 10 s of its hit.
    private const uint Reprisal = 7535, Feint = 7549, Addle = 7560;
    // UNVERIFIED at level 80: Troubadour's recast (120 s before the level 88 trait) and reduction (10% vs 15%).
    private const uint Troubadour = 7405;
    // UNVERIFIED at level 80: Divine Veil's self-triggering shield.
    private const uint ShakeItOff = 7388, DivineVeil = 3540;
    private const uint Rampart = 7531, Vengeance = 44, ThrillOfBattle = 40, RawIntuition = 3551, NascentFlash = 16464;
    private const uint Sentinel = 17, Bulwark = 22, Sheltron = 3542;
    // UNVERIFIED at level 80: Plenary Indulgence's 10% mitigation. Divine Benison has 1 charge (30 s).
    private const uint Plenary = 7433, Temperance = 16536, MedicaII = 133, DivineBenison = 7432, AfflatusRapture = 16534;
    // Recitation is 90 s at level 80; UNVERIFIED: Deployment Tactics' recast (120 s before the level 88 trait).
    private const uint SacredSoil = 188, FeyIllumination = 16538, Succor = 186, Indomitability = 3583;
    private const uint WhisperingDawn = 16537, Consolation = 16546, Recitation = 16542, Adloquium = 185, DeploymentTactics = 3585;

    private static readonly PlannedMitigation[] Party =
    [
        // J Kick
        new(0.2f, JobId.Scholar, Succor),
        new(0.5f, JobId.Scholar, SacredSoil),
        new(0.5f, JobId.WhiteMage, MedicaII),
        new(0.8f, JobId.Paladin, DivineVeil),

        // Whirlwind 1
        new(11.0f, JobId.Scholar, Succor),

        // Recovery right after Photon 1 leaves everyone on 1 HP
        new(39.5f, JobId.WhiteMage, MedicaII),
        new(39.6f, JobId.Scholar, Indomitability),
        new(39.8f, JobId.WhiteMage, AfflatusRapture),
        new(40.0f, JobId.Scholar, WhisperingDawn),

        // First Crashing Wave and Crashing Thunder: deployed while the party is still within reach, before splitting north and west.
        new(47.0f, JobId.Scholar, Recitation),
        new(47.3f, JobId.Scholar, Adloquium),
        new(47.9f, JobId.Scholar, DeploymentTactics),
        new(48.5f, JobId.Warrior, ShakeItOff),
        new(49.0f, JobId.WhiteMage, Temperance),
        new(49.5f, JobId.Bard, Troubadour),
        new(50.0f, JobId.Scholar, FeyIllumination),

        // Second Crashing Wave and Crashing Thunder
        new(79.5f, JobId.Scholar, Succor),
        new(80.0f, JobId.Scholar, SacredSoil),
        new(80.5f, JobId.WhiteMage, Plenary),
        new(80.8f, JobId.WhiteMage, MedicaII),
        new(81.0f, JobId.Scholar, Consolation),

        // Whirlwind 2
        new(99.5f, JobId.Paladin, DivineVeil),
        new(101.0f, JobId.Scholar, Succor),
        new(101.5f, JobId.Scholar, WhisperingDawn),
        new(102.0f, JobId.WhiteMage, MedicaII),

        // Third Crashing Wave and Crashing Thunder
        new(109.5f, JobId.Scholar, Succor),
        new(110.0f, JobId.Scholar, SacredSoil),
        new(110.5f, JobId.WhiteMage, MedicaII),

        // Recovery after tank Photon 2 and shields for Double Rocket Punch
        new(144.3f, JobId.WhiteMage, AfflatusRapture),
        new(144.5f, JobId.Scholar, Indomitability),
        new(145.0f, JobId.WhiteMage, MedicaII),
        new(145.5f, JobId.Scholar, SacredSoil),
        new(146.5f, JobId.Warrior, ShakeItOff),
        new(147.0f, JobId.Scholar, Succor),

        // Whirlwind 3 and Whirlwind 4
        new(168.0f, JobId.Scholar, Recitation),
        new(168.3f, JobId.Scholar, Adloquium),
        new(168.9f, JobId.Scholar, DeploymentTactics),
        new(169.0f, JobId.WhiteMage, Temperance),
        new(169.5f, JobId.Bard, Troubadour),
        new(170.0f, JobId.Scholar, FeyIllumination),
        new(170.5f, JobId.WhiteMage, Plenary),
        new(171.0f, JobId.WhiteMage, MedicaII),
        new(175.5f, JobId.Scholar, SacredSoil),
        new(176.0f, JobId.Scholar, Indomitability),
        new(177.0f, JobId.Scholar, Succor),
    ];

    private static readonly PlannedMitigation[] OnCruiseChaser =
    [
        // Whirlwind 1
        new(10.5f, JobId.Paladin, Reprisal),
        new(10.5f, JobId.BlackMage, Addle),

        // Whirlwind 2
        new(100.5f, JobId.Paladin, Reprisal),
        new(100.5f, JobId.BlackMage, Addle),

        // Whirlwind 3 and Whirlwind 4
        new(170.0f, JobId.Paladin, Reprisal),
        new(170.0f, JobId.Monk, Feint),
    ];

    private static readonly PlannedMitigation[] OnBruteJustice =
    [
        // Earth Missile Ice / Brute Justice autos
        new(67.5f, JobId.Warrior, Rampart),

        // Flarethrower cone
        new(89.5f, JobId.Warrior, Vengeance),
        new(90.0f, JobId.Warrior, ThrillOfBattle),

        // Third lightning if on main tank
        new(111.0f, JobId.Warrior, RawIntuition),

        // Double Rocket Punch (shared by both tanks)
        new(147.5f, JobId.Warrior, Reprisal),
        new(147.5f, JobId.Dragoon, Feint),
        new(148.0f, JobId.WhiteMage, DivineBenison, OnTank: true),
        new(149.0f, JobId.Warrior, RawIntuition),
        new(149.0f, JobId.Paladin, Sheltron),
    ];

    // Hidden Mines popped by the off tank, plus third lightning on off tank.
    private static readonly PlannedMitigation[] OnOffTank =
    [
        new(66.5f, JobId.Paladin, Sentinel),
        new(66.8f, JobId.Paladin, Rampart),
        new(67.0f, JobId.Paladin, Bulwark),
        new(67.2f, JobId.WhiteMage, DivineBenison, OnTank: true),
        new(67.5f, JobId.Paladin, Sheltron),
        new(67.5f, JobId.Warrior, NascentFlash, OnTank: true),

        new(111.0f, JobId.Paladin, Sheltron),
    ];

    // After Photon 1, after Whirlwind 2, and after Gavel.
    private static readonly float[] Gaps = [40.5f, 105.0f, 136.0f];

    public static void Schedule(SimWorld world, Func<SimEnemy?> bruteJustice, Func<SimEnemy?> cruiseChaser,
        Func<SimCharacter?> bruteJusticeTank, Func<SimCharacter?> offTank,
        float startsAt = 0f, float until = float.PositiveInfinity)
    {
        PlannedMitigation[] Before(PlannedMitigation[] plan) => Array.FindAll(plan, press => press.At < until);
        BotMitigation.Schedule(world, startsAt, Before(Party), bruteJustice, bruteJusticeTank);
        BotMitigation.Schedule(world, startsAt, Before(OnCruiseChaser), cruiseChaser, offTank);
        BotMitigation.Schedule(world, startsAt, Before(OnBruteJustice), bruteJustice, bruteJusticeTank);
        BotMitigation.Schedule(world, startsAt, Before(OnOffTank), bruteJustice, offTank);
        foreach (var gap in Gaps)
            if (gap > startsAt && gap < until) world.Raises.Gap(gap - startsAt, TeaConstants.Geometry.ArenaRadius);
    }
}
