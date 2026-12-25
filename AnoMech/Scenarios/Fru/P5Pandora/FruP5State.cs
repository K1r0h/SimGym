using System;
using System.Linq;
using AnoMech.Core.Game;
using AnoMech.Scenarios.Fru.P5FulgentBlade;
using AnoMech.Scenarios.Fru.P5ParadiseRegained;

namespace AnoMech.Scenarios.Fru.P5Pandora;

// Every roll of a full P5: each of its mechanics rolls anew every time she repeats it.
public sealed class FruP5State(Rng rng, FruP5StateOverrides overrides)
{
    public const int FulgentBlades = 3;
    public const int ParadisesRegained = 2;

    public FruP5FulgentBladeState[] FulgentBlade { get; } = overrides.FulgentBlade.Select(o => new FruP5FulgentBladeState(rng, o)).ToArray();
    public FruP5ParadiseRegainedState[] ParadiseRegained { get; } = overrides.ParadiseRegained.Select(o => new FruP5ParadiseRegainedState(rng, o)).ToArray();
}
