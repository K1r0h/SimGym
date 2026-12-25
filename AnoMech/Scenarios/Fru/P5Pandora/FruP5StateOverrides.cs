using System.Collections.Generic;
using System.Linq;
using AnoMech.Scenarios.Fru.P5FulgentBlade;
using AnoMech.Scenarios.Fru.P5ParadiseRegained;

namespace AnoMech.Scenarios.Fru.P5Pandora;

// User-forced rolls for FruP5State, one per repeat of a mechanic; null leaves a field randomized.
public sealed class FruP5StateOverrides
{
    public IReadOnlyList<FruP5FulgentBladeStateOverrides> FulgentBlade { get; init; }
        = Enumerable.Range(0, FruP5State.FulgentBlades).Select(_ => new FruP5FulgentBladeStateOverrides()).ToList();
    public IReadOnlyList<FruP5ParadiseRegainedStateOverrides> ParadiseRegained { get; init; }
        = Enumerable.Range(0, FruP5State.ParadisesRegained).Select(_ => new FruP5ParadiseRegainedStateOverrides()).ToList();
}
