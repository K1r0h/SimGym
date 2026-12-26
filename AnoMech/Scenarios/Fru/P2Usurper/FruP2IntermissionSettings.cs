using System.Collections.Generic;
using static AnoMech.Scenarios.Fru.P2Usurper.FruP2IntermissionState;

namespace AnoMech.Scenarios.Fru.P2Usurper;

public static class FruP2IntermissionSettings
{
    public static IEnumerable<ScenarioSetting> Describe(FruP2IntermissionStateOverrides o) =>
    [
        ScenarioSetting.Of("Crystals of light fall", () => o.LightFallsAt, v => o.LightFallsAt = v,
            ("Before the rays", EarliestFall), ("After two rays", LatestFall)),
    ];
}
