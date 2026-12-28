using System.Globalization;
using System.Numerics;
using AnoMech.Core.Game.Ai;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.SimObjects;
using AnoMech.Scenarios;
using AnoMech.Scenarios.Fru;
using AnoMech.Scenarios.Tea;

namespace AnoMech.Tests;

public class PullCountdownLengthTests
{
    private sealed record Seen(ScenarioRun Run, float Begins, float? CountsFrom, float? FirstCast, List<float> Music, List<Vector2> Early, List<Vector2> Late, List<Vector2> InPlace);

    // pull: when it comes on the run's own clock.
    private static Seen Play(Type fight, int seconds, float pull, float inPlaceAt, BotMovement level = BotMovement.Perfect)
    {
        float? begins = null, cast = null, countsFrom = null;
        List<Vector2> early = [], late = [], inPlace = [];
        List<float> music = [];
        var run = ScenarioRun.Execute(fight, 0, 1, new ScenarioRunOptions
        {
            StopAt = 40f,
            Configure = c =>
            {
                c.PullCountdown = true;
                c.CountdownLength = seconds;
                c.BotMovement = level;
                c.SuppressBgm = false;
            },
            Probe = p =>
            {
                List<Vector2> Now() => PerRole.All.Select(role => p.World.Party.Get(role)!.Position).Select(at => new Vector2(at.X, at.Z)).ToList();
                begins ??= p.Time;
                countsFrom ??= ((FakeCountdown)Natives.Countdown).Running;
                if (early.Count == 0) early = Now();
                if (p.Crossed(pull - 0.1f)) late = Now();
                if (p.Crossed(inPlaceAt)) inPlace = Now();
                if (p.World.Children.OfType<SimEnemy>().Any(enemy => enemy.Casting.IsCasting)) cast ??= p.Time;
            },
            Finished = fake => music.AddRange(fake.Timeline.Rows.Where(row => row["kind"] == "bgm").Select(row => float.Parse(row["t"], CultureInfo.InvariantCulture))),
        });
        return new(run, begins!.Value, countsFrom, cast, music, early, late, inPlace);
    }

    [Test]
    public void EveryLengthLeadsIntoTheSamePull([Values(typeof(FruFullPullScenario), typeof(TeaFullPullScenario))] Type fight,
        [Range(Configuration.MinCountdown, Configuration.MaxCountdown)] int seconds)
    {
        var fru = fight == typeof(FruFullPullScenario);
        var pull = fru ? -2f : 0f;
        var formation = fru ? AnoMech.Scenarios.Fru.P1Fatebreaker.FruP1FatebreakerAi.PullFormation : AnoMech.Scenarios.Tea.P1LivingLiquid.TeaP1LivingLiquidAi.PullFormation;
        var seen = Play(fight, seconds, pull, fru ? 4.5f : 2.9f);
        Assert.Multiple(() =>
        {
            Assert.That(seen.Run.Passed, Is.True, seen.Run.ToString);
            Assert.That(seen.Begins, Is.EqualTo(pull - seconds).Within(0.1f));
            Assert.That(seen.CountsFrom, Is.EqualTo(seconds));
            Assert.That(seen.Early.Zip(formation.Waits, Vector2.Distance), Has.All.LessThan(0.9f), "waiting from the start");
            Assert.That(seen.Late.Zip(formation.Waits, Vector2.Distance), Has.All.LessThan(2f), "nobody leaves early");
            // The main tank goes with the boss.
            Assert.That(seen.InPlace.Zip(formation.Opens, Vector2.Distance).Skip(fru ? 1 : 0), Has.All.LessThan(2.5f), "in place after the pull");
            Assert.That(seen.FirstCast, Is.EqualTo(fru ? 5f : 14.28f).Within(0.1f));
            Assert.That(seen.Music, Has.Count.EqualTo(1));
            Assert.That(seen.Music, Has.All.EqualTo(pull - 0.6f).Within(0.1f));
        });
    }

    [Test]
    public void SlowerBotsWaitToo([Values(typeof(FruFullPullScenario), typeof(TeaFullPullScenario))] Type fight,
        [Values(Configuration.MinCountdown, Configuration.MaxCountdown)] int seconds, [Values(BotMovement.Human, BotMovement.Messy)] BotMovement level)
    {
        var fru = fight == typeof(FruFullPullScenario);
        var formation = fru ? AnoMech.Scenarios.Fru.P1Fatebreaker.FruP1FatebreakerAi.PullFormation : AnoMech.Scenarios.Tea.P1LivingLiquid.TeaP1LivingLiquidAi.PullFormation;
        var seen = Play(fight, seconds, fru ? -2f : 0f, 4.5f, level);
        Assert.That(seen.Late.Zip(formation.Waits, Vector2.Distance), Has.All.LessThan(2f));
        Assert.That(seen.Run.Deaths.Where(death => death.Time < 0f), Is.Empty);
    }

    [Test]
    public void TheWholePullIsClearedAfterIt([Values(typeof(FruFullPullScenario), typeof(TeaFullPullScenario))] Type fight,
        [Values(Configuration.MinCountdown, Configuration.MaxCountdown)] int seconds)
    {
        var run = ScenarioRun.Execute(fight, 0, 1, new ScenarioRunOptions { Configure = c => c.PullCountdownSeconds = seconds });
        Assert.That(run.Passed, Is.True, run.ToString);
    }

    [Test]
    public void AChangeWaitsForTheNextStart()
    {
        float? first = null;
        var counted = 0f;
        ScenarioRun.Execute(typeof(FruFullPullScenario), 0, 1, new ScenarioRunOptions
        {
            StopAt = 1f,
            Configure = c => c.PullCountdownSeconds = 16,
            Probe = p =>
            {
                first ??= p.Time;
                Plugin.Config.PullCountdown = false;
                Plugin.Config.CountdownLength = 5;
                if (p.Time < -2f) counted = p.Time - first.Value;
            },
        });
        Assert.That(first, Is.EqualTo(-18f).Within(0.1f));
        Assert.That(counted, Is.EqualTo(16f).Within(0.1f));
    }

    private static IEnumerable<(Type, int)> LaterPhases
        => Enumerable.Range(1, 4).Select(checkpoint => (typeof(FruFullPullScenario), checkpoint))
            .Concat(Enumerable.Range(1, 5).Select(checkpoint => (typeof(TeaFullPullScenario), checkpoint)));

    [Test]
    public void ALaterPhaseCountsDownToo([Values(Configuration.MinCountdown, Configuration.MaxCountdown)] int seconds,
        [ValueSource(nameof(LaterPhases))] (Type Fight, int Checkpoint) from)
    {
        float? begins = null, cast = null;
        var run = ScenarioRun.Execute(from.Fight, 0, 1, new ScenarioRunOptions
        {
            StopAt = 25f,
            Configure = c => c.PullCountdownSeconds = seconds,
            Overrides = o => ((ScenarioChainSettings)o).Checkpoint = from.Checkpoint,
            Probe = p =>
            {
                begins ??= p.Time;
                if (p.World.Children.OfType<SimEnemy>().Any(enemy => enemy.Casting.IsCasting)) cast ??= p.Time;
            },
        });
        Assert.Multiple(() =>
        {
            Assert.That(run.Passed, Is.True, run.ToString);
            Assert.That(begins, Is.EqualTo(-seconds).Within(0.1f));
            Assert.That(cast, Is.Null.Or.GreaterThanOrEqualTo(0f));
        });
    }
}
