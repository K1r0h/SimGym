using System.Collections.Generic;

namespace AnoMech.Scenarios.Fru.P4DarklitDragonsong;

public static class FruP4DarklitDragonsongSettings
{
    // Without the Akh Morn, whose split the full phase picks once for both.
    public static IEnumerable<ScenarioSetting> Describe(FruP4DarklitDragonsongStateOverrides o) =>
    [
        ScenarioSetting.Of("Hallowed Wings", () => o.EastWing, v => o.EastWing = v, ("East", true), ("West", false)),
    ];
}
