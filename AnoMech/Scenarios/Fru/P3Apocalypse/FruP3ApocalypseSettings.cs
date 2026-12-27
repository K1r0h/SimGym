using System.Collections.Generic;
using static AnoMech.Scenarios.ScenarioSetting;

namespace AnoMech.Scenarios.Fru.P3Apocalypse;

public static class FruP3ApocalypseSettings
{
    public static IEnumerable<ScenarioSetting> Describe(FruP3ApocalypseStateOverrides o) =>
    [
        new("Swaps (NA)", ["Static spreads", "Permaswap"], () => o.Permaswap ? 1 : 0, index => o.Permaswap = index == 1),
        Indexed("First lights", () => o.Rotation, v => o.Rotation = v, "N/S", "NE/SW", "E/W", "SE/NW"),
        Of("Rotation", () => o.Clockwise, v => o.Clockwise = v, ("CW", true), ("CCW", false)),
        Role("Spirit Taker", () => o.SpiritTakerTarget, v => o.SpiritTakerTarget = v),
    ];
}
