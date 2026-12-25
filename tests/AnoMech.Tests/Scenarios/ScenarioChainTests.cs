using AnoMech.Core.SimObjects;
using AnoMech.Scenarios;
using AnoMech.Scenarios.Fru;
using static AnoMech.Scenarios.Fru.FruConstants;

namespace AnoMech.Tests;

public class ScenarioChainTests
{
    private const float PhaseTwoZero = 162.74f;
    private const float FirstSlapInPhaseTwo = 5f;

    private static (ScenarioRun Run, List<(uint Boss, float At)> FirstSeen, float? FirstSlap) Play(int checkpoint, float stopAt)
    {
        var seen = new List<(uint, float)>();
        float? slap = null;
        var run = ScenarioRun.Execute(typeof(FruFullPullScenario), 0, 1, new ScenarioRunOptions
        {
            StopAt = stopAt,
            Overrides = o => ((ScenarioChainSettings)o).Checkpoint = checkpoint,
            Probe = p =>
            {
                foreach (var enemy in p.World.Children.OfType<SimEnemy>())
                {
                    if (enemy.BNpcBaseId is not (BNpcBaseId.Fatebreaker or BNpcBaseId.UsurperP2)) continue;
                    if (seen.All(s => s.Item1 != enemy.BNpcBaseId)) seen.Add((enemy.BNpcBaseId, p.Time));
                    if (enemy.BNpcBaseId == BNpcBaseId.UsurperP2 && enemy.Casting.IsCasting) slap ??= p.Time;
                }
            },
        });
        return (run, seen, slap);
    }

    [Test]
    public void AFullPullGoesOnFromPhaseOneToPhaseTwo()
    {
        var (run, seen, slap) = Play(checkpoint: 0, stopAt: 175f);
        Assert.Multiple(() =>
        {
            Assert.That(run.Passed, Is.True, run.ToString);
            Assert.That(seen.Select(s => s.Boss), Is.EqualTo(new[] { BNpcBaseId.Fatebreaker, BNpcBaseId.UsurperP2 }));
            Assert.That(slap, Is.EqualTo(PhaseTwoZero + FirstSlapInPhaseTwo).Within(0.1f));
        });
    }

    [Test]
    public void TheFatebreakerIsGoneWhenPhaseTwoBegins()
    {
        float? lastSeen = null;
        ScenarioRun.Execute(typeof(FruFullPullScenario), 0, 1, new ScenarioRunOptions
        {
            StopAt = 175f,
            Probe = p =>
            {
                if (p.World.Children.OfType<SimEnemy>().Any(e => e.BNpcBaseId == BNpcBaseId.Fatebreaker && e.IsActive)) lastSeen = p.Time;
            },
        });
        Assert.That(lastSeen, Is.InRange(159f, PhaseTwoZero));
    }

    [Test]
    public void StartingAtACheckpointSkipsTheLegsBefore()
    {
        var (run, seen, slap) = Play(checkpoint: 1, stopAt: 12f);
        Assert.Multiple(() =>
        {
            Assert.That(run.Passed, Is.True, run.ToString);
            Assert.That(seen.Select(s => s.Boss), Is.EqualTo(new[] { BNpcBaseId.UsurperP2 }));
            Assert.That(slap, Is.EqualTo(FirstSlapInPhaseTwo).Within(0.1f));
        });
    }

    [Test]
    public void ACheckpointOpensInItsOwnPhase()
    {
        var chain = new FruFullPullScenario { Checkpoint = 1 };
        Assert.Multiple(() =>
        {
            Assert.That(chain.StartPhase, Is.SameAs(FruZone.P2));
            Assert.That(chain.Phase, Is.SameAs(FruZone.FullPull));
            Assert.That(chain.FullName(), Is.EqualTo("Futures Rewritten — Full pull"));
        });
    }
}
