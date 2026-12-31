using System.Numerics;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.SimObjects;
using AnoMech.Scenarios;
using AnoMech.Scenarios.Fru;
using AnoMech.Scenarios.Fru.P1Fatebreaker;

namespace AnoMech.Tests;

public class PauseTests
{
    private static List<Vector3> Bots(SimWorld world) => PerRole.All.Where(role => role != world.Party.PlayerRole).Select(role => world.Party.Get(role)!.Position).ToList();

    [TestCase(8f)]
    [TestCase(41.5f)]
    [TestCase(95f)]
    public void NothingMovesWhilePausedAndTheRunGoesOnFromThere(float at)
    {
        var heldFrames = 0;
        float? heldTime = null;
        Vector3 caught = default, back = default;
        List<Vector3> before = [], after = [];
        bool? counted = null;
        var countFrames = 0;
        var run = ScenarioRun.Execute(typeof(FruP1FullScenario), 0, 1, new ScenarioRunOptions
        {
            Probe = p =>
            {
                p.Game.RunFinished -= Finished;
                p.Game.RunFinished += Finished;
                if (heldTime is null && p.Time >= at)
                {
                    heldTime = p.Time;
                    before = Bots(p.World);
                    caught = p.World.Party.Player!.BodyPosition;
                    p.Game.TogglePause();
                    return;
                }
                if (!p.Game.Held)
                {
                    if (heldFrames > 0 && back == default) back = p.World.Party.Player!.BodyPosition;
                    return;
                }
                heldFrames++;
                Assert.That(p.Time, Is.EqualTo(heldTime!.Value));
                if (heldFrames == 60) p.World.Party.Player!.SetPosition(caught + new Vector3(0, 0, 6f));
                if (heldFrames == 300)
                {
                    after = Bots(p.World);
                    p.Game.TogglePause();
                }
                if (heldFrames > 300) countFrames++;
            },
        });
        void Finished(bool clean) => counted = clean;
        Assert.Multiple(() =>
        {
            Assert.That(run.Passed, Is.True, run.ToString);
            Assert.That(after, Is.EqualTo(before));
            Assert.That(countFrames, Is.InRange(170, 190), "three seconds to get ready");
            Assert.That(Vector3.Distance(back, caught), Is.LessThan(0.5f), "back where the pause caught the player");
            Assert.That(counted, Is.False, "not a run for the streak");
        });
    }

    [Test]
    public void TheCountdownCannotBePaused()
    {
        var held = false;
        ScenarioRun.Execute(typeof(FruFullPullScenario), 0, 1, new ScenarioRunOptions
        {
            StopAt = 1f,
            Configure = c => c.PullCountdownSeconds = 16,
            Probe = p =>
            {
                if (p.Game.PullsIn is null) return;
                p.Game.TogglePause();
                held |= p.Game.Held;
            },
        });
        Assert.That(held, Is.False);
    }

    [Test]
    public void TheCountdownHoldsBackTheGamesTextsUntilThePull()
    {
        int during = 0, after = 0;
        ScenarioRun.Execute(typeof(FruFullPullScenario), 0, 1, new ScenarioRunOptions
        {
            StopAt = 1f,
            Configure = c => c.PullCountdownSeconds = 16,
            Probe = p =>
            {
                var heldBack = ((FakeCountdown)Natives.Countdown).HeldBack;
                if (p.Game.PullsIn is not null) during = heldBack;
                after = heldBack;
            },
        });
        Assert.That(during, Is.GreaterThan(800), "every frame of it");
        Assert.That(after, Is.LessThanOrEqualTo(during + 1));
    }

    private static IEnumerable<TestCaseData> ForcedMoves()
    {
        yield return new TestCaseData((SimPlayer player) => player.Push(MathF.PI / 2, 12f, 0.8f)).SetArgDisplayNames("push");
        yield return new TestCaseData((SimPlayer player) => player.IceSlideTo(player.BodyPosition + new Vector3(12f, 0, 0), 1.2f)).SetArgDisplayNames("ice slide");
        yield return new TestCaseData((SimPlayer player) => player.CarryTo(player.BodyPosition + new Vector3(12f, 0, 0))).SetArgDisplayNames("carry");
    }

    // The client carries its player on through a pause.
    [TestCaseSource(nameof(ForcedMoves))]
    public void APauseDoesNotCutAForcedMoveShort(Action<SimPlayer> move)
    {
        Vector3 landing = default, back = default;
        var heldFrames = 0;
        ScenarioRun.Execute(typeof(FruP1FullScenario), 0, 1, new ScenarioRunOptions
        {
            WriteArtifactsOnFailure = false,
            Takeovers = [new Takeover(1f, new Vector2(-4f, 0f))],
            StopAt = 6f,
            Probe = p =>
            {
                p.Game.GodMode = true;
                var player = p.World.Party.Player!;
                if (p.Crossed(3f))
                {
                    landing = player.BodyPosition + new Vector3(12f, 0, 0);
                    move(player);
                }
                if (heldFrames == 0 && p.Crossed(3.3f)) p.Game.TogglePause();
                if (!p.Game.Held)
                {
                    if (heldFrames > 0 && back == default) back = player.BodyPosition;
                    return;
                }
                // Walks off once there.
                if (++heldFrames == 180) player.SetPosition(new Vector3(0, 0, 6f));
                if (heldFrames == 240) p.Game.TogglePause();
            },
        });
        Assert.That(Vector3.Distance(back, landing), Is.LessThan(0.5f), $"back at {back}, not {landing}");
    }

    [Test]
    public void StoppingWhileItCountsBackInEndsThePause()
    {
        float? counting = null, left = null;
        var stopped = false;
        ScenarioRun.Execute(typeof(FruP1FullScenario), 0, 1, new ScenarioRunOptions
        {
            Probe = p =>
            {
                if (stopped || p.Time < 5f) return;
                stopped = true;
                p.Game.TogglePause();
                p.Game.TogglePause();
                counting = p.Game.LastRun!.ResumesIn;
                p.Game.LeaveNow();
                left = p.Game.LastRun.ResumesIn;
            },
            StopAt = 5.1f,
        });
        Assert.That((counting, left), Is.EqualTo(((float?)3f, (float?)null)));
    }

    [TestCase(false)]
    [TestCase(true)]
    public void ThePlayersActionsStandStillUntilItGoesOnOrEnds(bool leaves)
    {
        var frozen = new List<bool>();
        var paused = false;
        ScenarioRun.Execute(typeof(FruP1FullScenario), 0, 1, new ScenarioRunOptions
        {
            StopAt = 6f,
            Probe = p =>
            {
                Assert.That(Natives.PlayerInput.FreezeActions, Is.EqualTo(p.Game.Held), $"{p.Time:F2}");
                if (paused || p.Time < 5f) return;
                paused = true;
                p.Game.TogglePause();
                frozen.Add(Natives.PlayerInput.FreezeActions);
                p.Game.TogglePause();
                frozen.Add(Natives.PlayerInput.FreezeActions);
                if (leaves) p.Game.LeaveNow();
            },
        });
        frozen.Add(Natives.PlayerInput.FreezeActions);
        Assert.That(frozen, Is.EqualTo(new[] { true, true, false }), "also while it counts back in");
    }

    [Test]
    public void EverybodyButThePlayerHoldsStillOnEachPausedFrame()
    {
        var frames = 0;
        FakeBattleChara.StillFrames = FakeBattleChara.PlayerStillFrames = 0;
        ScenarioRun.Execute(typeof(FruP1FullScenario), 0, 1, new ScenarioRunOptions
        {
            StopAt = 6f,
            Probe = p =>
            {
                if (frames == 0 && p.Time >= 5f) p.Game.TogglePause();
                if (!p.Game.Held) return;
                if (++frames == 20) p.Game.TogglePause();
            },
        });
        Assert.That(frames, Is.GreaterThan(180));
        Assert.That(FakeBattleChara.StillFrames, Is.GreaterThan(180 * 8), "seven bots and the boss");
        Assert.That(FakeBattleChara.PlayerStillFrames, Is.Zero);
    }
}
