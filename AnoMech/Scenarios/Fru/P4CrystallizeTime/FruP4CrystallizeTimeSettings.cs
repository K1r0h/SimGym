using System;
using System.Collections.Generic;
using System.Linq;
using static AnoMech.Scenarios.ScenarioSetting;

namespace AnoMech.Scenarios.Fru.P4CrystallizeTime;

public static class FruP4CrystallizeTimeSettings
{
    private static readonly (string Label, CrystallizeDebuff[]? Debuffs)[] PlayerChoices =
    [
        (ScenarioSetting.Random, null),
        ("Red + Ice", [CrystallizeDebuff.RedIce]),
        ("Red + Aero", [CrystallizeDebuff.RedAero]),
        ("Blue + Darkness", [CrystallizeDebuff.BlueDarkness]),
        ("Blue + Ice / Water / Eruption", [CrystallizeDebuff.BlueIce, CrystallizeDebuff.BlueWater, CrystallizeDebuff.BlueEruption]),
    ];

    // Without the Akh Morn, whose split the full phase picks once for both.
    public static IEnumerable<ScenarioSetting> Describe(FruP4CrystallizeTimeStateOverrides o) =>
    [
        new("Your debuffs", PlayerChoices.Select(choice => choice.Label).ToList(),
            () => o.PlayerDebuffs is { } forced ? Array.FindIndex(PlayerChoices, choice => choice.Debuffs?.SequenceEqual(forced) == true) : 0,
            index => o.PlayerDebuffs = PlayerChoices[index].Debuffs),
        Of("Slowed hourglasses", () => o.SlowNorthwest, v => o.SlowNorthwest = v, ("NW + SE", true), ("NE + SW", false)),
        Of("Last safe corner", () => o.Corner, v => o.Corner = v, Enum.GetValues<CrystallizeCorner>().Select(corner => (corner.ToString(), corner)).ToArray()),
    ];
}
