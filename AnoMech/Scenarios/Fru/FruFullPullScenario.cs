using AnoMech.Scenarios.Fru.P1Fatebreaker;
using AnoMech.Scenarios.Fru.P2Usurper;
using AnoMech.Scenarios.Fru.P3Oracle;
using AnoMech.Scenarios.Fru.P4UsurperAndOracle;

namespace AnoMech.Scenarios.Fru;

public sealed class FruFullPullScenario() : ScenarioChain("Full pull", FruZone.FullPull,
    new ChainLeg("Phase 1", new FruP1FullScenario()),
    new ChainLeg("Phase 2", new FruP2FullScenario(), ArrivesAt: 157.44f, StartsAt: 162.74f),
    new ChainLeg("Phase 3", new FruP3FullScenario(), ArrivesAt: 276.44f, StartsAt: 271.57f),
    new ChainLeg("Phase 4", new FruP4FullScenario(), ArrivesAt: 175.21f, StartsAt: 166.86f));
