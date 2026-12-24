using AnoMech.Scenarios.Fru.P1Fatebreaker;
using AnoMech.Scenarios.Fru.P2Usurper;

namespace AnoMech.Scenarios.Fru;

public sealed class FruFullPullScenario() : ScenarioChain("Full pull", FruZone.FullPull,
    new ChainLeg("Phase 1", new FruP1FullScenario()),
    new ChainLeg("Phase 2", new FruP2FullScenario(), ArrivesAt: 157.44f, StartsAt: 162.74f));
