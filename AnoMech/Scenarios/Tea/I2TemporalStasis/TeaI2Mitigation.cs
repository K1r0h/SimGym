using System;
using AnoMech.Core.Game.Ai;
using AnoMech.Core.SimObjects;
using AnoMech.Core.UserActions;

namespace AnoMech.Scenarios.Tea.I2TemporalStasis;

// Level 80 bot mitigation for Temporal Stasis, on the intermission's clock. All bosses stay untargetable and Temporal
// Displacement freezes everyone at 16.7 s while holding status timers, so every shield and reduction goes up before the
// party splits at 8.4 s.
internal static class TeaI2Mitigation
{
    // UNVERIFIED at level 80: Troubadour's recast (120 s before the level 88 trait) and reduction (10% vs 15%).
    private const uint Troubadour = 7405;
    // UNVERIFIED at level 80: Divine Veil's self-triggering shield.
    private const uint ShakeItOff = 7388, DivineVeil = 3540;
    private const uint Temperance = 16536, MedicaII = 133, AfflatusRapture = 16534;
    // Recitation is 90 s at level 80; UNVERIFIED: Deployment Tactics' recast (120 s before the level 88 trait).
    private const uint FeyIllumination = 16538, Indomitability = 3583, WhisperingDawn = 16537;
    private const uint Recitation = 16542, Adloquium = 185, DeploymentTactics = 3585;

    private static readonly PlannedMitigation[] Plan =
    [
        // Plaint of Severity, Alpha Sword x3, and Flarethrower x2 during the time stop
        new(5.0f, JobId.Scholar, Recitation),
        new(5.3f, JobId.Scholar, Adloquium),
        new(5.9f, JobId.Scholar, DeploymentTactics),
        new(6.2f, JobId.Paladin, DivineVeil),
        new(6.5f, JobId.Warrior, ShakeItOff),
        new(7.0f, JobId.WhiteMage, Temperance),
        new(7.2f, JobId.Scholar, FeyIllumination),
        new(7.5f, JobId.Bard, Troubadour),
        new(7.8f, JobId.WhiteMage, MedicaII),
        new(8.0f, JobId.Scholar, WhisperingDawn),

        // Top-off once time resumes (standalone only; skipped when handing over to P3).
        new(26.0f, JobId.WhiteMage, AfflatusRapture),
        new(26.2f, JobId.Scholar, Indomitability),
    ];

    public static void Schedule(SimWorld world, Func<SimEnemy?> alexanderPrime, float startsAt = 0f, float until = float.PositiveInfinity)
        => BotMitigation.Schedule(world, startsAt, Array.FindAll(Plan, press => press.At < until), alexanderPrime, () => null);
}
