using System;

namespace AnoMech.Core.UserActions;

// What makes two hits or two heals of the same size differ. From FRU kills: a player's heal is critical about one time in
// four, for 1.6 times as much, and none of 6,000 boss hits were critical.
internal static class NumberRolls
{
    private const float Spread = 0.05f, CriticalChance = 0.25f, Critical = 1.60f;

    // Off in tests that check a number.
    public static bool Enabled { get; set; } = true;

    public static float Hit() => Enabled ? 1f + Spread * (2f * Random.Shared.NextSingle() - 1f) : 1f;

    public static (float Factor, bool IsCritical) Heal()
        => Enabled && Random.Shared.NextSingle() < CriticalChance ? (Hit() * Critical, true) : (Hit(), false);
}
