using System.Numerics;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Ai;
using AnoMech.Core.Game.Party;
using AnoMech.Core.SimObjects;
using AnoMech.Scenarios.Fru.P2DiamondDust;

namespace AnoMech.Tests;

public class BotHabitsTests
{
    private const int Seed = 1234;

    [Test]
    public void PerfectIsTheDefault() => Assert.That(new Configuration().BotMovement, Is.EqualTo(BotMovement.Perfect));

    [TestCase(BotMovement.Perfect)]
    [TestCase(BotMovement.Human)]
    [TestCase(BotMovement.Messy)]
    public void SameSeedSameMovement(BotMovement level)
        => Assert.That(BotPath(level), Is.EqualTo(BotPath(level)));

    [Test]
    public void HumanBotsTakeAnotherPathThanPerfectOnes()
        => Assert.That(BotPath(BotMovement.Human), Is.Not.EqualTo(BotPath(BotMovement.Perfect)));

    [TestCase(BotMovement.Human)]
    [TestCase(BotMovement.Messy)]
    public void HabitsLeaveTheMechanicRollsAlone(BotMovement level)
    {
        var perfect = new SimWorld(new EventScheduler());
        var other = new SimWorld(new EventScheduler());
        perfect.Reseed(Seed);
        other.Reseed(Seed);
        perfect.BotHabits.StartRun(BotMovement.Perfect);
        other.BotHabits.StartRun(level);
        Assert.That(Rolls(other), Is.EqualTo(Rolls(perfect)));

        static int[] Rolls(SimWorld world) => Enumerable.Range(0, 20).Select(_ => world.Rng.Next(1000)).ToArray();
    }

    private static List<Vector3> BotPath(BotMovement level)
    {
        var path = new List<Vector3>();
        ScenarioRun.Execute(typeof(FruP2DiamondDustScenario), 0, Seed, new ScenarioRunOptions
        {
            WriteArtifactsOnFailure = false,
            StopAt = 15f,
            Configure = c => c.BotMovement = level,
            Probe = p => path.AddRange(Enum.GetValues<PartyRole>().Select(p.Member).OfType<SimPartyNpc>().Select(m => m.Position)),
        });
        return path;
    }
}
