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

    private static List<(float Time, HashSet<uint> Bosses)> BossesFromPhaseTwoOn(float stopAt)
    {
        var seen = new List<(float, HashSet<uint>)>();
        var run = ScenarioRun.Execute(typeof(FruFullPullScenario), 0, 1, new ScenarioRunOptions
        {
            StopAt = stopAt,
            Overrides = o => ((ScenarioChainSettings)o).Checkpoint = 1,
            Probe = p => seen.Add((p.Time, p.World.Children.OfType<SimEnemy>()
                .Where(e => e.IsActive && !(e.BNpcBaseId == BNpcBaseId.OracleP3 && !e.Targetable)).Select(e => e.BNpcBaseId).ToHashSet())),
        });
        Assert.That(run.Passed, Is.True, run.ToString);
        return seen;
    }

    private static float LastSeen(List<(float Time, HashSet<uint> Bosses)> seen, uint boss) => seen.Last(s => s.Bosses.Contains(boss)).Time;

    // Phase 2's own clock, on which Phase 3's begins at 271.57; she can be targeted 4.91s later.
    private const float OracleAppears = 276.48f;

    [Test]
    public void PhaseTwosEnemiesAreGoneWhenTheOracleAppears()
    {
        var seen = BossesFromPhaseTwoOn(stopAt: 285f);
        var appears = seen.First(s => s.Bosses.Contains(BNpcBaseId.OracleP3)).Time;
        Assert.Multiple(() =>
        {
            Assert.That(appears, Is.EqualTo(OracleAppears).Within(0.1f));
            Assert.That(LastSeen(seen, BNpcBaseId.CrystalOfLight), Is.LessThan(250f));
            Assert.That(LastSeen(seen, BNpcBaseId.CrystalOfDarkness), Is.EqualTo(250.21f).Within(0.2f));
            Assert.That(LastSeen(seen, BNpcBaseId.IceVeil), Is.EqualTo(258.71f).Within(0.2f));
            Assert.That(LastSeen(seen, BNpcBaseId.UsurperP2), Is.EqualTo(OracleAppears).Within(0.2f));
        });
    }

    [Test]
    public void NoBossIsLeftWhenPhaseThreeIsOver()
    {
        var seen = BossesFromPhaseTwoOn(stopAt: 455f);
        Assert.That(seen.Last().Time, Is.GreaterThan(451f));
        Assert.That(seen.Last().Bosses.Intersect([BNpcBaseId.UsurperP2, BNpcBaseId.IceVeil, BNpcBaseId.CrystalOfLight, BNpcBaseId.CrystalOfDarkness,
            BNpcBaseId.OracleP3, BNpcBaseId.SorrowsHourglassP3]), Is.Empty);
    }

    [Test]
    public void ThePhaseThreeCheckpointOpensWithTheOracle()
    {
        float? judgment = null;
        var run = ScenarioRun.Execute(typeof(FruFullPullScenario), 1, 1, new ScenarioRunOptions
        {
            StopAt = 12f,
            Overrides = o => ((ScenarioChainSettings)o).Checkpoint = 2,
            Probe = p =>
            {
                if (p.World.Children.OfType<SimEnemy>().Any(e => e.CastActionId == ActionId.HellsJudgment && e.IsCasting)) judgment ??= p.Time;
            },
        });
        Assert.Multiple(() =>
        {
            Assert.That(run.Passed, Is.True, run.ToString);
            Assert.That(judgment, Is.EqualTo(5f).Within(0.1f));
            Assert.That(new FruFullPullScenario { Checkpoint = 2 }.StartPhase, Is.SameAs(FruZone.P3));
        });
    }

    // Phase 3's own clock, on which Phase 4's begins at 166.86.
    private const float PhaseFourZero = 166.86f;

    [TestCase(0)]
    [TestCase(1)]
    public void PhaseFourOverlapsWithTheOracleLeavingAndClearsTheArena(int strat)
    {
        float? materialization = null, oracleGone = null;
        var active = new HashSet<uint>();
        var run = ScenarioRun.Execute(typeof(FruFullPullScenario), strat, 1, new ScenarioRunOptions
        {
            Overrides = o => ((ScenarioChainSettings)o).Checkpoint = 2,
            Probe = p =>
            {
                active = p.World.Children.OfType<SimEnemy>().Where(e => e.IsActive).Select(e => e.BNpcBaseId).ToHashSet();
                if (active.Contains(BNpcBaseId.OracleP3)) oracleGone = p.Time;
                if (p.World.Children.OfType<SimEnemy>().Any(e => e.IsCasting && e.CastActionId == ActionId.Materialization)) materialization ??= p.Time;
            },
        });
        Assert.Multiple(() =>
        {
            Assert.That(run.Passed, Is.True, run.ToString);
            Assert.That(materialization, Is.EqualTo(PhaseFourZero + 10f).Within(0.1f));
            Assert.That(oracleGone, Is.EqualTo(178.82f).Within(0.1f));
            Assert.That(active.Intersect([BNpcBaseId.OracleP3, BNpcBaseId.UsurperP4, BNpcBaseId.OracleP4, BNpcBaseId.GreatWyrm, BNpcBaseId.FragmentOfFate,
                BNpcBaseId.VisionOfGaia, BNpcBaseId.VisionOfRyne, BNpcBaseId.SorrowsHourglassP4, BNpcBaseId.DrachenWanderer]), Is.Empty);
        });
    }

    [Test]
    public void ThePhaseFourCheckpointOpensWithTheUsurper()
    {
        float? materialization = null;
        var run = ScenarioRun.Execute(typeof(FruFullPullScenario), 1, 1, new ScenarioRunOptions
        {
            StopAt = 14f,
            Overrides = o => ((ScenarioChainSettings)o).Checkpoint = 3,
            Probe = p =>
            {
                if (p.World.Children.OfType<SimEnemy>().Any(e => e.IsCasting && e.CastActionId == ActionId.Materialization)) materialization ??= p.Time;
            },
        });
        Assert.Multiple(() =>
        {
            Assert.That(run.Passed, Is.True, run.ToString);
            Assert.That(materialization, Is.EqualTo(10f).Within(0.1f));
            Assert.That(new FruFullPullScenario { Checkpoint = 3 }.StartPhase, Is.SameAs(FruZone.P4));
        });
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
