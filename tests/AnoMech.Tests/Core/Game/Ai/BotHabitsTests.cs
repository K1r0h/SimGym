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

    [TestCase(BotMovement.Perfect, false)]
    [TestCase(BotMovement.Human, true)]
    [TestCase(BotMovement.Messy, true)]
    public void BotsFidgetWhileNothingIsDue(BotMovement level, bool fidgets)
    {
        var stood = Waiting(level).Select(path => path.Zip(path.Skip(1), Vector3.Distance).Sum()).ToList();
        Assert.That(stood.Count(walked => walked > 0.5f), fidgets ? Is.GreaterThan(1) : Is.Zero);
    }

    [Test]
    public void EachBotFidgetsOnItsOwnRhythm()
    {
        var steps = Waiting(BotMovement.Human).Select(path => string.Concat(path.Zip(path.Skip(1), (a, b) => a == b ? '.' : 'x'))).Where(p => p.Contains('x')).ToList();
        Assert.That(steps, Is.Unique);
    }

    // The party stands about after the Fatebreaker's opener and is sent to the wall at 33.2 s.
    private const float SentToTheWallAt = 33.2f;

    [Test]
    public void HumanBotsDoNotLeaveAsOne()
    {
        var spreads = Enumerable.Range(0, 5).Select(seed =>
        {
            var from = new Dictionary<PartyRole, Vector3>();
            var left = new Dictionary<PartyRole, float>();
            Play(BotMovement.Human, seed, SentToTheWallAt + 3f, (time, bot) =>
            {
                if (time < SentToTheWallAt - 1.5f) from[bot.Role] = bot.Position;
                else if (Vector3.Distance(bot.Position, from[bot.Role]) > 3f) left.TryAdd(bot.Role, time);
            });
            return left.Values.Max() - left.Values.Min();
        });
        Assert.That(spreads.Average(), Is.GreaterThan(0.4f));
    }

    private static List<List<Vector3>> Waiting(BotMovement level)
    {
        var paths = new Dictionary<PartyRole, List<Vector3>>();
        Play(level, Seed, 31f, (time, bot) =>
        {
            if (time < 22f) return;
            if (!paths.TryGetValue(bot.Role, out var path)) paths[bot.Role] = path = [];
            path.Add(bot.Position);
        });
        return paths.Values.ToList();
    }

    private static void Play(BotMovement level, int seed, float until, Action<float, SimPartyNpc> everyFrame)
        => ScenarioRun.Execute(typeof(FruP1FatebreakerScenario), 0, seed, new ScenarioRunOptions
        {
            WriteArtifactsOnFailure = false,
            StopAt = until,
            Configure = c => c.BotMovement = level,
            Probe = p =>
            {
                foreach (var bot in Enum.GetValues<PartyRole>().Select(p.Member).OfType<SimPartyNpc>()) everyFrame(p.Time, bot);
            },
        });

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
