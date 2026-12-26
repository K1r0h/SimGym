using System;

namespace AnoMech.Windows.Menu;

// A window of the game's own kind. Main thread only; nothing here may throw: a problem ends up in Fault.
public interface INativeWindow
{
    // From Open until the game has freed the window, which is some frames after Close.
    bool Exists { get; }
    string? Fault { get; }
    void Open();
    void Close();
    void Refresh();
    void ClearFault();
}

public interface IClassicWindow
{
    bool IsOpen { get; set; }
}

// Native: this window may be a game-style one right now. GameStyle: the setting. CanOpen: the client is
// in a state to make a new window in.
public readonly record struct SettingsConditions(bool Native, bool GameStyle, bool CanOpen, bool LoggedIn);

// Shows one settings window game-style or the old way. A game-style one that fails is given up for the
// old one until the player turns the setting off and on again; the main menu is not touched.
public sealed class SettingsSwitch
{
    private readonly IClassicWindow classic;
    private readonly Func<SettingsConditions> read;
    private readonly Action<string> onFallback;

    private INativeWindow? native;
    private bool usesNative;
    private bool wanted;
    private bool broken;
    private bool stopped;
    private bool opened;
    private bool closing;

    public SettingsSwitch(IClassicWindow classic, Func<SettingsConditions> read, Action<string> onFallback)
    {
        this.classic = classic;
        this.read = read;
        this.onFallback = onFallback;
    }

    public void NativeLoaded(INativeWindow window) => native = window;

    public void Toggle()
    {
        PickWindow(read());
        if (!usesNative) classic.IsOpen = !classic.IsOpen;
        else wanted = !wanted;
    }

    public void Close()
    {
        wanted = false;
        classic.IsOpen = false;
    }

    // Before an unload: nothing opens or updates the window any more.
    public void Stop() => stopped = true;

    public void Tick()
    {
        if (stopped) return;
        var conditions = read();
        if (broken && !conditions.GameStyle && native is { Exists: false })
        {
            native.ClearFault();
            broken = false;
        }
        PickWindow(conditions);
        if (opened && !native!.Exists)
        {
            opened = false;
            // By the player, who then has to ask for it again.
            if (!closing) wanted = false;
            closing = false;
        }
        if (!conditions.LoggedIn) wanted = false;

        if (!usesNative || !wanted) CloseNative();
        else if (opened)
        {
            if (!closing) native!.Refresh();
        }
        else if (native != null && conditions.CanOpen)
        {
            native.Open();
            opened = native.Exists;
            if (!opened) Break(native.Fault ?? "the game made no window");
        }
        if (native?.Fault is { } fault) Break(fault);
    }

    public void Break(string reason)
    {
        if (broken) return;
        broken = true;
        onFallback(reason);
        CloseNative();
        PickWindow(read());
    }

    private void PickWindow(SettingsConditions conditions)
    {
        var useNative = conditions.Native && !broken;
        if (useNative == usesNative) return;
        usesNative = useNative;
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

    private void CloseNative()
    {
        if (!opened || closing || !native!.Exists) return;
        closing = true;
        native.Close();
    }
}
