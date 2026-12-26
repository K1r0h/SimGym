using System.Collections.Generic;
using AnoMech.Scenarios.Fru.P5FulgentBlade;
using AnoMech.Scenarios.Fru.P5ParadiseRegained;

namespace AnoMech.Scenarios.Fru.P5Pandora;

public static class FruP5Settings
{
    // In the order the fight plays them.
    public static IEnumerable<ScenarioSetting> Describe(FruP5StateOverrides o)
    {
        for (var i = 0; i < FruP5State.FulgentBlades; i++)
        {
            foreach (var setting in FruP5FulgentBladeSettings.Describe(o.FulgentBlade[i]).Under($"Fulgent Blade {i + 1}")) yield return setting;
            if (i >= FruP5State.ParadisesRegained) continue;
            foreach (var setting in FruP5ParadiseRegainedSettings.Describe(o.ParadiseRegained[i]).Under($"Paradise Regained {i + 1}")) yield return setting;
        }
    }
}
