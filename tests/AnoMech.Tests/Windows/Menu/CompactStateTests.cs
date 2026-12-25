using AnoMech.Core.Game;
using AnoMech.Windows.Menu;

namespace AnoMech.Tests.Windows;

public class CompactStateTests
{
    private readonly CompactState state = new();

    private bool Tick(SessionStatus status, bool auto = true)
    {
        state.Tick(status >= SessionStatus.Running, status, auto);
        return state.IsCompact;
    }

    [SetUp]
    public void SetUp() => Tick(SessionStatus.Offline);

    [Test]
    public void ShrinksForTheRunAndGrowsWhenItFreezes()
    {
        Assert.That(Tick(SessionStatus.InZone), Is.False);
        Assert.That(Tick(SessionStatus.Running), Is.True);
        Assert.That(Tick(SessionStatus.Failed), Is.True);
        Assert.That(Tick(SessionStatus.Frozen), Is.False);
    }

    [Test]
    public void OnlyShrinksByItselfWhenAsked()
    {
        Assert.That(Tick(SessionStatus.Running, auto: false), Is.False);
        state.Set(true);
        Assert.That(Tick(SessionStatus.Running, auto: false), Is.True);
        Assert.That(Tick(SessionStatus.InZone, auto: false), Is.False);
    }

    [Test]
    public void ThePlayersChoiceHoldsAfterTheRunIsOver()
    {
        Tick(SessionStatus.Running);
        Tick(SessionStatus.Succeeded);
        state.Set(true);
        Assert.That(Tick(SessionStatus.Succeeded), Is.True);
    }

    [Test]
    public void WithNoRunItStaysFull()
    {
        state.Set(true);
        Assert.That(state.IsCompact, Is.False);
    }
}
