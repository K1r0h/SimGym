using System;

namespace AnoMech.Core.UserActions;

// What makes two hits or two heals of the same size differ. From FRU kills: a player's heal is critical about one time in
// four, for 1.6 times as much, and none of 6,000 boss hits were critical.
internal static class NumberRolls
{
    private const float Spread = 0.05f, CriticalChance = 0.25f, Critical = 1.60f, DirectChance = 0.25f;

    // Off in tests that check a number.
    public static bool Enabled { get; set; } = true;

    public static float Hit() => Enabled ? 1f + Spread * (2f * Random.Shared.NextSingle() - 1f) : 1f;

    // For an average that has critical and direct hits in it already: many of these come to the same.
    // certain: always critical, which the average has in it as well.
    public static (float Factor, bool Critical, bool Direct) Dealt(bool certain = false)
    {
        if (!Enabled) return (1f, certain, false);
        const float directHit = 1.25f;
        var average = (1f + (certain ? 1f : CriticalChance) * (Critical - 1f)) * (1f + DirectChance * (directHit - 1f));
        var critical = IsCritical(certain);
        var direct = Random.Shared.NextSingle() < DirectChance;
        return (Hit() * (critical ? Critical : 1f) * (direct ? directHit : 1f) / average, critical, direct);
    }

    public static bool IsCritical(bool certain = false) => certain || Enabled && Random.Shared.NextSingle() < CriticalChance;

    // The player's last hit as the screen had it, so that what a critical hit brings about goes by the number they saw.
    private static (uint ActionId, bool Critical)? shown;

    public static void Showed(uint actionId, bool critical) => shown = (actionId, critical || shown is { } last && last == (actionId, true));

    public static bool? TakeShown(uint actionId)
    {
        var last = shown;
        shown = null;
        return last is { } hit && hit.ActionId == actionId ? hit.Critical : null;
    }

    public static (float Factor, bool IsCritical) Heal()
        => Enabled && Random.Shared.NextSingle() < CriticalChance ? (Hit() * Critical, true) : (Hit(), false);
}
