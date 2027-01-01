using System;
using AnoMech.Core.Game.Ai;
using AnoMech.Core.SimObjects;
using AnoMech.Core.UserActions;

namespace AnoMech.Scenarios.Tea.P4PerfectAlexander;

// Level 80 bot mitigation for P4 (Perfect Alexander), on the phase's clock, and when there is time to be raised.
// Nothing is pressed during Ordained Stillness windows (around 23.2 s, 34.3 s, 98.0 s, and 102.0 s).
internal static class TeaP4Mitigation
{
    // Reprisal, Feint and Addle are 10 s at level 80 (15 s is a level 98 trait); keep each within 10 s of its hit.
    private const uint Reprisal = 7535, Feint = 7549, Addle = 7560;
    // UNVERIFIED at level 80: Troubadour's recast (120 s before the level 88 trait) and reduction (10% vs 15%).
    private const uint Troubadour = 7405;
    // UNVERIFIED at level 80: Divine Veil's self-triggering shield.
    private const uint ShakeItOff = 7388, DivineVeil = 3540, Holmgang = 43, HallowedGround = 30;
    private const uint Rampart = 7531, Vengeance = 44, ThrillOfBattle = 40, RawIntuition = 3551;
    // UNVERIFIED at level 80: Intervention grants Knight's Resolve/Benediction in the sim (level 82 trait in game).
    private const uint Sentinel = 17, Bulwark = 22, Sheltron = 3542, Intervention = 7382;
    // UNVERIFIED at level 80: Plenary Indulgence's 10% mitigation. Divine Benison has 1 charge (30 s).
    private const uint Plenary = 7433, Temperance = 16536, MedicaII = 133, DivineBenison = 7432, AfflatusRapture = 16534;
    // Recitation is 90 s at level 80; UNVERIFIED: Deployment Tactics' recast (120 s before the level 88 trait).
    private const uint SacredSoil = 188, FeyIllumination = 16538, Succor = 186, Indomitability = 3583;
    private const uint WhisperingDawn = 16537, Consolation = 16546, Recitation = 16542, Adloquium = 185, DeploymentTactics = 3585;

    private static readonly PlannedMitigation[] Party =
    [
        // Optical Sight: spread and stack in either order
        new(42.0f, JobId.Scholar, Succor),
        new(43.0f, JobId.Scholar, SacredSoil),
        new(43.5f, JobId.Paladin, DivineVeil),
        new(44.0f, JobId.Warrior, ShakeItOff),
        new(44.5f, JobId.WhiteMage, Plenary),
        new(44.8f, JobId.WhiteMage, MedicaII),
        new(48.0f, JobId.Scholar, Indomitability),
        new(49.0f, JobId.Scholar, Succor),
        new(49.5f, JobId.WhiteMage, AfflatusRapture),

        // Fate Calibration α: Plaint of Obloquy, Solidarity and Severity; placed before spreading and well clear of Ordained Stillness.
        new(84.5f, JobId.Scholar, Recitation),
        new(84.8f, JobId.Scholar, Adloquium),
        new(85.4f, JobId.Scholar, DeploymentTactics),
        new(85.5f, JobId.WhiteMage, Temperance),
        new(86.0f, JobId.Scholar, FeyIllumination),
        new(86.2f, JobId.Scholar, WhisperingDawn),
        new(88.5f, JobId.Bard, Troubadour),

        // Ordained Capital Punishment 1 shield
        new(118.5f, JobId.Scholar, Succor),

        // Fate Calibration β: Solidarity, J Jumps, and Optical Sight (before the east march at 184.5 s, then topped for Reprobation)
        new(180.5f, JobId.Paladin, DivineVeil),
        new(181.0f, JobId.Warrior, ShakeItOff),
        new(181.5f, JobId.Scholar, Consolation),
        new(182.0f, JobId.Scholar, Succor),
        new(182.5f, JobId.Scholar, WhisperingDawn),
        new(183.0f, JobId.WhiteMage, MedicaII),
        new(193.5f, JobId.WhiteMage, MedicaII),
        new(194.0f, JobId.Scholar, Succor),
        new(194.5f, JobId.Scholar, SacredSoil),
        new(195.0f, JobId.WhiteMage, Plenary),

        // Almighty Judgment 1 and Irresistible Grace 1
        new(244.0f, JobId.Scholar, Recitation),
        new(244.3f, JobId.Scholar, Adloquium),
        new(244.9f, JobId.Scholar, DeploymentTactics),
        new(245.5f, JobId.WhiteMage, Temperance),
        new(246.0f, JobId.Scholar, FeyIllumination),
        new(246.5f, JobId.Bard, Troubadour),
        new(248.0f, JobId.Scholar, SacredSoil),
        new(248.5f, JobId.WhiteMage, MedicaII),

        // Healing the main tank back up after Holmgang on Ordained Capital Punishment 3
        new(271.8f, JobId.WhiteMage, AfflatusRapture),

        // Almighty Judgment 2 and Irresistible Grace 2
        new(290.0f, JobId.Paladin, DivineVeil),
        new(290.5f, JobId.Warrior, ShakeItOff),
        new(291.0f, JobId.Scholar, Succor),
        new(292.5f, JobId.Scholar, SacredSoil),
        new(293.0f, JobId.WhiteMage, Plenary),
        new(293.5f, JobId.WhiteMage, MedicaII),
        new(294.0f, JobId.Scholar, WhisperingDawn),
    ];

    private static readonly PlannedMitigation[] OnPerfectAlexander =
    [
        // Ordained Capital Punishment 1 (shared by both tanks) and Ordained Punishment 1
        new(116.5f, JobId.Warrior, Vengeance),
        new(117.0f, JobId.Warrior, Rampart),
        new(117.5f, JobId.Warrior, ThrillOfBattle),
        new(118.0f, JobId.Warrior, RawIntuition),
        new(116.5f, JobId.Paladin, Sentinel),
        new(117.0f, JobId.Paladin, Rampart),
        new(117.5f, JobId.Paladin, Bulwark),
        new(118.0f, JobId.Paladin, Sheltron),
        new(118.0f, JobId.WhiteMage, DivineBenison, OnTank: true),
        new(119.0f, JobId.Warrior, Reprisal),
        new(119.0f, JobId.BlackMage, Addle),
        new(120.5f, JobId.Paladin, Intervention, OnTank: true, IfNotHolding: true),

        // Ordained Capital Punishment 2 and Ordained Punishment 2 (off tank solo invulns)
        new(217.0f, JobId.Paladin, HallowedGround, IfHolding: true),

        // Irresistible Grace 1
        new(247.0f, JobId.Warrior, Reprisal),
        new(247.0f, JobId.Dragoon, Feint),
        new(247.0f, JobId.BlackMage, Addle),

        // Ordained Capital Punishment 3 and Ordained Punishment 3 (main tank solo invulns)
        new(262.0f, JobId.Warrior, Holmgang, IfHolding: true),

        // Irresistible Grace 2
        new(292.0f, JobId.Paladin, Reprisal),
        new(292.0f, JobId.Monk, Feint),
    ];

    // After Optical Sight, after Ordained Capital Punishment 1, and after Ordained Capital Punishment 2.
    private static readonly float[] Gaps = [54.0f, 126.5f, 226.5f];

    public static void Schedule(SimWorld world, Func<SimEnemy?> perfectAlexander, Func<SimCharacter?> bossTank,
        float startsAt = 0f, float until = float.PositiveInfinity)
    {
        PlannedMitigation[] Before(PlannedMitigation[] plan) => Array.FindAll(plan, press => press.At < until);
        BotMitigation.Schedule(world, startsAt, Before(Party), perfectAlexander, bossTank);
        BotMitigation.Schedule(world, startsAt, Before(OnPerfectAlexander), perfectAlexander, bossTank);
        foreach (var gap in Gaps)
            if (gap > startsAt && gap < until) world.Raises.Gap(gap - startsAt, TeaConstants.Geometry.ArenaRadius);
    }
}
