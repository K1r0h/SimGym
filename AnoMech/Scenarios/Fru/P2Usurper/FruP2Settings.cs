using System.Collections.Generic;
using AnoMech.Scenarios.Fru.P2DiamondDust;
using AnoMech.Scenarios.Fru.P2LightRampant;
using AnoMech.Scenarios.Fru.P2MirrorMirror;

namespace AnoMech.Scenarios.Fru.P2Usurper;

public static class FruP2Settings
{
    public static IEnumerable<ScenarioSetting> Describe(FruP2StateOverrides o) =>
    [
        .. FruP2DiamondDustSettings.Describe(o.DiamondDust).Under("Diamond Dust"),
        ScenarioSetting.Role("Aimed at", () => o.HallowedRayTarget, v => o.HallowedRayTarget = v) with { Section = "Hallowed Ray" },
        .. FruP2MirrorMirrorSettings.Describe(o.MirrorMirror).Under("Mirror, Mirror"),
        .. FruP2LightRampantSettings.Describe(o.LightRampant).Under("Light Rampant"),
        .. FruP2IntermissionSettings.Describe(o.Intermission).Under("Intermission"),
    ];
}
