using System.Numerics;
using System.Reflection;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Ai;
using AnoMech.Core.Game.Party;
using AnoMech.Scenarios;
using AnoMech.Scenarios.Fru.P1Fatebreaker;
using AnoMech.Scenarios.Fru.P5ParadiseRegained;

namespace AnoMech.Tests;

public class PracticeLoopTests
{
    private static void SetStreak(PracticeLoop practice, int streak)
        => typeof(PracticeLoop).GetProperty(nameof(PracticeLoop.Streak), BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)!
            .SetValue(practice, streak);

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

    // A bot's mistake that kills the player is still no fault of theirs, so the streak and AutoRestart stay.
    [Test]
    public void AnExcusedBotFailureKeepsTheStreakAndAutoRestart()
    {
        const int Streak = 3;
        PracticeLoop? practice = null;
        var excused = false;
        ScenarioRun.Execute(typeof(FruP5ParadiseRegainedScenario), 0, 50, new ScenarioRunOptions
        {
            PlayerRole = (PartyRole)new Rng(50).Fork("player-seat").Next(8),
            WriteArtifactsOnFailure = false,
            Configure = c => c.BotMovement = BotMovement.Messy,
            Probe = p =>
            {
                if (practice is null)
                {
                    practice = new PracticeLoop(p.Game);
                    SetStreak(practice, Streak);
                    practice.AutoRestart = true;
                }
                p.World.BotHabits.MistakeShare = 10f;
                if (p.Game.LastRun?.Excused == true) excused = true;
            },
        });
        Assert.Multiple(() =>
        {
            Assert.That(excused, Is.True);
            Assert.That(practice!.Streak, Is.EqualTo(Streak));
            Assert.That(practice.AutoRestart, Is.True);
        });
    }

    // In god mode the run goes on after a death, so a later failed mechanic still resets the streak.
    [Test]
    public void AnExcusedDeathInGodModeDoesNotSaveTheStreakFromALaterFailure()
    {
        const int Streak = 3;
        PracticeLoop? practice = null;
        var died = false;
        var excusedInGodMode = true;
        var failed = false;
        ScenarioRun.Execute(typeof(FruP5ParadiseRegainedScenario), 0, 50, new ScenarioRunOptions
        {
            PlayerRole = (PartyRole)new Rng(50).Fork("player-seat").Next(8),
            WriteArtifactsOnFailure = false,
            StopAt = 60f,
            Configure = c => c.BotMovement = BotMovement.Messy,
            Probe = p =>
            {
                if (practice is null)
                {
                    practice = new PracticeLoop(p.Game);
                    SetStreak(practice, Streak);
                    practice.AutoRestart = true;
                }
                p.Game.GodMode = true;
                p.World.BotHabits.MistakeShare = 10f;
                if (failed || p.Game.LastRun?.Issues.Count == 0) return;
                if (!died)
                {
                    died = true;
                    excusedInGodMode = p.Game.LastRun!.Excused;
                    p.Game.GodMode = false;
                    failed = true;
                    p.World.Fail("later");
                }
            },
        });
        Assert.Multiple(() =>
        {
            Assert.That(died, Is.True);
            Assert.That(excusedInGodMode, Is.False);
            Assert.That(practice!.Streak, Is.Zero);
            Assert.That(practice.AutoRestart, Is.False);
        });
    }

    [Test]
    public void AnUnexcusedDeathResetsTheStreakAndAutoRestart()
    {
        const int Streak = 3;
        PracticeLoop? practice = null;
        var died = false;
        ScenarioRun.Execute(typeof(FruP1FallOfFaithScenario), 0, 1, new ScenarioRunOptions
        {
            PlayerRole = (PartyRole)new Rng(1).Fork("player-seat").Next(8),
            WriteArtifactsOnFailure = false,
            Configure = c => c.BotMovement = BotMovement.Perfect,
            Probe = p =>
            {
                if (practice is null)
                {
                    practice = new PracticeLoop(p.Game);
                    SetStreak(practice, Streak);
                    practice.AutoRestart = true;
                }
                if (p.Crossed(3f)) p.World.Party.Player!.SetPosition(new Vector3(0, 0, 30f));
                if (p.World.Party.Player?.Dead == true) died = true;
            },
        });
        Assert.Multiple(() =>
        {
            Assert.That(died, Is.True);
            Assert.That(practice!.Streak, Is.Zero);
            Assert.That(practice.AutoRestart, Is.False);
        });
    }
}
