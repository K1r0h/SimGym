using AnoMech.Windows.Menu;

namespace AnoMech.Tests.Windows;

public class MenuSwitchTests
{
    private FakeNativeMenu native = null!;
    private FakeClassicMenu classic = null!;
    private MenuConditions conditions;
    private List<string> fallbacks = null!;
    private MenuSwitch menu = null!;
    private double now;

    [SetUp]
    public void SetUp()
    {
        native = new FakeNativeMenu();
        classic = new FakeClassicMenu();
        conditions = new MenuConditions(GameStyle: true, CanOpen: true, LoggedIn: true, InInstance: false, InSession: false);
        fallbacks = [];
        now = 100;
        menu = new MenuSwitch(classic, () => conditions, fallbacks.Add);
    }

    private void Tick(double seconds = 0.02)
    {
        now += seconds;
        menu.Tick(now);
    }

    private void OpenNative()
    {
        menu.NativeLoaded(native);
        menu.Open();
        Tick();
        Assert.That(native.Exists, Is.True);
    }

    [Test]
    public void OpenedWhileLoadingItShowsOnceLoadedAndNeverFlashesTheOldOne()
    {
        menu.Open();
        Tick();
        Assert.That(classic.IsOpen, Is.False);
        menu.NativeLoaded(native);
        Tick();
        Tick();
        Assert.Multiple(() =>
        {
            Assert.That(native.Opens, Is.EqualTo(1));
            Assert.That(native.Refreshes, Is.EqualTo(1));
            Assert.That(classic.IsOpen, Is.False);
        });
    }

    [Test]
    public void NeverLoadingFallsBack()
    {
        menu.Open();
        Tick();
        Tick(11);
        Assert.Multiple(() =>
        {
            Assert.That(classic.IsOpen, Is.True);
            Assert.That(fallbacks, Has.Count.EqualTo(1));
        });
    }

    [Test]
    public void WithTheSettingOffOnlyTheOldOneShows()
    {
        conditions = conditions with { GameStyle = false };
        menu = new MenuSwitch(classic, () => conditions, fallbacks.Add);
        menu.NativeLoaded(native);
        menu.Open();
        Tick(60);
        Assert.Multiple(() =>
        {
            Assert.That(classic.IsOpen, Is.True);
            Assert.That(native.Opens, Is.Zero);
            Assert.That(fallbacks, Is.Empty);
        });
        menu.Toggle();
        Assert.That(classic.IsOpen, Is.False);
    }

    [Test]
    public void TheSettingSwapsTheOpenWindow()
    {
        OpenNative();
        conditions = conditions with { GameStyle = false };
        Tick();
        Assert.That((native.Closes, classic.IsOpen), Is.EqualTo((1, true)));
        native.FinishClosing();
        Tick();
        conditions = conditions with { GameStyle = true };
        Tick();
        Assert.That((native.Exists, classic.IsOpen), Is.EqualTo((true, false)));
    }

    [Test]
    public void ItWaitsForAMomentItCanOpenIn()
    {
        conditions = conditions with { CanOpen = false };
        menu.NativeLoaded(native);
        menu.Open();
        Tick();
        Assert.That(native.Opens, Is.Zero);
        conditions = conditions with { CanOpen = true };
        Tick();
        Assert.That(native.Opens, Is.EqualTo(1));
    }

    [Test]
    public void ReopenedWhileStillClosingItWaitsForTheOldWindowToGo()
    {
        OpenNative();
        menu.Toggle();
        Tick();
        menu.Toggle();
        Tick();
        Assert.That((native.Opens, native.Closes, native.Refreshes), Is.EqualTo((1, 1, 0)));
        native.FinishClosing();
        Tick();
        Assert.That(native.Opens, Is.EqualTo(2));
    }

    [Test]
    public void ClosedByThePlayerItStaysClosed()
    {
        OpenNative();
        Tick(5);
        native.FinishClosing();
        Tick();
        Tick(5);
        Assert.That(native.Opens, Is.EqualTo(1));
        menu.Toggle();
        Tick();
        Assert.That(native.Opens, Is.EqualTo(2));
    }

    [Test]
    public void DuringAStayItComesBackSmallAfterAMoment()
    {
        conditions = conditions with { InInstance = true };
        OpenNative();
        Tick(5);
        native.FinishClosing();
        Tick();
        Assert.That((native.Exists, native.Shrinks), Is.EqualTo((false, 1)));
        Tick(1.1);
        Assert.That(native.Exists, Is.True);
    }

    [Test]
    public void AStayOpensItUnasked()
    {
        menu.NativeLoaded(native);
        Tick();
        Assert.That(native.Exists, Is.False);
        conditions = conditions with { InInstance = true };
        Tick();
        Assert.That(native.Exists, Is.True);
    }

    [Test]
    public void KeptFromStayingOpenItGivesUp()
    {
        conditions = conditions with { InInstance = true };
        menu.NativeLoaded(native);
        for (var i = 0; i < 3; i++)
        {
            Tick(1.1);
            Assert.That(native.Exists, Is.True);
            native.FinishClosing();
            Tick();
        }
        Assert.Multiple(() =>
        {
            Assert.That(fallbacks, Has.Count.EqualTo(1));
            Assert.That(menu.UsesNative, Is.False);
        });
    }

    [Test]
    public void AProblemWhileUpdatingClosesItAndOpensTheOldOne()
    {
        OpenNative();
        native.Fault = "updating it threw";
        Tick();
        Assert.Multiple(() =>
        {
            Assert.That(native.Closes, Is.EqualTo(1));
            Assert.That(classic.IsOpen, Is.True);
            Assert.That(fallbacks, Is.EqualTo(new[] { "updating it threw" }));
        });
        native.FinishClosing();
        Tick(60);
        Assert.That(native.Opens, Is.EqualTo(1));
    }

    [Test]
    public void AProblemWhileOpeningDoesTheSame()
    {
        native.FaultOnOpen = "opening it threw";
        menu.NativeLoaded(native);
        menu.Open();
        Tick();
        Assert.That((native.Closes, classic.IsOpen, fallbacks.Count), Is.EqualTo((1, true, 1)));
    }

    [Test]
    public void NoWindowMadeFallsBackWithoutClosingOne()
    {
        native.OpensNothing = true;
        menu.NativeLoaded(native);
        menu.Open();
        Tick();
        Assert.That((native.Closes, classic.IsOpen, fallbacks.Count), Is.EqualTo((0, true, 1)));
    }

    [Test]
    public void TurningTheSettingOffAndOnTriesAgain()
    {
        OpenNative();
        native.Fault = "x";
        Tick();
        native.FinishClosing();
        conditions = conditions with { GameStyle = false };
        Tick();
        conditions = conditions with { GameStyle = true };
        Tick();
        Assert.That((native.Exists, native.Opens, classic.IsOpen), Is.EqualTo((true, 2, false)));
    }

    [Test]
    public void MultiplayerUsesTheOldOneAndHandsBack()
    {
        OpenNative();
        classic.ShowingMultiplayerSetup = true;
        classic.IsOpen = true;
        Tick();
        Assert.That((native.Closes, menu.UsesNative), Is.EqualTo((1, false)));
        native.FinishClosing();
        classic.ShowingMultiplayerSetup = false;
        conditions = conditions with { InSession = true };
        Tick();
        Assert.That((native.Exists, classic.IsOpen), Is.EqualTo((false, true)));
        conditions = conditions with { InSession = false };
        Tick();
        Assert.That((native.Exists, classic.IsOpen), Is.EqualTo((true, false)));
    }

    [Test]
    public void ClosingTheMultiplayerSetupGivesTheGameStyleOneBack()
    {
        menu.NativeLoaded(native);
        classic.ShowingMultiplayerSetup = true;
        classic.IsOpen = true;
        Tick();
        classic.IsOpen = false;
        Tick();
        Assert.That((menu.UsesNative, native.Exists), Is.EqualTo((true, false)));
    }

    [Test]
    public void TheOldOneOnRequestLastsUntilItIsClosed()
    {
        OpenNative();
        menu.ShowClassic();
        Tick();
        native.FinishClosing();
        Tick();
        Assert.That((native.Exists, classic.IsOpen), Is.EqualTo((false, true)));
        classic.IsOpen = false;
        Tick();
        menu.Open();
        Tick();
        Assert.That((native.Exists, classic.IsOpen), Is.EqualTo((true, false)));
    }

    [Test]
    public void LoggingOutClosesIt()
    {
        OpenNative();
        conditions = conditions with { LoggedIn = false, CanOpen = false };
        Tick();
        Assert.That(native.Closes, Is.EqualTo(1));
    }

    [Test]
    public void LeavingTheInnClosesIt()
    {
        OpenNative();
        menu.Close();
        Tick();
        Assert.That(native.Closes, Is.EqualTo(1));
    }

    [Test]
    public void AfterStopNothingTouchesTheWindow()
    {
        OpenNative();
        menu.Stop();
        menu.Close();
        Tick();
        native.FinishClosing();
        conditions = conditions with { InInstance = true };
        Tick(5);
        Assert.That((native.Opens, native.Closes, native.Refreshes), Is.EqualTo((1, 0, 0)));
    }
}
