using AnoMech.Scenarios;
using AnoMech.Core.Game.Ai;
using AnoMech.Core.Game.Party;
using AnoMech.Core.SimObjects;
using AnoMech.Scenarios.Fru;
using AnoMech.Scenarios.Fru.P1Fatebreaker;
using static AnoMech.Scenarios.Fru.FruConstants;

namespace AnoMech.Tests;

public class BotFacingTests
{
    [Test]
    public void ABotStandingStillLooksAtTheBoss([Values(BotMovement.Perfect, BotMovement.Human)] BotMovement level)
    {
        var standing = new float[8];
        var looked = 0;
        ScenarioRun.Execute(typeof(FruFullPullScenario), 0, 1, new ScenarioRunOptions
        {
            StopAt = 30f,
            Configure = c => { c.BotMovement = level; c.PullCountdownSeconds = 10; },
            Probe = p =>
            {
                if (p.World.Children.OfType<SimEnemy>().FirstOrDefault(e => e.BNpcBaseId == BNpcBaseId.Fatebreaker) is not { Targetable: true } boss) return;
                foreach (var role in PerRole.All)
                {
                    if (p.World.Party.Get(role) is not SimPartyNpc bot) continue;
                    standing[(int)role] = bot.AtEase ? standing[(int)role] + ScenarioRun.FrameSeconds : 0f;
                    if (standing[(int)role] < 0.4f) continue;
                    looked++;
                    var off = MathF.IEEERemainder(bot.Placement().Face(boss.Position).Rotation - bot.Rotation, MathF.Tau);
                    Assert.That(MathF.Abs(off), Is.LessThan(0.15f), $"{role} at {p.Time:F1}");
                }
            },
        });
        Assert.That(looked, Is.GreaterThan(1000));
    }

    [TestCase(10)]
    [TestCase(0)]
    public void BotsDrawTheirWeaponsAsThePullStarts(int countdown)
    {
        // The run's zero is 2s after the pull.
        const float pull = -2f;
        int before = 0, after = 0;
        ScenarioRun.Execute(typeof(FruFullPullScenario), 0, 1, new ScenarioRunOptions
        {
            StopAt = 10f,
            Configure = c => c.PullCountdownSeconds = countdown,
            Probe = p =>
            {
                var bots = PerRole.All.Select(p.World.Party.Get).OfType<SimPartyNpc>().Where(bot => bot.Proxy is { Exists: true }).ToList();
                var drawn = bots.Count(bot => ((FakeBattleChara)bot.Proxy!).WeaponDrawn);
                if (countdown > 0 && p.Time < pull - 0.8f)
                {
                    before += bots.Count;
                    Assert.That(drawn, Is.Zero, $"{p.Time:F1}");
                }
                else if (p.Time > 1f)
                {
                    after += bots.Count;
                    Assert.That(drawn, Is.EqualTo(7), $"{p.Time:F1}");
                }
            },
        });
        Assert.That(after, Is.GreaterThan(0));
        Assert.That(before > 0, Is.EqualTo(countdown > 0));
    }
}
