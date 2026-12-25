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
