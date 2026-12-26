using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading.Tasks;
using AnoMech.Core;
using AnoMech.Windows.Menu;
using FFXIVClientStructs.FFXIV.Component.GUI;

namespace AnoMech.Windows.Native;

// Runs a game-style window from the framework tick: opens and closes it, carries out its clicks and
// keeps it up to date. Whatever goes wrong becomes Fault, which the window's switch answers.
internal abstract class NativeWindow(string name) : INativeWindow
{
    private static readonly TimeSpan SetupTimeout = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan RefreshInterval = TimeSpan.FromSeconds(0.1);

    private List<Action> clicks = [];
    private long openedAt;
    private long refreshedAt;

    protected abstract WindowAddon Addon { get; }

    public bool Exists => Addon.Exists;
    public WindowBounds? Bounds => Addon.Bounds;
    public string? Fault { get; private set; }

    public void ClearFault() => Fault = null;

    protected void Queue(Action click) => clicks.Add(click);

    public void Open() => Guarded("opening", () =>
    {
        BeforeOpen();
        if (!FitsScreen())
        {
            Fault = "the screen is smaller than the window";
            return;
        }
        clicks.Clear();
        openedAt = Stopwatch.GetTimestamp();
        refreshedAt = 0;
        Addon.Open();
    });

    public void Close() => Guarded("closing", Addon.Close);

    public void Refresh() => Guarded("updating", () =>
    {
        if (Addon.SetupError is { } error) throw error;
        if (!Addon.Ready)
        {
            if (Stopwatch.GetElapsedTime(openedAt) > SetupTimeout) Fault = "the game never set the window up";
            return;
        }
        if (clicks.Count == 0 && Stopwatch.GetElapsedTime(refreshedAt) < RefreshInterval) return;
        RunClicks();
        refreshedAt = Stopwatch.GetTimestamp();
        Update();
    });

    protected virtual void BeforeOpen() { }
    protected abstract void Update();

    // A start or leave that throws is not the window's fault, and doesn't cost the player the window.
    private void RunClicks()
    {
        var due = clicks;
        clicks = [];
        foreach (var click in due)
        {
            try { click(); }
            catch (Exception e) { DiagnosticLog.Warn($"[{name}] A click threw: {e}"); }
        }
    }

    // The library throws inside the game's own call when it clamps a window larger than the screen.
    private unsafe bool FitsScreen()
    {
        var screen = AtkStage.Instance()->ScreenSize;
        return screen.Width >= Addon.Size.X && screen.Height >= Addon.Size.Y;
    }

    private void Guarded(string what, Action action)
    {
        try
        {
            action();
        }
        catch (Exception e)
        {
            DiagnosticLog.Warn($"[{name}] {what} threw: {e}");
            Fault = $"{what} it threw {e.GetType().Name}: {e.Message}";
        }
    }

    // Off the main thread, like every wait on the game to free a window.
    public ValueTask DisposeAsync() => Addon.DisposeAsync();
}
