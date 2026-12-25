using System;

namespace AnoMech.Windows.Menu;

// The game-style window. Main thread only; nothing here may throw: a problem ends up in Fault.
public interface INativeMenu
{
    // From Open until the game has freed the window, which is some frames after Close.
    bool Exists { get; }
    string? Fault { get; }
    void Open();
    void Close();
    void Refresh();
    // The player closed it during a stay, where it comes back.
    void ShrinkOnReopen();
    void ClearFault();
}

public interface IClassicMenu
{
    bool IsOpen { get; set; }
    bool ShowingMultiplayerSetup { get; }
    void CloseMultiplayerSetup();
}

// GameStyle: the setting. CanOpen: the client is in a state to make a new window in.
public readonly record struct MenuConditions(bool GameStyle, bool CanOpen, bool LoggedIn, bool InInstance, bool InSession);

// Shows the main menu in the game-style window or the classic one. Multiplayer only exists in the
// classic one, and so does everything after the game-style one failed.
public sealed class MenuSwitch
{
    private const double LoadTimeout = 10;
    // Between a window closing by itself during a stay and the next one.
    private const double ReopenDelay = 1;
    private const double ShortLived = 0.5;
    private const int MaxShortLived = 3;

    private enum NativeState { Loading, Ready, Broken }

    private readonly IClassicMenu classic;
    private readonly Func<MenuConditions> read;
    private readonly Action<string> onFallback;

    private INativeMenu? native;
    private NativeState state;
    private double? loadingSince;
    private bool wanted;
    private bool classicAsked;
    private bool stopped;

    private bool opened;
    private bool closing;
    private double openedAt;
    private double reopenAt;
    private int shortLived;

    // onFallback: told why the game-style window was given up.
    public MenuSwitch(IClassicMenu classic, Func<MenuConditions> read, Action<string> onFallback)
    {
        this.classic = classic;
        this.read = read;
        this.onFallback = onFallback;
        UsesNative = read().GameStyle;
    }

    public bool UsesNative { get; private set; }

    public void NativeLoaded(INativeMenu menu)
    {
        native = menu;
        if (state == NativeState.Loading) state = NativeState.Ready;
    }

    public void Open()
    {
        if (UsesNative) wanted = true;
        else classic.IsOpen = true;
    }

    public void Close()
    {
        wanted = false;
        classic.IsOpen = false;
    }

    public void Toggle()
    {
        if (UsesNative) wanted = !wanted;
        else classic.IsOpen = !classic.IsOpen;
    }

    // Until the player closes it again.
    public void ShowClassic()
    {
        classicAsked = true;
        classic.IsOpen = true;
    }

    // Before an unload: nothing opens or updates the window any more.
    public void Stop() => stopped = true;

    public void Tick(double now)
    {
        if (stopped) return;
        var conditions = read();
        if (state == NativeState.Loading && conditions.GameStyle && now - (loadingSince ??= now) > LoadTimeout) Break("it did not finish loading", conditions);
        // Turning the setting off and on again is another try.
        if (state == NativeState.Broken && !conditions.GameStyle && native is { Exists: false })
        {
            native.ClearFault();
            shortLived = 0;
            state = NativeState.Ready;
        }

        PickWindow(conditions);
        NoteGone(now, conditions);
        if (UsesNative && state == NativeState.Ready) TickNative(now, conditions);
        else CloseNative();
    }

    // The window threw somewhere outside its own guards.
    public void Break(string reason) => Break(reason, read());

    private void Break(string reason, MenuConditions conditions)
    {
        if (state == NativeState.Broken) return;
        state = NativeState.Broken;
        onFallback(reason);
        CloseNative();
        PickWindow(conditions);
    }

    private void PickWindow(MenuConditions conditions)
    {
        var eligible = conditions.GameStyle && state != NativeState.Broken;
        if (!classic.IsOpen)
        {
            classicAsked = false;
            // Closed instead of backed out of: left up, it would keep the game-style window away.
            if (eligible && classic.ShowingMultiplayerSetup) classic.CloseMultiplayerSetup();
        }

        var useNative = eligible && !conditions.InSession && !classicAsked && !classic.ShowingMultiplayerSetup;
        if (useNative == UsesNative) return;
        UsesNative = useNative;
        if (useNative)
        {
            wanted = classic.IsOpen;
            classic.IsOpen = false;
        }
        else
        {
            classic.IsOpen |= wanted;
            wanted = false;
        }
    }

    private void NoteGone(double now, MenuConditions conditions)
    {
        if (!opened || native!.Exists) return;
        opened = false;
        if (closing)
        {
            closing = false;
            return;
        }
        wanted = false;
        reopenAt = now + ReopenDelay;
        shortLived = now - openedAt < ShortLived ? shortLived + 1 : 0;
        if (conditions.InInstance) native.ShrinkOnReopen();
        if (shortLived >= MaxShortLived) Break("the game keeps closing it", conditions);
    }

    private void TickNative(double now, MenuConditions conditions)
    {
        // A stay's way out has to stay in reach.
        if (conditions.InInstance) wanted = true;
        else if (!conditions.LoggedIn) wanted = false;

        if (!wanted) CloseNative();
        else if (!opened)
        {
            if (!conditions.CanOpen || now < reopenAt) return;
            native!.Open();
            opened = native.Exists;
            openedAt = now;
            if (!opened) Break(native.Fault ?? "the game made no window", conditions);
        }
        else if (!closing) native!.Refresh();

        if (native!.Fault is { } fault) Break(fault, conditions);
    }

    private void CloseNative()
    {
        if (!opened || closing || !native!.Exists) return;
        closing = true;
        native.Close();
    }
}
