using System.Collections.Generic;
using System.Linq;
using static AnoMech.Scenarios.ScenarioSetting;

namespace AnoMech.Scenarios.Fru.P2MirrorMirror;

public static class FruP2MirrorMirrorSettings
{
    public static IEnumerable<ScenarioSetting> Describe(FruP2MirrorMirrorStateOverrides o) =>
    [
        Indexed("Blue mirror", () => o.BlueOctant, v => o.BlueOctant = v, "N", "NE", "E", "SE", "S", "SW", "W", "NW"),
        Indexed("Red mirrors, clockwise from blue", () => o.RedPattern, v => o.RedPattern = v,
            FruP2MirrorMirrorState.RedPatterns.Select(p => $"{p.First * 45}° and {p.Second * 45}°").ToArray()),
        Of("Banish III", () => o.Pairs, v => o.Pairs = v, ("Pairs", true), ("Spread", false)),
    ];
}
