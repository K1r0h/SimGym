using System.Collections.Generic;

namespace AnoMech.Scenarios.Fru.P3UltimateRelativity;

public static class FruP3UltimateRelativitySettings
{
    public static IEnumerable<ScenarioSetting> Describe(FruP3UltimateRelativityStateOverrides o) =>
    [
        ScenarioSetting.Of("Dark Blizzard", () => o.DpsIce, v => o.DpsIce = v, ("Long DPS", true), ("Short support", false)),
    ];
}
