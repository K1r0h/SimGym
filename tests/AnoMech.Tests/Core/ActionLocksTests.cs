using AnoMech.Core.Game;
using AnoMech.Core.UserActions;

namespace AnoMech.Tests;

public class ActionLocksTests
{
    private const uint FightOrFlight = 20;
    private const uint LastBastion = 199;

    [Test]
    public void AnInstantLocksAndACastBarDoesNot()
    {
        Assert.Multiple(() =>
        {
            Assert.That(ActionLocks.Of(FightOrFlight, hardCast: false), Is.EqualTo(0.6f));
            Assert.That(ActionLocks.Of(LastBastion, hardCast: false), Is.EqualTo(3.86f));
            Assert.That(ActionLocks.Of(FightOrFlight, hardCast: true), Is.Zero);
        });
    }

    // How ActionEffectHandler waits for the server's answer.
    [Test]
    public void TheAnswerTakesAWholeRoundTrip()
    {
        const float frame = 0.01f, ping = 0.08f;
        var link = new PlayerLink();
        link.Tick(frame, ping, () => default, settled: false);
        float? answered = null;
        var now = 0f;
        link.AfterOneWay(() => link.AfterOneWay(() => answered = now));
        for (var i = 1; i <= 20; i++)
        {
            now = i * frame;
            link.Tick(frame, ping, () => default, settled: false);
        }
        Assert.That(answered, Is.EqualTo(ping).Within(frame + 0.001f));
    }
}
