using System.Numerics;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Ai;
using AnoMech.Core.Game.Party;
using AnoMech.Core.SimObjects;
using AnoMech.Scenarios.Fru.P1Fatebreaker;
using AnoMech.Scenarios.Fru.P2DiamondDust;
using AnoMech.Scenarios.Fru.P4CrystallizeTime;

namespace AnoMech.Tests;

public class BotHabitsTests
{
    private const int Seed = 1234;
    private const float ReplayedSeconds = 35f;

    [Test]
    public void PerfectIsTheDefault() => Assert.That(new Configuration().BotMovement, Is.EqualTo(BotMovement.Perfect));

    [TestCase(BotMovement.Perfect)]
    [TestCase(BotMovement.Human)]
    [TestCase(BotMovement.Messy)]
    public void SameSeedSameMovement(BotMovement level)
    {
        var first = BotPath(level);
        var second = BotPath(level);
        Assert.That(second, Is.EqualTo(first));
    }

    [TestCase(BotMovement.Human)]
    [TestCase(BotMovement.Messy)]
    public void OtherLevelsStrayFromThePerfectPath(BotMovement level)
    {
        var strayed = BotPath(level).Zip(BotPath(BotMovement.Perfect), Vector3.Distance).ToList();
        Assert.That(strayed.Average(), Is.GreaterThan(0.1f));
    }

    [TestCase(BotMovement.Perfect)]
    [TestCase(BotMovement.Human)]
    [TestCase(BotMovement.Messy)]
    public void HabitsLeaveTheMechanicRollsAlone(BotMovement level)
    {
        var untouched = new SimWorld(new EventScheduler());
        var played = new SimWorld(new EventScheduler());
        untouched.Reseed(Seed);
        played.Reseed(Seed);
        played.BotHabits.StartRun(level);
        Assert.That(Rolls(played), Is.EqualTo(Rolls(untouched)));

        static int[] Rolls(SimWorld world) => Enumerable.Range(0, 20).Select(_ => world.Rng.Next(1000)).ToArray();
    }

    [TestCase(typeof(FruP1FatebreakerScenario))]
    [TestCase(typeof(FruP2DiamondDustScenario))]
    [TestCase(typeof(FruP4CrystallizeTimeScenario))]
    public void HumanBotsSurvive(Type scenario)
    {
        for (var seed = 0; seed < 5; seed++)
        {
            var run = ScenarioRun.Execute(scenario, 0, seed, new ScenarioRunOptions { Configure = c => c.BotMovement = BotMovement.Human });
            Assert.That(run.Passed, Is.True, run.ToString());
        }
    }

    private static List<Vector3> BotPath(BotMovement level)
    {
        var path = new List<Vector3>();
        ScenarioRun.Execute(typeof(FruP2DiamondDustScenario), 0, Seed, new ScenarioRunOptions
        {
            WriteArtifactsOnFailure = false,
            StopAt = ReplayedSeconds,
            Configure = c => c.BotMovement = level,
            Probe = p => path.AddRange(Enum.GetValues<PartyRole>().Select(p.Member).OfType<SimPartyNpc>().Select(m => m.Position)),
        });
        return path;
    }
}
