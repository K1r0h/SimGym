using System.Numerics;
using AnoMech.Core.Game.Ai;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Game;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.SimObjects;
using AnoMech.Scenarios;
using AnoMech.Scenarios.Fru;
using static AnoMech.Scenarios.Fru.FruConstants;

namespace AnoMech.Tests;

public class PullCountdownTests
{
    private const int Seconds = 16;

    private sealed record Seen(ScenarioRun Run, float FirstTime, float? BossUp, float? FirstCast, bool ShownAtFirst, bool GoneAfter);

    private static Seen Play(int countdown, int checkpoint = 0, float stopAt = 45f)
    {
        float? first = null, boss = null, cast = null;
        var shown = false;
        var gone = false;
        var run = ScenarioRun.Execute(typeof(FruFullPullScenario), 0, 1, new ScenarioRunOptions
        {
            StopAt = stopAt,
            Configure = c => c.PullCountdownSeconds = countdown,
            Overrides = o => ((ScenarioChainSettings)o).Checkpoint = checkpoint,
            Probe = p =>
            {
                var countdownNow = ((FakeCountdown)Natives.Countdown).Running;
                if (first is null) shown = countdownNow != null;
                first ??= p.Time;
                gone = countdownNow == null;
                foreach (var enemy in p.World.Children.OfType<SimEnemy>())
                {
                    if (enemy.BNpcBaseId == BNpcBaseId.Fatebreaker && enemy.IsActive) boss ??= p.Time;
                    if (enemy.Casting.IsCasting) cast ??= p.Time;
                }
            },
        });
        return new(run, first!.Value, boss, cast, shown, gone);
    }

    [Test]
    public void TheFirstCastComesSevenSecondsAfterTheCountdown()
    {
        var seen = Play(Seconds);
        Assert.Multiple(() =>
        {
            Assert.That(seen.Run.Passed, Is.True, seen.Run.ToString);
            Assert.That(seen.FirstTime, Is.EqualTo(-(Seconds + 2f)).Within(0.2f));
            Assert.That(seen.BossUp, Is.LessThan(-Seconds));
            // The run's zero is 2s after the pull.
            Assert.That(seen.FirstCast + 2f, Is.EqualTo(7f).Within(0.1f));
            Assert.That(seen.ShownAtFirst, Is.True);
            Assert.That(seen.GoneAfter, Is.True);
        });
    }

    [Test]
    public void ThePartyWaitsSouthAndSetsOffAsTheCountdownEnds([Values] BotMovement level, [Range(1, 10)] int seed)
    {
        // The run's zero is 2s after the pull.
        const float pull = -2f;
        var formation = AnoMech.Scenarios.Fru.P1Fatebreaker.FruP1FatebreakerAi.PullFormation;
        List<Vector2> early = [], late = [], after = [];
        ScenarioRun.Execute(typeof(FruFullPullScenario), 0, seed, new ScenarioRunOptions
        {
            StopAt = 5f,
            Configure = c => { c.PullCountdownSeconds = Seconds; c.BotMovement = level; },
            Probe = p =>
            {
                List<Vector2> Now() => PerRole.All.Select(role => p.World.Party.Get(role)!.Position).Select(at => new Vector2(at.X, at.Z)).ToList();
                if (early.Count == 0) early = Now();
                if (p.Crossed(pull - 0.1f)) late = Now();
                if (p.Crossed(4.5f)) after = Now();
            },
        });
        Assert.Multiple(() =>
        {
            Assert.That(early.All(at => at.Y > 5f), Is.True, "south of the boss");
            Assert.That(early.Zip(formation.Waits, Vector2.Distance), Has.All.LessThan(0.9f));
            Assert.That(early.SelectMany((a, i) => early.Skip(i + 1).Select(b => Vector2.Distance(a, b))), Has.All.GreaterThan(1.5f), "nobody on top of another");
            Assert.That(late.Zip(formation.Waits, Vector2.Distance), Has.All.LessThan(2f), "nobody leaves early");
            Assert.That(after.Zip(formation.Opens, Vector2.Distance).Where((_, i) => i != (int)PartyRole.MainTank), Has.All.LessThan(level == BotMovement.Messy ? 4.5f : 2.5f), "everyone in place for the first cast");
        });
    }

    [Test]
    public void TheBossWaitsNorthAndRunsInAsHeIsPulled()
    {
        List<Placement> seen = [];
        ScenarioRun.Execute(typeof(FruFullPullScenario), 0, 1, new ScenarioRunOptions
        {
            StopAt = 4f,
            Configure = c => c.PullCountdownSeconds = Seconds,
            Probe = p =>
            {
                var boss = p.World.Children.OfType<SimEnemy>().First(e => e.BNpcBaseId == BNpcBaseId.Fatebreaker);
                if (seen.Count == 0 || p.Crossed(-2.1f) || p.Crossed(0.5f)) seen.Add(boss.Placement());
            },
        });
        Assert.Multiple(() =>
        {
            Assert.That(seen, Has.Count.EqualTo(3));
            Assert.That(seen.Take(2).Select(at => MathF.Cos(at.Rotation)), Has.All.EqualTo(1f).Within(0.01f), "looking south until the pull");
            Assert.That(seen.Take(2).Select(at => Vector3.Distance(at.Position, new Vector3(0, 0, -10f))), Has.All.LessThan(0.1f), "until the pull");
            Assert.That(seen[2].Position.Length(), Is.LessThan(0.1f), "in the middle 2.5s after it");
            Assert.That(MathF.Cos(seen[2].Rotation), Is.EqualTo(-1f).Within(0.05f), "facing north");
        });
    }

    [Test]
    public void TheBossTurnsRedAsHeIsPulled()
    {
        bool? waiting = null, fighting = null;
        ScenarioRun.Execute(typeof(FruFullPullScenario), 0, 1, new ScenarioRunOptions
        {
            StopAt = 1f,
            Configure = c => c.PullCountdownSeconds = Seconds,
            Probe = p =>
            {
                var boss = p.World.Children.OfType<SimEnemy>().First(e => e.BNpcBaseId == BNpcBaseId.Fatebreaker);
                bool Red() => ((FakeBattleChara)boss.Proxy!).Tagger == p.World.Party.Player!.GameObjectId;
                if (p.Crossed(-5f)) waiting = Red();
                if (p.Crossed(0f)) fighting = Red();
            },
        });
        Assert.That((waiting, fighting), Is.EqualTo((false, true)));
    }

    [Test]
    public void OffStartsAtOnce()
    {
        var seen = Play(0);
        Assert.Multiple(() =>
        {
            Assert.That(seen.FirstTime, Is.EqualTo(0f).Within(0.2f));
            Assert.That(seen.FirstCast, Is.EqualTo(5f).Within(0.1f));
            Assert.That(seen.ShownAtFirst, Is.False);
        });
    }

    [Test]
    public void ALaterPhaseWaitsForTheCountdownToo([Values(1, 2, 3, 4)] int checkpoint)
    {
        var seen = Play(Seconds, checkpoint, 30f);
        Assert.Multiple(() =>
        {
            Assert.That(seen.Run.Passed, Is.True, seen.Run.ToString);
            Assert.That(seen.FirstTime, Is.EqualTo(-Seconds).Within(0.2f));
            Assert.That(seen.FirstCast, Is.GreaterThan(0f));
        });
    }

    [Test]
    public void APhaseAloneHasNoCountdown()
    {
        IScenario phase = new AnoMech.Scenarios.Fru.P1Fatebreaker.FruP1FullScenario();
        Assert.That(phase.StartsAfterPull, Is.Null);
    }
}
