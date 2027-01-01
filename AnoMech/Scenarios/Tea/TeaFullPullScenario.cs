using AnoMech.Scenarios.Tea.I1LimitCut;
using AnoMech.Scenarios.Tea.I2TemporalStasis;
using AnoMech.Scenarios.Tea.P1LivingLiquid;
using AnoMech.Scenarios.Tea.P2BjCc;
using AnoMech.Scenarios.Tea.P3AlexanderPrime;
using AnoMech.Scenarios.Tea.P4PerfectAlexander;

namespace AnoMech.Scenarios.Tea;

// Each leg follows on what it shares with the one before: Living Liquid's death, J Kick, the robots leaving, Alexander Prime's return.
public sealed class TeaFullPullScenario() : ScenarioChain("Duty Completion", TeaZone.FullPull,
    new ChainLeg("Phase 1", new TeaP1LivingLiquidScenario()),
    new ChainLeg("Limit Cut", new TeaI1LimitCutScenario { HandsOver = true }, ArrivesAt: 136.35f, StartsAt: 136.35f, MusicPlaysOn: true),
    new ChainLeg("Phase 2", new TeaP2BjCcScenario(), ArrivesAt: 30.26f, StartsAt: 30.26f, MusicPlaysOn: true),
    new ChainLeg("Stasis", new TeaI2TemporalStasisScenario { HandsOver = true }, ArrivesAt: 195.98f, StartsAt: 195.98f, MusicPlaysOn: true),
    new ChainLeg("Phase 3", new TeaP3AlexanderPrimeScenario { InFullPull = true }, ArrivesAt: 25.7f, StartsAt: 24.8f, MusicPlaysOn: true),
    // Retail plays Perfect Alexander's arrival and gets here 56s after Divine Judgment, at 287.73; the sim has nothing to show in that time.
    new ChainLeg("Phase 4", new TeaP4PerfectAlexanderScenario { InFullPull = true }, ArrivesAt: 293f, StartsAt: 295f))
{
    protected override PullFormation FirstLegFormation(string? region) => TeaP1LivingLiquidAi.PullFormation;
}
