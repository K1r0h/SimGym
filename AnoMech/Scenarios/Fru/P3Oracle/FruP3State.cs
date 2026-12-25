using AnoMech.Core.Game;
using AnoMech.Scenarios.Fru.P3Apocalypse;
using AnoMech.Scenarios.Fru.P3UltimateRelativity;

namespace AnoMech.Scenarios.Fru.P3Oracle;

// Every roll of a full P3: those of its two mechanics.
public sealed class FruP3State(Rng rng, FruP3StateOverrides overrides)
{
    public FruP3UltimateRelativityState UltimateRelativity { get; } = new(rng, overrides.UltimateRelativity);
    public FruP3ApocalypseState Apocalypse { get; } = new(rng, overrides.Apocalypse);
}
