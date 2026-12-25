using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading.Tasks;
using AnoMech.Core;
using AnoMech.Windows.Menu;
using FFXIVClientStructs.FFXIV.Component.GUI;

namespace AnoMech.Windows.Native;

// Runs the game-style window from the framework tick: opens and closes it, carries out its clicks
// and keeps it up to date. Whatever goes wrong becomes Fault, which MenuSwitch answers.
internal sealed class NativeMenu : INativeMenu
{
    private static readonly TimeSpan SetupTimeout = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan RefreshInterval = TimeSpan.FromSeconds(0.1);

    private readonly MenuModel model;
    private readonly Func<MenuFacts> facts;
    private readonly Action shrink;
    private readonly NativeMenuAddon addon;
    private List<Action> clicks = [];
    private long openedAt;
    private long refreshedAt;

    public NativeMenu(MenuModel model, MenuActions actions, Func<MenuFacts> facts, Action shrink, string version)
    {
        this.model = model;
        this.facts = facts;
        this.shrink = shrink;
        addon = new NativeMenuAddon(model, actions, click => clicks.Add(click)) { InternalName = "AnoMechMenu", Title = "AnoMech", Subtitle = version };
    }

    public bool Exists => addon.Exists;
    public string? Fault { get; private set; }

    public void ClearFault() => Fault = null;
    public void ShrinkOnReopen() => shrink();

    public void Open() => Guarded("opening", () =>
    {
        if (!FitsScreen())
        {
            Fault = "the screen is smaller than the window";
            return;
        }
        clicks.Clear();
        openedAt = Stopwatch.GetTimestamp();
        refreshedAt = 0;
        addon.Open();
    });

    public void Close() => Guarded("closing", addon.Close);

    public void Refresh() => Guarded("updating", () =>
    {
        if (addon.SetupError is { } error) throw error;
        if (!addon.Ready)
        {
            if (Stopwatch.GetElapsedTime(openedAt) > SetupTimeout) Fault = "the game never set the window up";
            return;
        }
        if (clicks.Count == 0 && Stopwatch.GetElapsedTime(refreshedAt) < RefreshInterval) return;
        RunClicks();
        refreshedAt = Stopwatch.GetTimestamp();
        model.Reconcile(inSession: false, guest: false);
        var now = facts();
        addon.Show(MenuView.Of(model, now), now.InInstance);
    });

    // A start or leave that throws is not the window's fault, and doesn't cost the player the window.
    private void RunClicks()
    {
        var due = clicks;
        clicks = [];
        foreach (var click in due)
        {
            try { click(); }
            catch (Exception e) { DiagnosticLog.Warn($"[NativeMenu] A click threw: {e}"); }
        }
    }

    // The library throws inside the game's own call when it clamps a window larger than the screen.
    private static unsafe bool FitsScreen()
    {
        var screen = AtkStage.Instance()->ScreenSize;
        return screen.Width >= NativeMenuAddon.FullSize.X && screen.Height >= NativeMenuAddon.FullSize.Y;
    }

    private void Guarded(string what, Action action)
    {
        try
        {
            action();
        }
        catch (Exception e)
        {
            DiagnosticLog.Warn($"[NativeMenu] {what} threw: {e}");
            Fault = $"{what} it threw {e.GetType().Name}: {e.Message}";
        }
    }

    // Off the main thread, like every wait on the game to free a window.
    public ValueTask DisposeAsync() => addon.DisposeAsync();
}
