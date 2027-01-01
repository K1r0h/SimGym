using AnoMech.Core.EnemyActions;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Party;
using AnoMech.Scenarios.Fru;
using AnoMech.Scenarios.Fru.P4UsurperAndOracle;
using static AnoMech.Core.Game.Party.PartyRole;

namespace AnoMech.Tests;

// FRU P4 on real numbers: the plan from the mit sheet carries the party, and what each hit does.
public class FruP4HealthTests
{
    private static ScenarioRun Run(float until, Action<ScenarioProbe>? probe = null, int strat = 0, int seed = 8000)
        => ScenarioRun.Execute(typeof(FruP4FullScenario), strat, seed, new ScenarioRunOptions
        {
            PlayerRole = OffTank,
            WriteArtifactsOnFailure = false,
            StopAt = until,
            Configure = c => { c.RealHealth = true; c.BotRaises = true; },
            Probe = probe,
        });

    [Test]
    public void ThePlannedMitigationCarriesThePartyThroughThePhase([Range(0, 4)] int strat, [Range(8000, 8002)] int seed)
    {
        var run = Run(171f, strat: strat, seed: seed);
        Assert.That(run.Failure, Is.Null);
        Assert.That(run.Elapsed, Is.GreaterThanOrEqualTo(170f));
        Assert.That(run.Deaths, Is.Empty, run.ToString);
    }

    // Some take the water and then the darkness, out of the healers' reach.
    [Test]
    public void NobodyIsNearDeathInCrystallizeTimesStacks([Values(0, 2, 3)] int strat, [Values(8020, 8022)] int seed)
    {
        var lowest = 1f;
        Run(121f, p =>
        {
            if (p.Time < 112f) return;
            foreach (var role in Enum.GetValues<PartyRole>())
                if (p.Member(role)?.Health is { } health) lowest = MathF.Min(lowest, (float)health.Hp / health.MaxHp);
        }, strat, seed);
        Assert.That(lowest, Is.GreaterThan(0.15f));
    }

    // The tanks swap between the two wings: whoever had the first in front carries its vulnerability.
    [Test]
    public void TheSecondWingsFrontIsWorthFourOfThemToAVulnerableTank()
    {
        int vulnerable = 0, fresh = 0;
        Run(150f, p =>
        {
            if (!p.Crossed(147f)) return;
            foreach (var tank in new[] { p.Member(MainTank)!, p.Member(OffTank)! })
            {
                var amount = DamageModel.Unmitigated(FruActions.HallowedWingsKnockback, tank, 8, place: 0);
                if (tank.HasStatus(FruConstants.StatusId.MagicVulnerabilityUp)) vulnerable = amount;
                else fresh = amount;
            }
        }, strat: 2);
        Assert.That(fresh, Is.EqualTo(103_000));
        Assert.That(vulnerable, Is.EqualTo(448_000).Within(1_000));
    }

    [Test]
    public void AHitByPlaceGoesDownTowardTheBack()
    {
        var wings = FruP4Damage.Profile.Places[FruConstants.ActionId.HallowedWingsKnockback];
        foreach (var role in Enum.GetValues<PartyRoleKind>())
            Assert.That(Enumerable.Range(0, 8).Select(place => wings.At(place).For(role).Unmitigated), Is.Ordered.Descending);
    }
}
