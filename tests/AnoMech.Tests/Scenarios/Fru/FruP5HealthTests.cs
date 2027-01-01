using AnoMech.Core.SimObjects;
using AnoMech.Core.Game.Party;
using AnoMech.Scenarios.Fru.P5Pandora;
using static AnoMech.Core.Game.Party.PartyRole;

namespace AnoMech.Tests;

// FRU P5 on real numbers: the plan from the mit sheet carries the party, and what each hit does.
public class FruP5HealthTests
{
    private static ScenarioRun Run(float until, Action<ScenarioProbe>? probe = null, int strat = 0, int seed = 8000)
        => ScenarioRun.Execute(typeof(FruP5FullScenario), strat, seed, new ScenarioRunOptions
        {
            PlayerRole = OffTank,
            WriteArtifactsOnFailure = false,
            StopAt = until,
            Configure = c => { c.RealHealth = true; c.BotRaises = true; },
            Probe = probe,
        });

    [Test]
    public void ThePlannedMitigationCarriesThePartyThroughThePhase([Values(0, 1, 2)] int strat, [Range(8000, 8003)] int seed)
    {
        var run = Run(252f, strat: strat, seed: seed);
        Assert.That(run.Failure, Is.Null);
        Assert.That(run.Elapsed, Is.GreaterThanOrEqualTo(251f));
        Assert.That(run.Deaths, Is.Empty, run.ToString);
    }

    // About 780k: no mitigation but a tank's limit break lets anyone live.
    [Test]
    public void PandorasBoxKillsEveryoneWithoutTheLimitBreak()
    {
        var run = Run(121f, p => { if (p.Time > 100f) p.World.Party.LimitBreak.Set(0f); });
        Assert.That(run.Deaths.Where(d => d.Cause.Contains("HP ran out")).Select(d => d.Role).Distinct(), Is.EquivalentTo(Enum.GetValues<PartyRole>()));
    }

    // A wing and a buster, 460k each.
    [Test]
    public void WithoutTheirCooldownsTheWingsKillBothTanks()
    {
        var run = Run(68f, p => { if (p.Time > 57f) p.World.HealerBot.Mitigates = false; });
        Assert.That(run.Deaths.Select(d => d.Role), Is.SupersetOf(new[] { MainTank, OffTank }));
    }

    // Raised just before the second Wings, with their last Provoke a moment ago: they need the boss back for the first wing.
    [Test]
    public void TheMainTankRaisedBeforeTheWingsHasTheBossAgain()
    {
        var run = Run(252f, p => { if (p.Crossed(140f)) p.Member(MainTank)!.Die(40144u, "test"); });
        Assert.That(run.Failure, Is.Null);
        Assert.That(run.Elapsed, Is.GreaterThanOrEqualTo(251f), run.ToString);
    }
}
