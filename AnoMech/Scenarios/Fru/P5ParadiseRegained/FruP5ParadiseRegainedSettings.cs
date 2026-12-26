using System.Collections.Generic;
using static AnoMech.Scenarios.ScenarioSetting;

namespace AnoMech.Scenarios.Fru.P5ParadiseRegained;

public static class FruP5ParadiseRegainedSettings
{
    public static IEnumerable<ScenarioSetting> Describe(FruP5ParadiseRegainedStateOverrides o) =>
    [
        Of("First wing", () => o.DarkFirst, v => o.DarkFirst = v, ("Dark", true), ("Light", false)),
        Of("Second tower", () => o.EastSecond, v => o.EastSecond = v, ("East", true), ("West", false)),
    ];
}
