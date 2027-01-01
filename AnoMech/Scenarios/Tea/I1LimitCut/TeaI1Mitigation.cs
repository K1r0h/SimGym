using System;
using AnoMech.Core.Game.Ai;
using AnoMech.Core.SimObjects;
using AnoMech.Core.UserActions;

namespace AnoMech.Scenarios.Tea.I1LimitCut;

// Level 80 bot mitigation for the Limit Cut intermission, on the intermission's clock. Cruise Chaser stays untargetable,
// so only party shields, regens and reductions apply.
internal static class TeaI1Mitigation
{
    // UNVERIFIED at level 80: Troubadour's recast (120 s before the level 88 trait) and reduction (10% vs 15%).
    private const uint Troubadour = 7405;
    // UNVERIFIED at level 80: Divine Veil's self-triggering shield.
    private const uint ShakeItOff = 7388, DivineVeil = 3540;
    private const uint Temperance = 16536, MedicaII = 133;
    private const uint SacredSoil = 188, Succor = 186, WhisperingDawn = 16537;

    private static readonly PlannedMitigation[] Plan =
    [
        // Alpha Sword and Super Blassty Charge (numbers 1-8): shields and regens go out while the party is still grouped.
        new(3.0f, JobId.Scholar, Succor),
        new(4.0f, JobId.Paladin, DivineVeil),
        new(4.5f, JobId.Warrior, ShakeItOff),
        new(5.5f, JobId.WhiteMage, MedicaII),
        new(6.0f, JobId.Scholar, WhisperingDawn),
        // Temperance reaches both halves once they split across the arena.
        new(12.0f, JobId.WhiteMage, Temperance),

        // J Kick (standalone only; skipped when handing over to P2).
        new(30.0f, JobId.Scholar, Succor),
        new(30.2f, JobId.Scholar, SacredSoil),
        new(30.5f, JobId.WhiteMage, MedicaII),
        new(31.0f, JobId.Bard, Troubadour),
    ];

    public static void Schedule(SimWorld world, Func<SimEnemy?> cruiseChaser, float startsAt = 0f, float until = float.PositiveInfinity)
        => BotMitigation.Schedule(world, startsAt, Array.FindAll(Plan, press => press.At < until), cruiseChaser, () => null);
}
