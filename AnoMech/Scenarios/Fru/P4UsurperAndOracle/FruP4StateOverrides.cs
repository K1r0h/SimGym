using AnoMech.Scenarios.Fru.P4CrystallizeTime;
using AnoMech.Scenarios.Fru.P4DarklitDragonsong;

namespace AnoMech.Scenarios.Fru.P4UsurperAndOracle;

// User-forced rolls for FruP4State; null leaves a field randomized.
public sealed class FruP4StateOverrides
{
    // For both Akh Morns, over what the mechanics' own overrides say. null: as the strat does; false: 7-1.
    public bool? SixTwoAkhMorn { get; set; }
    public bool? UsurperArrivesNorth { get; set; }
    public FruP4DarklitDragonsongStateOverrides Darklit { get; init; } = new();
    public FruP4CrystallizeTimeStateOverrides Crystallize { get; init; } = new();
}
