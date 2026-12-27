using AnoMech.Core.Game;
using AnoMech.Core.Game.Ai;
using AnoMech.Core.SimObjects;
using AnoMech.Scenarios;
using AnoMech.Scenarios.Fru;
using AnoMech.Scenarios.Fru.P2Usurper;
using AnoMech.Scenarios.Fru.P3Oracle;
using AnoMech.Scenarios.Fru.P4UsurperAndOracle;
using AnoMech.Scenarios.Tea;
using AnoMech.Scenarios.Tea.P2BjCc;

namespace AnoMech.Tests;

// A boss dies as its HP runs out, wherever in its phase that is, and the pull goes on from there.
public class BossDeathTests
{
    private const ushort Invincibility = 775;

    // Next: the boss whose coming says the next phase is on; the seconds it takes from the kill at most.
    private sealed record Kill(Type Pull, int Checkpoint, string Phase, uint[] Bosses, uint[] Next, float NextWithin, float From, float To);

    private static readonly Kill[] Kills =
    [
        new(typeof(TeaFullPullScenario), 0, "Phase 1", [TeaConstants.BNpcBaseId.LivingLiquid, TeaConstants.BNpcBaseId.LiquidHand], [TeaConstants.BNpcBaseId.CruiseChaser], 8f, 12f, 136f),
        new(typeof(TeaFullPullScenario), 2, "Phase 2", [TeaConstants.BNpcBaseId.BruteJustice, TeaConstants.BNpcBaseId.CruiseChaser], [TeaConstants.BNpcBaseId.AlexanderPrime], 25f, 8f, 195f),
        new(typeof(TeaFullPullScenario), 4, "Phase 3", [TeaConstants.BNpcBaseId.AlexanderPrime], [TeaConstants.BNpcBaseId.PerfectAlexander], 75f, 199f, 272f),
        new(typeof(FruFullPullScenario), 0, "Phase 1", [FruConstants.BNpcBaseId.Fatebreaker], [FruConstants.BNpcBaseId.UsurperP2], 6f, 8f, 157f),
        new(typeof(FruFullPullScenario), 3, "Phase 4", [FruConstants.BNpcBaseId.UsurperP4, FruConstants.BNpcBaseId.OracleP4], [FruConstants.BNpcBaseId.Pandora], 31f, 171f, 178f),
        new(typeof(FruFullPullScenario), 4, "Phase 5", [FruConstants.BNpcBaseId.Pandora], [], 0f, 12f, 270f),
    ];

    private static readonly float Step = float.Parse(TestContext.Parameters.Get("KillStep", "23"), System.Globalization.CultureInfo.InvariantCulture);
    private static readonly BotMovement Bots = Enum.Parse<BotMovement>(TestContext.Parameters.Get("KillBots", "Perfect"));

    private static IEnumerable<TestCaseData> Moments()
    {
        for (var k = 0; k < Kills.Length; k++)
        {
            var kill = Kills[k];
            var strats = ScenarioCatalog.Create().Scenarios.Single(s => s.GetType() == kill.Pull).AiStrats.Count;
            var n = 0;
            for (var at = kill.From; at <= kill.To; at += Step, n++)
                if (Step < 23f)
                    for (var strat = 0; strat < strats; strat++) yield return Case(k, strat, at);
                else yield return Case(k, n % strats, at);
        }

        static TestCaseData Case(int k, int strat, float at) => new TestCaseData(k, strat, at).SetArgDisplayNames($"{Kills[k].Pull.Name} {Kills[k].Phase} strat {strat} at {at:F0}");
    }

    private static List<SimEnemy> Up(ScenarioProbe p, uint[] ids)
        => p.World.Children.OfType<SimEnemy>().Where(e => ids.Contains(e.BNpcBaseId) && e is { IsActive: true, Dead: false, FadingOut: false }).ToList();

    [TestCaseSource(nameof(Moments))]
    public void TheyDieThenAndThereAndTheNextPhaseFollows(int which, int strat, float at)
    {
        var kill = Kills[which];
        float? beaten = null, next = null;
        string? cast = null;
        var standing = new Dictionary<SimEnemy, float>();
        var wrong = new HashSet<string>();
        IReadOnlyList<CheckResult> checks = [];
        var run = ScenarioRun.Execute(kill.Pull, strat, 100 + (int)at, new ScenarioRunOptions
        {
            StopAt = at + 65f + kill.NextWithin + 30f,
            WriteArtifactsOnFailure = false,
            Configure = c => c.BotMovement = Bots,
            Overrides = o => ((ScenarioChainSettings)o).Checkpoint = kill.Checkpoint,
            Probe = p =>
            {
                checks = p.Game.LastRun!.Checks.ToList();
                if (beaten is null && checks.Count == 0 && p.Time >= at) PartyDamage.AllButDone(p.World);
                else if (p.Time < at) PartyDamage.KeepUp(p.World, Up(p, kill.Bosses), 0.03f);
                if (checks.Count > 0) beaten ??= p.Time;
                if (beaten is not null && Up(p, kill.Next).Count > 0) next ??= p.Time;
                if (next is not null && cast is null && Up(p, kill.Next).FirstOrDefault(e => e.IsCasting) is { } busy) cast = $"{busy.CastActionId} {p.Time - beaten:F2} after the kill";
                foreach (var enemy in p.World.Children.OfType<SimEnemy>().Where(e => e is { IsActive: true, Dead: false, Targetable: true, Proxy.Exists: true } && !e.HasStatus(Invincibility)))
                {
                    if (enemy.Proxy!.Health > 1)
                    {
                        standing.Remove(enemy);
                        continue;
                    }
                    if (enemy.Proxy.Health == 1 && !standing.ContainsKey(enemy)) standing[enemy] = p.Time;
                    if (p.Time - standing.GetValueOrDefault(enemy, p.Time) > 0.1f && enemy.Proxy.Health == 1) wrong.Add($"{enemy.DisplayName} stands at 1 HP");
                    standing.TryAdd(enemy, p.Time);
                    if (p.Time - standing[enemy] > 2.2f) wrong.Add($"{enemy.DisplayName} still stands {p.Time - standing[enemy]:F0}s after its HP ran out");
                }
            },
        });
        TestContext.Out.WriteLine($"beaten {beaten:F2}, next {next:F2} ({next - beaten:F2} later), first cast {cast}");
        Assert.Multiple(() =>
        {
            Assert.That(run.Passed, run.ToString);
            Assert.That(run.Warnings.Where(w => w.Contains("threw")), Is.Empty);
            Assert.That(wrong, Is.Empty);
            Assert.That(checks, Is.Not.Empty.And.All.Property(nameof(CheckResult.Met)).True);
            Assert.That(checks[0].Phase, Is.EqualTo(kill.Phase));
            // Away or shielded, they can't be hit until they are back.
            Assert.That(beaten, Is.InRange(at, at + 65f));
            if (kill.Next.Length > 0) Assert.That(next - beaten, Is.LessThan(kill.NextWithin));
        });
    }

    // From the last boss going down to the next phase's first cast, as retail has it but for Limit Cut, which there
    // comes 1.1s sooner.
    [TestCase(0, TeaConstants.ActionId.HawkBlaster, 6.27f)]
    [TestCase(1, TeaConstants.ActionId.TemporalStasis, 7.49f)]
    [TestCase(3, FruConstants.ActionId.QuadrupleSlapFirst, 10.47f)]
    public void TheNextPhaseStartsThisLongAfterTheKill(int which, uint first, float after)
    {
        float? beaten = null;
        var shown = ShownRun.Execute(Kills[which].Pull, 0, 3, new ScenarioRunOptions
        {
            StopAt = 115f,
            Overrides = o => ((ScenarioChainSettings)o).Checkpoint = Kills[which].Checkpoint,
            Probe = p =>
            {
                if (p.Time >= 100f && beaten is null) PartyDamage.AllButDone(p.World);
                if (p.Game.LastRun!.Checks.Count > 0) beaten ??= p.Time;
            },
        });
        var casts = shown.Rows.Where(r => r["kind"] is "cast" or "ability" && r["id"] == $"{first}").Select(ShownRun.Time).Where(t => t > beaten).ToList();
        Assert.That(casts, Is.Not.Empty);
        Assert.That(casts[0] - beaten, Is.EqualTo(after).Within(0.25f));
    }

    private static (IReadOnlyList<CheckResult> Checks, ScenarioRun Run, List<uint> Casts) OneRobotFirst(bool justice, double otherHas)
    {
        IReadOnlyList<CheckResult> checks = [];
        var casts = new List<uint>();
        var run = ScenarioRun.Execute(typeof(TeaP2BjCcScenario), 0, 5, new ScenarioRunOptions
        {
            WriteArtifactsOnFailure = false,
            Probe = p =>
            {
                checks = p.Game.LastRun!.Checks.ToList();
                SimEnemy Robot(uint id) => p.World.Children.OfType<SimEnemy>().First(e => e.BNpcBaseId == id);
                var (first, other) = justice ? (TeaConstants.BNpcBaseId.BruteJustice, TeaConstants.BNpcBaseId.CruiseChaser) : (TeaConstants.BNpcBaseId.CruiseChaser, TeaConstants.BNpcBaseId.BruteJustice);
                if (p.Crossed(110f))
                {
                    PartyDamage.Leave(p.World, Robot(first), 1);
                    PartyDamage.Leave(p.World, Robot(other), otherHas);
                }
                if (p.Crossed(110.5f)) PartyDamage.Leave(p.World, Robot(first), 0);
                if (p.Time is > 110.6f and < 119f) casts.AddRange(p.World.Children.OfType<SimEnemy>().Where(e => e.IsCasting).Select(e => e.CastActionId));
            },
        });
        return (checks, run, casts.Distinct().ToList());
    }

    [TestCase(true, TeaConstants.ActionId.EternalDarknessP2)]
    [TestCase(false, TeaConstants.ActionId.FinalSentenceEnrage)]
    public void ARobotLeftAloneEnrages(bool justice, uint enrage)
    {
        var slow = OneRobotFirst(justice, 1_000_000);
        var quick = OneRobotFirst(justice, 100_000);
        Assert.Multiple(() =>
        {
            Assert.That(slow.Casts, Is.EqualTo(new[] { enrage }));
            Assert.That(slow.Checks.Single().Met, Is.False);
            Assert.That(slow.Run.Deaths, Has.Count.EqualTo(8).And.All.Matches<Death>(d => d.ActionId == enrage && d.Time is > 118f and < 121f));
            Assert.That(quick.Run.Passed, quick.Run.ToString);
            Assert.That(quick.Checks.Single().Met, Is.True);
        });
    }

    // Retail's Phase 4 bosses are out of HP long before they go: the second Morn Afah comes all the same.
    [Test]
    public void Phase4sBossesPlayOnThroughTheSecondMornAfah([Values(60f, 120f, 150f)] float at)
    {
        float? gone = null;
        var casts = new List<uint>();
        IReadOnlyList<CheckResult> checks = [];
        uint[] bosses = [FruConstants.BNpcBaseId.UsurperP4, FruConstants.BNpcBaseId.OracleP4];
        var run = ScenarioRun.Execute(typeof(FruP4FullScenario), 0, 6, new ScenarioRunOptions
        {
            WriteArtifactsOnFailure = false,
            Probe = p =>
            {
                checks = p.Game.LastRun!.Checks.ToList();
                if (p.Crossed(at)) PartyDamage.AllButDone(p.World);
                if (p.Time > at + 5f) casts.AddRange(Up(p, bosses).Where(e => e.IsCasting).Select(e => e.CastActionId));
                if (checks.Count > 0) gone ??= p.Time;
            },
        });
        Assert.Multiple(() =>
        {
            Assert.That(run.Passed, run.ToString);
            Assert.That(casts, Does.Contain((uint)FruConstants.ActionId.MornAfahUsurper));
            Assert.That(gone, Is.EqualTo(FruP4Interludes.EnrageAt).Within(0.2f));
            Assert.That(checks.Single().Met, Is.True);
        });
    }

    // Right before, on, and right after the frame it dies.
    [Test]
    public void APauseAroundTheKillChangesNothing([Values(59.9f, 60.02f, 60.2f, 62f)] float pausedAt)
    {
        (List<float> Seen, bool Passed) Play(float? pause)
        {
            var seen = new List<float>();
            var held = 0;
            var run = ScenarioRun.Execute(typeof(FruFullPullScenario), 0, 9, new ScenarioRunOptions
            {
                StopAt = 90f,
                Probe = p =>
                {
                    if (p.Crossed(60f)) PartyDamage.AllButDone(p.World);
                    if (pause is { } at && p.Crossed(at) || p.Game.Held && ++held == 120) p.Game.TogglePause();
                    if (seen.Count == 0 && p.Game.LastRun!.Checks.Count > 0) seen.Add(p.Time);
                    if (seen.Count == 1 && Up(p, [FruConstants.BNpcBaseId.UsurperP2]).Any(e => e.IsCasting)) seen.Add(p.Time);
                },
            });
            if (pause is not null) Assert.That(held, Is.GreaterThan(120));
            return (seen, run.Passed);
        }
        var plain = Play(null);
        var paused = Play(pausedAt);
        Assert.Multiple(() =>
        {
            Assert.That(plain.Seen, Has.Count.EqualTo(2));
            Assert.That(paused.Seen, Is.EqualTo(plain.Seen).Within(0.05f));
            Assert.That(plain.Passed && paused.Passed);
        });
    }

    [TestCase(typeof(FruP2FullScenario), FruConstants.BNpcBaseId.UsurperP2, 100f)]
    [TestCase(typeof(FruP3FullScenario), FruConstants.BNpcBaseId.OracleP3, 85f)]
    public void ABossTheScriptTakesAwayKeepsLosingHealthPastTheShareItLeavesAt(Type scenario, uint boss, float at)
    {
        double? later = null;
        var run = ScenarioRun.Execute(scenario, 0, 4, new ScenarioRunOptions
        {
            Probe = p =>
            {
                if (p.Crossed(at)) PartyDamage.AllButDone(p.World);
                if (p.Crossed(at + 12f)) later = Up(p, [boss]).Single().HpFraction;
            },
        });
        Assert.Multiple(() =>
        {
            Assert.That(run.Passed, run.ToString);
            Assert.That(later, Is.InRange(0.05, 0.18));
        });
    }
}
