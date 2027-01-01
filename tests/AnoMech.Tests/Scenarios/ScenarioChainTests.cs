using System.Numerics;
using AnoMech.Core.Game;
using AnoMech.Core.SimObjects;
using AnoMech.Scenarios;
using AnoMech.Scenarios.Fru;
using static AnoMech.Scenarios.Fru.FruConstants;

namespace AnoMech.Tests;

public class ScenarioChainTests
{
    private const float PhaseTwoZero = 162.74f;
    private const float FirstSlapInPhaseTwo = 5f;

    // The phases last as long as they can; BossDeathTests has them cut short.
    private static readonly Action<Configuration> WholeTimelines = c => c.DamageChecks = false;

    private static (ScenarioRun Run, List<(uint Boss, float At)> FirstSeen, float? FirstSlap) Play(int checkpoint, float stopAt)
    {
        var seen = new List<(uint, float)>();
        float? slap = null;
        var run = ScenarioRun.Execute(typeof(FruFullPullScenario), 0, 1, new ScenarioRunOptions
        {
            Configure = WholeTimelines,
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
            Configure = WholeTimelines,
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
            Configure = WholeTimelines,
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
            Configure = WholeTimelines,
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
            Configure = WholeTimelines,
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
            Configure = WholeTimelines,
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

    // Phase 4's own clock, on which Phase 5's begins at 199: its bosses are gone at 187.03.
    private const float PhaseFiveZero = 199f;

    [TestCase(0)]
    [TestCase(1)]
    public void PandoraComesToAnEmptyArenaAndThePullEndsWithHerEnrage(int strat)
    {
        float? appears = null, fulgentBlade = null;
        var before = new List<uint>();
        var knockedDown = new List<bool>();
        var gathered = new List<float>();
        SessionStatus status = default;
        var run = ScenarioRun.Execute(typeof(FruFullPullScenario), strat, 1, new ScenarioRunOptions
        {
            Configure = WholeTimelines,
            Overrides = o => ((ScenarioChainSettings)o).Checkpoint = 3,
            Probe = p =>
            {
                status = p.Game.Status;
                var active = p.World.Children.OfType<SimEnemy>().Where(e => e.IsActive && e.SpawnConfig.Visibility != SpawnVisibility.InvisibleHelper).ToList();
                if (p.Crossed(PhaseFiveZero - 7.2f) || p.Crossed(PhaseFiveZero - 6.8f)) knockedDown.Add(p.World.Party.Player!.HasStatus(StatusId.DownForTheCount));
                if (p.Crossed(PhaseFiveZero - 7.2f)) gathered.AddRange(PerRole.All.Select(role => Vector3.Distance(p.World.Party.Get(role)!.Position, new Vector3(0, 0, 14f))));
                if (p.Crossed(PhaseFiveZero - 7f) || p.Crossed(PhaseFiveZero)) before.AddRange(active.Select(e => e.BNpcBaseId));
                if (active.FirstOrDefault(e => e.BNpcBaseId == BNpcBaseId.Pandora) is not { } pandora) return;
                appears ??= p.Time;
                Assert.That(active, Has.Count.EqualTo(1), $"at {p.Time:F1}");
                if (pandora.IsCasting && pandora.CastActionId == ActionId.FulgentBlade) fulgentBlade ??= p.Time;
            },
        });
        Assert.Multiple(() =>
        {
            Assert.That(run.Passed, Is.True, run.ToString);
            Assert.That(before, Is.Empty);
            Assert.That(knockedDown, Is.EqualTo(new[] { true, false }), "from the Usurper's last blow until the arena comes in");
            Assert.That(gathered, Has.Count.EqualTo(8).And.All.LessThan(0.3f), "dragged to one spot by the knockdown");
            Assert.That(appears, Is.EqualTo(PhaseFiveZero + 4.6f).Within(0.2f));
            // Retail's cutscene has her cast it at 256.2.
            Assert.That(fulgentBlade, Is.EqualTo(PhaseFiveZero + 10f).Within(0.1f));
            Assert.That(run.Elapsed, Is.InRange(PhaseFiveZero + 285f, PhaseFiveZero + 288f), "her corpse is gone");
            Assert.That(status, Is.EqualTo(SessionStatus.Succeeded));
        });
    }

    [Test]
    public void ThePhaseFiveCheckpointOpensWithPandora()
    {
        float? fulgentBlade = null;
        var run = ScenarioRun.Execute(typeof(FruFullPullScenario), 1, 1, new ScenarioRunOptions
        {
            Configure = WholeTimelines,
            StopAt = 14f,
            Overrides = o => ((ScenarioChainSettings)o).Checkpoint = 4,
            Probe = p =>
            {
                if (p.World.Children.OfType<SimEnemy>().Any(e => e.IsCasting && e.CastActionId == ActionId.FulgentBlade)) fulgentBlade ??= p.Time;
            },
        });
        var chain = new FruFullPullScenario { Checkpoint = 4 };
        Assert.Multiple(() =>
        {
            Assert.That(run.Passed, Is.True, run.ToString);
            Assert.That(fulgentBlade, Is.EqualTo(10f).Within(0.1f));
            Assert.That(chain.StartPhase, Is.SameAs(FruZone.P5));
            Assert.That(chain.BgmSecondsAtStart, Is.EqualTo(7f));
            Assert.That(chain.Covers, Is.EqualTo("P1 to P5"));
        });
    }

    // Phase 4's floor goes as Pandora's comes in, with her weather and music.
    [Test]
    public void PhaseFiveBringsItsOwnArena()
    {
        var path = Path.Combine(TestContext.CurrentContext.WorkDirectory, "p5-arrival.csv");
        ScenarioRun.Execute(typeof(FruFullPullScenario), 0, 1, new ScenarioRunOptions
        {
            Configure = WholeTimelines,
            StopAt = 196f,
            TimelinePath = path,
            Overrides = o => ((ScenarioChainSettings)o).Checkpoint = 3,
        });
        var arrival = File.ReadLines(path).Skip(1).Where(line => float.Parse(line.Split(',')[0], System.Globalization.CultureInfo.InvariantCulture) is > 191.9f and < 192.1f).ToList();
        File.Delete(path);
        TestContext.Out.WriteLine(string.Join(Environment.NewLine, arrival));
        Assert.Multiple(() =>
        {
            foreach (var kind in new[] { "weather", "map_effect" }) Assert.That(arrival.Any(line => line.Contains(kind)), kind);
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
            Assert.That(chain.FullName(), Is.EqualTo("Futures Rewritten — Duty Completion"));
        });
    }
}
