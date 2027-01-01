using System;

namespace AnoMech.Scenarios;

// The groups of the game's Raid Finder, in its order.
public enum DutyCategory { Savage, Extreme, Chaotic, Ultimate }

public enum Expansion { Stormblood, Shadowbringers, Endwalker, Dawntrail }

public static class DutyLabels
{
    public static string Title(this DutyCategory category) => category switch
    {
        DutyCategory.Savage => "Savage Raids",
        DutyCategory.Extreme => "Extreme Trials",
        DutyCategory.Chaotic => "Chaotic Alliance Raids",
        DutyCategory.Ultimate => "Ultimate Raids",
        _ => throw new ArgumentOutOfRangeException(nameof(category)),
    };

    // The level its raids are played at.
    public static int Level(this Expansion expansion) => 70 + 10 * (int)expansion;
}
