using AnoMech.Scenarios.Fru.P3Apocalypse;
using AnoMech.Scenarios.Fru.P3UltimateRelativity;

namespace AnoMech.Scenarios.Fru.P3Oracle;

// User-forced rolls for FruP3State; null leaves a field randomized.
public sealed class FruP3StateOverrides
{
    public FruP3UltimateRelativityStateOverrides UltimateRelativity { get; init; } = new();
    public FruP3ApocalypseStateOverrides Apocalypse { get; init; } = new();
}
