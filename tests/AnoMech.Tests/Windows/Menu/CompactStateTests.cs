using AnoMech.Core.Game;
using AnoMech.Windows.Menu;

namespace AnoMech.Tests.Windows;

public class CompactStateTests
{
    private readonly CompactState state = new();

    private bool Tick(SessionStatus status, bool auto = true)
    {
        state.Tick(status >= SessionStatus.InZone, status, auto);
        return state.IsCompact;
    }

    [SetUp]
    public void SetUp() => Tick(SessionStatus.Offline);

    [Test]
    public void StaysSmallForTheWholeStay()
    {
        foreach (var status in new[] { SessionStatus.InZone, SessionStatus.Running, SessionStatus.Failed, SessionStatus.Frozen, SessionStatus.InZone })
            Assert.That(Tick(status), Is.True, status.ToString());
        Assert.That(Tick(SessionStatus.Offline), Is.False);
    }

    [Test]
    public void ThePlayerCanGrowItUntilTheNextRun()
    {
        Tick(SessionStatus.Running);
        Tick(SessionStatus.Frozen);
        state.Set(false);
        Assert.That(Tick(SessionStatus.Frozen), Is.False);
        Assert.That(Tick(SessionStatus.Running), Is.True);
        state.Set(false);
        Assert.That(Tick(SessionStatus.Running), Is.False);
    }

    [Test]
    public void OnlyShrinksByItselfWhenAsked()
    {
        Assert.That(Tick(SessionStatus.Running, auto: false), Is.False);
        state.Set(true);
        Assert.That(Tick(SessionStatus.Running, auto: false), Is.True);
    }

    [Test]
    public void OutsideTheSimItStaysFull()
    {
        state.Set(true);
        Assert.That(state.IsCompact, Is.False);
    }
}
