using System.Collections.Generic;
using AnoMech.Scenarios.Fru.P3Apocalypse;
using AnoMech.Scenarios.Fru.P3UltimateRelativity;

namespace AnoMech.Scenarios.Fru.P3Oracle;

public static class FruP3Settings
{
    public static IEnumerable<ScenarioSetting> Describe(FruP3StateOverrides o) =>
    [
        .. FruP3UltimateRelativitySettings.Describe(o.UltimateRelativity).Under("Ultimate Relativity"),
        .. FruP3ApocalypseSettings.Describe(o.Apocalypse).Under("Apocalypse"),
    ];
}
