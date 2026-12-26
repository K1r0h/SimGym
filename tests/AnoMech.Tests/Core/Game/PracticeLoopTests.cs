using System.Numerics;
using AnoMech.Core.Game;
using AnoMech.Scenarios.Fru.P1Fatebreaker;

namespace AnoMech.Tests;

public class PracticeLoopTests
{
    [Test]
    public void ADeathAfterTheRunIsOverChangesNothing()
    {
        SessionStatus? after = null;
        PracticeLoop? practice = null;
        var failed = 0;
        ScenarioRun.Execute(typeof(FruP1FallOfFaithScenario), 0, 1, new ScenarioRunOptions
        {
            Probe = p =>
            {
                practice ??= new PracticeLoop(p.Game);
                if (after is not null || p.Game.Status != SessionStatus.Succeeded) return;
                p.Game.RunFailed += () => failed++;
                practice.AutoRestart = true;
                p.World.Party.Player!.SetPosition(new Vector3(0, 0, 30f));
                for (var i = 0; i < 60 * 8; i++) p.Game.Tick(1 / 60f);
                Assert.That(p.World.Party.Player.Dead, Is.True, "the wall still kills");
                after = p.Game.Status;
            },
        });
        Assert.Multiple(() =>
        {
            Assert.That(after, Is.EqualTo(SessionStatus.Succeeded));
            Assert.That(practice!.Streak, Is.EqualTo(1));
            Assert.That(practice.AutoRestart, Is.True);
            Assert.That(failed, Is.Zero);
        });
    }
}
