using System.Numerics;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Party;
using AnoMech.Core.SimObjects;
using AnoMech.Scenarios;
using AnoMech.Scenarios.Tea;
using AnoMech.Scenarios.Tea.P1LivingLiquid;
using AnoMech.Scenarios.Tea.P2BjCc;
using AnoMech.Scenarios.Tea.P3AlexanderPrime;
using static AnoMech.Scenarios.Tea.TeaConstants;

namespace AnoMech.Tests;

public class TeaPullTests
{
    private const int Seconds = 16;

    [Test]
    public void ThePartyWaitsScatteredAndTheBossWaitsNorth([Range(1, 5)] int seed)
    {
        var formation = TeaP1LivingLiquidAi.PullFormation;
        List<Vector2> early = [], late = [], after = [];
        List<Placement> boss = [];
        var run = ScenarioRun.Execute(typeof(TeaFullPullScenario), 0, seed, new ScenarioRunOptions
        {
            StopAt = 45f,
            Configure = c => c.PullCountdownSeconds = Seconds,
            Probe = p =>
            {
                List<Vector2> Now() => PerRole.All.Select(role => p.World.Party.Get(role)!.Position).Select(at => new Vector2(at.X, at.Z)).ToList();
                if (early.Count == 0) early = Now();
                if (p.Time < -0.1f) boss.AddRange(p.World.Children.OfType<SimEnemy>().Where(e => e.BNpcBaseId == BNpcBaseId.LivingLiquid).Select(e => e.Placement()));
                if (p.Crossed(-0.1f)) late = Now();
                if (p.Crossed(2.9f)) after = Now();
            },
        });
        Assert.Multiple(() =>
        {
            Assert.That(run.Passed, Is.True, run.ToString);
            Assert.That(early.Zip(formation.Waits, Vector2.Distance), Has.All.LessThan(0.9f));
            Assert.That(late.Zip(formation.Waits, Vector2.Distance), Has.All.LessThan(2f), "nobody leaves early");
            Assert.That(after.Zip(formation.Opens, Vector2.Distance), Has.All.LessThan(2.5f), "in place after the pull");
            Assert.That(boss, Is.Not.Empty);
            Assert.That(boss.Select(at => Vector3.Distance(at.Position, new Vector3(0f, 0f, -15f))), Has.All.LessThan(0.1f));
            Assert.That(boss.Select(at => MathF.Cos(at.Rotation)), Has.All.EqualTo(1f).Within(0.01f));
        });
    }

    [TestCase(typeof(TeaP2BjCcScenario), 158.81f)]
    [TestCase(typeof(TeaP3AlexanderPrimeScenario), 89.42f)]
    [TestCase(typeof(TeaP3AlexanderPrimeScenario), 141.90f)]
    public void BruteJusticeLeapsBeforeHeLands(Type scenario, float at)
    {
        Vector3? before = null, leaping = null, landed = null;
        ScenarioRun.Execute(scenario, 0, 1, new ScenarioRunOptions
        {
            StopAt = at + 1.5f,
            Probe = p =>
            {
                var boss = p.World.Children.OfType<SimEnemy>().FirstOrDefault(e => e.BNpcBaseId == BNpcBaseId.BruteJustice && e.IsActive);
                if (p.Crossed(at - 0.1f)) before = boss?.Position;
                if (p.Crossed(at + 0.8f)) leaping = boss?.Position;
                if (p.Crossed(at + 1.1f)) landed = boss?.Position;
            },
        });
        Assert.That(before, Is.Not.Null);
        Assert.That(Vector3.Distance(before!.Value, leaping!.Value), Is.LessThan(1f), "still where he stood");
        Assert.That(Vector3.Distance(leaping.Value, landed!.Value), Is.GreaterThan(5f), "on his target");
    }
}
