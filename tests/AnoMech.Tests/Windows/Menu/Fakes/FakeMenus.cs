using AnoMech.Windows.Menu;

namespace AnoMech.Tests.Windows;

// Frees its window one FinishClosing after Close, as the game does some frames later.
internal sealed class FakeNativeMenu : INativeMenu
{
    public bool Exists { get; set; }
    public string? Fault { get; set; }
    public bool OpensNothing { get; set; }
    public string? FaultOnOpen { get; set; }
    public int Opens { get; private set; }
    public int Closes { get; private set; }
    public int Refreshes { get; private set; }
    public int Shrinks { get; private set; }

    public void Open()
    {
        Assert.That(Exists, Is.False, "opened twice");
        Opens++;
        Exists = !OpensNothing;
        Fault = FaultOnOpen;
    }

    public void Close()
    {
        Assert.That(Exists, Is.True, "closed twice");
        Closes++;
    }

    public void FinishClosing() => Exists = false;
    public void Refresh() => Refreshes++;
    public void ShrinkOnReopen() => Shrinks++;
    public void ClearFault() => Fault = null;
}

internal sealed class FakeClassicMenu : IClassicMenu
{
    public bool IsOpen { get; set; }
    public bool ShowingMultiplayerSetup { get; set; }
    public void CloseMultiplayerSetup() => ShowingMultiplayerSetup = false;
}
