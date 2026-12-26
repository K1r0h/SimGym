using AnoMech.Windows.Menu;

namespace AnoMech.Tests.Windows;

public class SettingsSwitchTests
{
    private FakeNativeMenu native = null!;
    private FakeClassicMenu classic = null!;
    private SettingsConditions conditions;
    private List<string> fallbacks = null!;
    private SettingsSwitch settings = null!;

    [SetUp]
    public void SetUp()
    {
        native = new FakeNativeMenu();
        classic = new FakeClassicMenu();
        conditions = new SettingsConditions(Native: true, GameStyle: true, CanOpen: true, LoggedIn: true);
        fallbacks = [];
        settings = new SettingsSwitch(classic, () => conditions, fallbacks.Add);
        settings.NativeLoaded(native);
        settings.Tick();
    }

    private void Toggle()
    {
        settings.Toggle();
        settings.Tick();
    }

    [Test]
    public void TheButtonOpensAndClosesIt()
    {
        Toggle();
        settings.Tick();
        Assert.That((native.Exists, native.Refreshes, classic.IsOpen), Is.EqualTo((true, 1, false)));
        Toggle();
        native.FinishClosing();
        settings.Tick();
        Assert.That((native.Closes, native.Opens), Is.EqualTo((1, 1)));
        Toggle();
        Assert.That(native.Opens, Is.EqualTo(2));
    }

    [Test]
    public void ClosedByThePlayerItStaysClosed()
    {
        Toggle();
        native.FinishClosing();
        for (var i = 0; i < 100; i++) settings.Tick();
        Assert.That((native.Opens, classic.IsOpen, fallbacks.Count), Is.EqualTo((1, false, 0)));
    }

    [Test]
    public void ReopenedWhileStillClosingItWaitsForTheOldWindowToGo()
    {
        Toggle();
        Toggle();
        Toggle();
        settings.Tick();
        Assert.That(native.Opens, Is.EqualTo(1));
        native.FinishClosing();
        settings.Tick();
        Assert.That(native.Opens, Is.EqualTo(2));
    }

    [Test]
    public void ItWaitsForAMomentItCanOpenIn()
    {
        conditions = conditions with { CanOpen = false };
        Toggle();
        Assert.That(native.Opens, Is.Zero);
        conditions = conditions with { CanOpen = true };
        settings.Tick();
        Assert.That(native.Opens, Is.EqualTo(1));
    }

    [Test]
    public void AFailingOneGivesWayToTheOldWindowForGood()
    {
        Toggle();
        native.Fault = "it threw";
        settings.Tick();
        Assert.That((native.Closes, classic.IsOpen), Is.EqualTo((1, true)));
        native.FinishClosing();
        for (var i = 0; i < 100; i++) settings.Tick();
        settings.Toggle();
        Assert.That(classic.IsOpen, Is.False);
        Toggle();
        Assert.That((native.Opens, classic.IsOpen), Is.EqualTo((1, true)));
        Assert.That(fallbacks, Is.EqualTo(new[] { "it threw" }));
    }

    [Test]
    public void OneThatNeverAppearsGivesWayToo()
    {
        native.OpensNothing = true;
        Toggle();
        settings.Tick();
        Assert.That((native.Opens, classic.IsOpen, fallbacks.Count), Is.EqualTo((1, true, 1)));
    }

    [Test]
    public void TurningTheSettingOffAndOnTriesAgain()
    {
        Toggle();
        settings.Break("a tick threw");
        native.FinishClosing();
        conditions = conditions with { Native = false, GameStyle = false };
        settings.Tick();
        Assert.That(classic.IsOpen, Is.True);
        conditions = conditions with { Native = true, GameStyle = true };
        settings.Tick();
        Assert.That((native.Opens, native.Exists, classic.IsOpen), Is.EqualTo((2, true, false)));
    }

    // The setting turned off, the main menu failed, or a scenario that only draws its own settings.
    [Test]
    public void AnOpenWindowSwapsWhenTheGameStyleOneIsNoLongerFor()
    {
        Toggle();
        conditions = conditions with { Native = false };
        settings.Tick();
        Assert.That((native.Closes, classic.IsOpen, fallbacks.Count), Is.EqualTo((1, true, 0)));
        native.FinishClosing();
        conditions = conditions with { Native = true };
        settings.Tick();
        Assert.That((native.Exists, classic.IsOpen), Is.EqualTo((true, false)));
    }

    [Test]
    public void LoggingOutOrLeavingClosesIt()
    {
        Toggle();
        conditions = conditions with { LoggedIn = false, CanOpen = false };
        settings.Tick();
        Assert.That(native.Closes, Is.EqualTo(1));
        native.FinishClosing();
        conditions = conditions with { LoggedIn = true, CanOpen = true };
        settings.Tick();
        Assert.That(native.Opens, Is.EqualTo(1));
        Toggle();
        settings.Close();
        settings.Tick();
        Assert.That(native.Closes, Is.EqualTo(2));
    }

    [Test]
    public void AfterStopNothingTouchesTheWindow()
    {
        Toggle();
        settings.Stop();
        settings.Toggle();
        settings.Tick();
        Assert.That((native.Closes, native.Refreshes), Is.EqualTo((0, 0)));
    }
}
