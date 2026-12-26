using System.Collections.Generic;
using AnoMech.Scenarios.Fru.P4CrystallizeTime;
using AnoMech.Scenarios.Fru.P4DarklitDragonsong;

namespace AnoMech.Scenarios.Fru.P4UsurperAndOracle;

public static class FruP4Settings
{
    public static IEnumerable<ScenarioSetting> Describe(FruP4StateOverrides o) =>
    [
        FruP4AkhMorn.Setting(() => o.SixTwoAkhMorn, v => o.SixTwoAkhMorn = v) with { Section = "Akh Morn" },
        .. FruP4DarklitDragonsongSettings.Describe(o.Darklit).Under("Darklit Dragonsong"),
        .. FruP4CrystallizeTimeSettings.Describe(o.Crystallize).Under("Crystallize Time"),
    ];
}
