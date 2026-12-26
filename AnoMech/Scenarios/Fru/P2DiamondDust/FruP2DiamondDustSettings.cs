using System.Collections.Generic;
using static AnoMech.Scenarios.ScenarioSetting;

namespace AnoMech.Scenarios.Fru.P2DiamondDust;

public static class FruP2DiamondDustSettings
{
    private static readonly string[] Octants = ["N", "NE", "E", "SE", "S", "SW", "W", "NW"];

    public static IEnumerable<ScenarioSetting> Describe(FruP2DiamondDustStateOverrides o) =>
    [
        Of("Opening kick", () => o.Axe, v => o.Axe = v, ("Axe (out)", true), ("Scythe (in)", false)),
        Of("Twin", () => o.Stillness, v => o.Stillness = v, ("Stillness", true), ("Silence", false)),
        Of("Frigid Stone", () => o.SupportsMarked, v => o.SupportsMarked = v, ("Supports", true), ("DPS", false)),
        Indexed("First icicles", () => o.FirstIcicle, v => o.FirstIcicle = v, "N/S", "NE/SW", "E/W", "SE/NW"),
        Indexed("Mirror", () => o.MirrorOctant, v => o.MirrorOctant = v, Octants),
        Indexed("Gaze", () => o.GazeOctant, v => o.GazeOctant = v, Octants),
    ];
}
