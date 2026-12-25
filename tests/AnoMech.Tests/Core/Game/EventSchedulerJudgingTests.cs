using AnoMech.Core.Game;

namespace AnoMech.Tests;

public class EventSchedulerJudgingTests
{
    private EventScheduler events = null!;

    [SetUp]
    public void SetUp() => events = new EventScheduler();

    [Test]
    public void OnlyWhatMayJudgePositionsIsListed()
    {
        events.Add(1f, () => { });
        events.Add(Judging.None, 2f, () => { });
        events.Add(Judging.Shown, 2.5f, () => { });
        events.Add(Judging.Hit, 3f, () => { });
        Assert.That(events.Judgings, Is.EqualTo(new[] { (1f, Judging.Unknown), (3f, Judging.Hit) }));
    }

    [Test]
    public void ALineThatHitOnceIsAHitFromThenOn()
    {
        for (var beat = 1; beat <= 2; beat++)
            events.Add(beat, events.NoteHit);
        events.Tick(1f);
        Assert.That(events.Judgings, Is.EqualTo(new[] { (2f, Judging.Hit) }));
    }

    [Test]
    public void LastHitBeforeSkipsLaterOnesAndOtherEntries()
    {
        events.Add(Judging.Hit, 1f, () => { });
        events.Add(2f, () => { });
        events.Add(Judging.Hit, 4f, () => { });
        Assert.That(events.LastHitBefore(3f), Is.EqualTo(1f));
    }

    [Test]
    public void OnlyWhatThePartyCanSeeIsNews()
    {
        events.Add(Judging.Shown, 1f, () => { });
        events.Add(Judging.None, 2f, () => { });
        events.Add(Judging.Order, 3f, () => { });
        events.Tick(4f);
        Assert.That(events.LastNews, Is.EqualTo(1f));
    }
}
