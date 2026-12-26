using System.Collections.Generic;
using static AnoMech.Scenarios.ScenarioSetting;

namespace AnoMech.Scenarios.Fru.P5FulgentBlade;

public static class FruP5FulgentBladeSettings
{
    public static IEnumerable<ScenarioSetting> Describe(FruP5FulgentBladeStateOverrides o) =>
    [
        Indexed("Starting pocket", () => o.PositionIndex, v => o.PositionIndex = v, "S", "N", "E", "W"),
        Of("Mirrored", () => o.Mirrored, v => o.Mirrored = v, ("No", false), ("Yes", true)),
    ];
}
