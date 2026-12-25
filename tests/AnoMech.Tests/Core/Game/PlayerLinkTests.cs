using System.Numerics;
using AnoMech.Core.Game;

namespace AnoMech.Tests;

public class PlayerLinkTests
{
    private const float Frame = 1f / 60f;
    private const float RunSpeed = 6f;
    private const float Ping = 0.2f;

    private readonly PlayerLink link = new();
    private Placement body;

    [SetUp]
    public void Reset()
    {
        link.Clear();
        body = new Placement(Vector3.Zero, 0f);
    }

    private void Tick(float ping = Ping, bool settled = false) => link.Tick(Frame, ping, () => body, settled);

    private void Walk(float seconds, float ping = Ping, bool settled = false)
    {
        for (var t = 0f; t < seconds; t += Frame)
        {
            body = body with { Position = body.Position + Vector3.UnitX * RunSpeed * Frame };
            Tick(ping, settled);
        }
    }

    private void Stand(float seconds)
    {
        for (var t = 0f; t < seconds; t += Frame) Tick();
    }

    [Test]
    public void WithoutPingItStaysOutOfTheWay()
    {
        Walk(1f, ping: 0f);
        Assert.That(link.Known, Is.Null);
        var ran = false;
        link.AfterOneWay(() => ran = true);
        Assert.That(ran);
    }

    [Test]
    public void AWalkerIsKnownBetweenOneRoundTripAndOneReportMoreBehind()
    {
        Tick();
        Walk(1f);
        for (var i = 0; i < 60; i++)
        {
            Walk(Frame / 2f);
            var behind = (body.Position.X - link.Known!.Value.Position.X) / RunSpeed;
            Assert.That(behind, Is.InRange(Ping - 0.001f, Ping + PlayerLink.ReportInterval + 2 * Frame));
        }
    }

    [Test]
    public void KnownMovesInSteps()
    {
        Tick();
        Walk(1f);
        var seen = new HashSet<float>();
        for (var i = 0; i < 60; i++)
        {
            Walk(Frame / 2f);
            seen.Add(link.Known!.Value.Position.X);
        }
        Assert.That(seen, Has.Count.InRange(8, 12));
    }

    [Test]
    public void TheFirstStepAfterStandingIsReportedAtOnce()
    {
        Tick();
        Stand(1f);
        body = new Placement(Vector3.UnitX, 0f);
        Tick();
        Stand(Ping - 2 * Frame);
        Assert.That(link.Known!.Value.Position, Is.EqualTo(Vector3.Zero));
        Stand(3 * Frame);
        Assert.That(link.Known!.Value.Position, Is.EqualTo(Vector3.UnitX));
    }

    [Test]
    public void ATurnOnTheSpotIsReportedToo()
    {
        Tick();
        body = body with { Rotation = 2f };
        Tick();
        Assert.That(link.Known!.Value.Rotation, Is.EqualTo(0f));
        Stand(Ping + Frame);
        Assert.That(link.Known!.Value.Rotation, Is.EqualTo(2f));
    }

    [Test]
    public void WhoeverStopsIsKnownExactlyThereInTheEnd()
    {
        Tick();
        Walk(0.73f);
        Stand(Ping + PlayerLink.ReportInterval + 2 * Frame);
        Assert.That(link.Known, Is.EqualTo(body));
    }

    [Test]
    public void MovedByTheServerThePlayerIsKnownWhereTheyAre()
    {
        Tick();
        Walk(0.5f);
        for (var i = 0; i < 20; i++)
        {
            Walk(Frame / 2f, settled: true);
            Assert.That(link.Known, Is.EqualTo(body));
        }
    }

    [Test]
    public void NothingReportedBeforeSettlingComesBack()
    {
        Tick();
        Walk(0.5f);
        link.Settle();
        Assert.That(link.Known, Is.Null);
        body = new Placement(new Vector3(-10f, 0f, 0f), 1f);
        for (var i = 0; i < 60; i++)
        {
            Tick();
            Assert.That(link.Known, Is.EqualTo(body));
        }
    }

    [Test]
    public void APressReachesTheServerHalfwayAndComesBackAfterTheWholeTrip()
    {
        Tick();
        float? arrived = null, seen = null;
        var now = 0f;
        link.AfterOneWay(() =>
        {
            arrived = now;
            link.AfterOneWay(() => seen = now);
        });
        while (now < 1f)
        {
            now += Frame;
            Tick();
        }
        Assert.That(arrived, Is.InRange(Ping / 2f - 0.001f, Ping / 2f + Frame));
        Assert.That(seen, Is.InRange(Ping - 0.001f, Ping + Frame));
    }

    [Test]
    public void TurningPingOffLosesNoPress()
    {
        Tick();
        var ran = 0;
        link.AfterOneWay(() =>
        {
            ran++;
            link.AfterOneWay(() => ran++);
        });
        Tick(ping: 0f);
        Assert.That(ran, Is.EqualTo(2));
        Assert.That(link.Known, Is.Null);
    }

    [Test]
    public void ClearingDropsPressesUnderway()
    {
        Tick();
        var ran = false;
        link.AfterOneWay(() => ran = true);
        link.Clear();
        Stand(1f);
        Assert.That(ran, Is.False);
    }
}
