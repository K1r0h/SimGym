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
}
