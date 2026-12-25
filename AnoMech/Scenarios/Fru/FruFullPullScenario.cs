using AnoMech.Scenarios.Fru.P1Fatebreaker;
using AnoMech.Scenarios.Fru.P2Usurper;
using AnoMech.Scenarios.Fru.P3Oracle;
using AnoMech.Scenarios.Fru.P4UsurperAndOracle;
using AnoMech.Scenarios.Fru.P5Pandora;

namespace AnoMech.Scenarios.Fru;

public sealed class FruFullPullScenario() : ScenarioChain("Full pull", FruZone.FullPull,
    new ChainLeg("Phase 1", new FruP1FullScenario()),
    new ChainLeg("Phase 2", new FruP2FullScenario(), ArrivesAt: 157.44f, StartsAt: 162.74f),
    new ChainLeg("Phase 3", new FruP3FullScenario(), ArrivesAt: 276.44f, StartsAt: 271.57f),
    new ChainLeg("Phase 4", new FruP4FullScenario(), ArrivesAt: 175.21f, StartsAt: 166.86f),
    // Retail plays a cutscene from the bosses leaving on and gets here 47.2s later; the sim has nothing to show in that time.
    new ChainLeg("Phase 5", new FruP5FullScenario(), ArrivesAt: 192f, StartsAt: 199f));
