using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using AnoMech.BugReport;
using AnoMech.Core;
using AnoMech.Core.Game;
using AnoMech.Core.Native.Implementations;
using AnoMech.Core.Native.Implementations.Interop;
using AnoMech.Core.Native.Implementations.Pointers;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Multiplayer;
using AnoMech.Windows;
using AnoMech.Windows.Menu;
using AnoMech.Windows.Native;
using Dalamud.Game.ClientState.Conditions;
using Dalamud.Game.Command;
using Dalamud.Game.DutyState;
using Dalamud.Interface.Windowing;
using Dalamud.IoC;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;
using Dalamud.Utility;
using KamiToolKit;
using Lumina.Excel.Sheets;
using CSFramework = FFXIVClientStructs.FFXIV.Client.System.Framework.Framework;

namespace AnoMech;

public sealed class Plugin : IAsyncDalamudPlugin
{
    [PluginService] internal static IDalamudPluginInterface PluginInterface { get; private set; } = null!;
    [PluginService] internal static ITextureProvider TextureProvider { get; private set; } = null!;
    [PluginService] internal static ICommandManager CommandManager { get; private set; } = null!;
    [PluginService] internal static IClientState ClientState { get; private set; } = null!;
    [PluginService] internal static IPlayerState PlayerState { get; private set; } = null!;
    [PluginService] internal static IObjectTable ObjectTable { get; private set; } = null!;
    [PluginService] internal static IPartyList PartyList { get; private set; } = null!;
    [PluginService] internal static ITargetManager TargetManager { get; private set; } = null!;
    [PluginService] internal static IDataManager DataManager { get; private set; } = null!;
    [PluginService] internal static IFramework Framework { get; private set; } = null!;
    [PluginService] internal static IAddonLifecycle AddonLifecycle { get; private set; } = null!;
    [PluginService] internal static IGameGui GameGui { get; private set; } = null!;
    [PluginService] internal static ISigScanner SigScanner { get; private set; } = null!;
    [PluginService] internal static IGameInteropProvider GameInterop { get; private set; } = null!;
    [PluginService] internal static IChatGui ChatGui { get; private set; } = null!;
    [PluginService] internal static IToastGui ToastGui { get; private set; } = null!;
    [PluginService] internal static IPluginLog Log { get; private set; } = null!;
    [PluginService] internal static IDutyState DutyState { get; private set; } = null!;
    [PluginService] internal static ICondition Condition { get; private set; } = null!;
    [PluginService] internal static IGameConfig GameConfig { get; private set; } = null!;

    private const string CommandName = "/simgym";
    private bool commandsRegistered;

    internal static Configuration Config { get; private set; } = null!;
    internal static Game Game { get; private set; } = null!;
    internal static PracticeLoop Practice { get; private set; } = null!;
    internal static MultiplayerManager Multiplayer { get; private set; } = null!;
    internal RunController Runs { get; private set; } = null!;

    private readonly WindowSystem windowSystem = new("SimGym");

    // Plugin-lifetime singletons, static like the PluginServices above so sim code reaches them
    // without a Plugin reference.
    internal static LogManager LogManager { get; private set; } = null!;
    private ConfigWindow ConfigWindow { get; init; }
    private MainWindow MainWindow { get; init; }
    private ScenarioSettingsWindow ScenarioSettingsWindow { get; init; }
    private MenuModel MenuModel { get; init; }
    internal MenuSwitch Menu { get; private set; } = null!;
    private readonly CompactState compactMenu = new();
    // Each may fail and fall back on its own, without the main menu.
    private SettingsSwitch PluginSettingsMenu { get; init; }
    private SettingsSwitch ScenarioSettingsMenu { get; init; }
    private SettingsSwitch ReportMenu { get; init; }
    private PluginSettings Settings { get; init; }
    private ReportSource ReportSource { get; init; }
    private ReportForm ReportForm { get; init; }
    private ScenarioSettingsPanel ScenarioSettings { get; init; }
    private readonly List<NativeWindow> nativeWindows = [];
    private bool nativeUiStarted;
    private FailureBanner? FailureBanner { get; init; }
#if DEBUG
    private DamageDebugWindow DamageDebugWindow { get; init; }
#endif

    private OpcodeUpdater? opcodeUpdater;

    public Plugin()
    {
        // First, so every subsequent construction step's own logging is captured from the start.
        DiagnosticLog.Initialize();
        try
        {
            Config = PluginInterface.GetPluginConfig() as Configuration ?? new Configuration();

            LogManager = new LogManager();
            if (Config.EnableEventLogging) LogManager.Open();

            GameNatives.Install();
            opcodeUpdater = new OpcodeUpdater();
            Game = new Game();
            Practice = new PracticeLoop(Game) { AutoDisableAutoRestart = Config.AutoDisableAutoRestart };
            Multiplayer = new MultiplayerManager();
            Runs = new RunController(Game, Multiplayer);
            if (Config.EnableUserActions) Natives.UserActions.Enable();
            Settings = new PluginSettings(Config, Config.Save, SettingEffects());
            ConfigWindow = new ConfigWindow(Settings);
            MenuModel = new MenuModel(Game.Catalog, Config, Config.Save);
            MenuModel.Restore();
            MainWindow = new MainWindow(this, MenuModel);
            ScenarioSettingsWindow = new ScenarioSettingsWindow(MainWindow);
            Menu = new MenuSwitch(MainWindow, ReadMenuConditions, OnNativeMenuFailed);
            ScenarioSettings = new ScenarioSettingsPanel(MenuModel);
            PluginSettingsMenu = new SettingsSwitch(ConfigWindow, () => ReadSettingsConditions(offered: true), reason => OnNativeSettingsFailed("plugin settings", reason));
            ScenarioSettingsMenu = new SettingsSwitch(ScenarioSettingsWindow, () => ReadSettingsConditions(ScenarioSettings.Offered),
                reason => OnNativeSettingsFailed("scenario settings", reason));
            ReportSource = new ReportSource(Game);
            ReportForm = new ReportForm(new(PluginBuildInfo.Version, ReportSource.Capture, () => ReportSource.Moment, ReportSender.For(ReportMailbox.Address, PluginBuildInfo.Version) is { } sender ? sender.Send : null,
                () => Util.OpenLink(ReportMailbox.IssuesPage), DiagnosticLog.OpenFolder, () => Stopwatch.GetElapsedTime(0).TotalSeconds));
            var reportWindow = new ReportWindow(ReportForm);
            ReportMenu = new SettingsSwitch(reportWindow, () => ReadSettingsConditions(offered: true), reason => OnNativeSettingsFailed("bug report form", reason));

            windowSystem.AddWindow(ConfigWindow);
            windowSystem.AddWindow(reportWindow);
            windowSystem.AddWindow(MainWindow);
            windowSystem.AddWindow(ScenarioSettingsWindow);
            windowSystem.AddWindow(MainWindow.ScenarioPanel);
            windowSystem.AddWindow(MainWindow.PartyPanel);
            FailureBanner = new FailureBanner();
            windowSystem.AddWindow(FailureBanner);
            windowSystem.AddWindow(new RaiseWindow());
#if DEBUG
            DamageDebugWindow = new DamageDebugWindow(this);
            windowSystem.AddWindow(DamageDebugWindow);
#endif

            if (Config.OpenSimMenuOnInn && ZoneControl.IsInInn())
                Menu.Open();

            CommandManager.AddHandler(CommandName, new CommandInfo(OnCommand)
            {
                HelpMessage = "Open SimGym. Subcommands: config, start, pause, reset, leave"
            });
            commandsRegistered = true;

            PluginInterface.UiBuilder.Draw += windowSystem.Draw;
            Framework.Update += OnFrameworkUpdate;

            PluginInterface.UiBuilder.OpenConfigUi += ToggleConfigUi;
            PluginInterface.UiBuilder.OpenMainUi += ToggleMainUi;
            ClientState.TerritoryChanged += OnTerritoryChanged;
            ClientState.Logout += OnLogout;
            DutyState.DutyStarted += OnDutyStarted;
            DutyState.DutyWiped += OnDutyWiped;
            DutyState.DutyCompleted += OnDutyCompleted;

            // Initialize Pointers
            EventObjectManagerPointers.Initialize();
            GameMainPointers.Initialize();
            ModelContainerPointers.Initialize();
            PacketDispatcherPointers.Initialize();
            ResolvedStringPointers.Initialize();
            TerritoryResidentPointers.Initialize();

            Log.Information($"===A cool log message from {PluginInterface.Manifest.Name}===");
            // The diagnostic log's own header is written before any hook exists, so it alone
            // doesn't prove a load succeeded.
            DiagnosticLog.Info("[Plugin] constructed OK -- all hooks and pointers initialized.");
        }
        catch (Exception)
        {
            // Dalamud never disposes an instance whose constructor threw; the log writer's open
            // handle would then block every later load from rotating the active log.
            Log.Warning("[Plugin] Load failed during construction -- tearing down partial state.");
            try
            {
                Dispose();
            }
            catch (Exception teardown)
            {
                Log.Warning($"[Plugin] Partial teardown after failed load threw: {teardown.Message}");
            }
            throw;
        }
    }

    // The menu still works without the game-style window, so nothing here may fail the load.
    public async Task LoadAsync(CancellationToken cancellationToken)
    {
        try
        {
            nativeUiStarted = true;
            // The library turns this plugin's log up to Verbose, and logs every node it makes there.
            var logLevel = Log.MinimumLogLevel;
            await KamiToolKitLibrary.InitializeAsync(PluginInterface, "SimGym");
            Log.MinimumLogLevel = logLevel;
            var menu = new NativeMenu(MenuModel, NativeMenuActions(), ReadMenuFacts, () => compactMenu.Set(true));
            nativeWindows.Add(menu);
            await Framework.Run(() =>
            {
                Menu.NativeLoaded(menu);
                LoadSettings(ScenarioSettingsMenu, "SimGymScenarioSettings", ScenarioSettings.View, menu);
                LoadSettings(PluginSettingsMenu, "SimGymSettings", Settings.View, menu);
                LoadSettings(ReportMenu, "SimGymBugReport", ReportForm.View, menu);
            }, cancellationToken);
        }
        catch (Exception e)
        {
            DiagnosticLog.Warn($"[NativeMenu] Loading threw: {e}");
            if (!cancellationToken.IsCancellationRequested)
                await Framework.Run(() => Menu.Break($"loading it threw {e.GetType().Name}: {e.Message}"));
        }
    }

    private MenuConditions ReadMenuConditions()
    {
        var inInstance = Game.World.Map.IsInInstance;
        // Dalamud constructs the plugin on another thread, where the player can't be read.
        var canOpen = ThreadSafety.IsMainThread && ClientState.IsLoggedIn && ObjectTable.LocalPlayer != null
            && !Condition[ConditionFlag.BetweenAreas] && !Condition[ConditionFlag.BetweenAreas51]
            && (!inInstance || Natives.Zone.IsReady(mapEffects: false));
        return new(Config.GameStyleMenu, canOpen, ClientState.IsLoggedIn, inInstance, Multiplayer.InSession);
    }

    private void LoadSettings(SettingsSwitch settings, string name, Func<PanelView> view, NativeWindow menu)
    {
        try
        {
            var window = new NativePanel(name, view, menu, () => nativeWindows.Where(window => window != menu));
            nativeWindows.Add(window);
            settings.NativeLoaded(window);
        }
        catch (Exception e)
        {
            DiagnosticLog.Warn($"[NativeMenu] Loading {name} threw: {e}");
            settings.Break($"loading it threw {e.GetType().Name}");
        }
    }

    private SettingsConditions ReadSettingsConditions(bool offered)
    {
        var menu = ReadMenuConditions();
        return new(menu is { GameStyle: true, InSession: false } && !Menu.NativeBroken && offered, menu.GameStyle, menu.CanOpen, menu.LoggedIn);
    }

    private PluginSettingEffects SettingEffects() => new(
        StopRestartOnFailure: on => Practice.AutoDisableAutoRestart = on,
        ResolveActions: on =>
        {
            if (on) Natives.UserActions.Enable();
            else Natives.UserActions.Disable();
        },
        LogEvents: on =>
        {
            if (on) LogManager.Open();
            else LogManager.Close();
        },
        OpenLogs: LogManager.OpenLogsFolder,
        ReportBug: ReportBug,
        OpenBugReports: DiagnosticLog.OpenFolder,
        OldMenu: () => Menu.ShowClassic());

    private MenuFacts ReadMenuFacts() => new()
    {
        Status = Game.Status,
        InInstance = Game.World.Map.IsInInstance,
        InInn = ZoneControl.IsInInn(),
        ActiveScenario = Game.ActiveScenario,
        LastRun = Game.LastRun is { } run ? (run.Status, run.Ended, run.Scenario, run.Issues, run.Checks) : null,
        StartRefusal = Runs.StartRefusal(MenuModel.Selection, MenuModel.SoloSelected),
        Waiting = Runs.StartWaitingOn != null,
        GodMode = Game.GodMode,
        AutoRestart = Practice.AutoRestart,
        AutoDisableAutoRestart = Practice.AutoDisableAutoRestart,
        Streak = Practice.Streak,
        Compact = compactMenu.IsCompact,
        PullsIn = Game.PullsIn,
        CanPause = Game.LastRun is { CanHold: true },
        Held = Game.Held,
        ResumesIn = Game.LastRun?.ResumesIn,
        WasPaused = Game.LastRun is { WasHeld: true },
    };

    private MenuActions NativeMenuActions() => new(
        Start: () => Runs.Start(MenuModel.Selection, MenuModel.SoloSelected),
        Stop: () =>
        {
            if (RunSummary.IsLive(Game.Status)) Runs.Reset();
            else Runs.Leave();
        },
        Pause: Game.TogglePause,
        GodMode: on => Game.GodMode = on,
        AutoRestart: on => Practice.AutoRestart = on,
        Waymark: SelectWaymark,
        Settings: ToggleConfigUi,
        ScenarioSettings: ScenarioSettingsMenu.Toggle,
        ReportBug: ReportBug,
        Compact: compactMenu.Set);

    // Re-places the markers at once while a scenario is loaded.
    private void SelectWaymark(int preset)
    {
        if (MenuModel.Scenario is not { Phase.Zone.WaymarkPresets: var presets } || preset >= presets.Count) return;
        MenuModel.SelectWaymark(preset);
        if (Game.World.Map.IsInInstance) Game.World.PlaceWaymarks(presets[preset].Markers);
    }

    private static void OnNativeMenuFailed(string reason)
    {
        DiagnosticLog.Warn($"[NativeMenu] Using the old menu: {reason}.");
        ChatGui.Print("The game-style menu had a problem, so the old one is used. Details are in the log.", "SimGym");
    }

    private static void OnNativeSettingsFailed(string which, string reason)
    {
        DiagnosticLog.Warn($"[NativeMenu] Using the old {which}: {reason}.");
        ChatGui.Print($"The game-style {which} had a problem, so the old window is used. Details are in the log.", "SimGym");
    }

    // Dalamud keeps this plugin's services and hooks until this completes, so an unload during a
    // stay leaves it as the Leave button does and frames tick on until the guarded lift is done.
    public async ValueTask DisposeAsync()
    {
        // First, while the frames that free the window still run as usual, and before any await can
        // move this onto the main thread, where waiting for them would hang the game.
        await CloseNativeMenu();
        await StopReport();
        var since = Stopwatch.GetTimestamp();
        try
        {
            while (!await Framework.RunOnFrameworkThread(() => DisposeOnceOutOfStay(since)))
                await Framework.DelayTicks(1);
        }
        catch (OperationCanceledException)
        {
            // The game began closing mid-wait.
            await Framework.RunOnFrameworkThread(Dispose);
        }
    }

    // None of our code may still run once this plugin is gone. A stopped send ends at once.
    private async Task StopReport()
    {
        try { await ReportForm.Stop().WaitAsync(TimeSpan.FromSeconds(5)); }
        catch (Exception e) when (e is OperationCanceledException) { }
        catch (Exception e) { Log.Warning($"[Plugin] Stopping the bug report threw {e.GetType().Name}."); }
    }

    // The game holds pointers into this plugin until the window and its nodes are gone, so the
    // unload waits for that however long it takes.
    private async Task CloseNativeMenu()
    {
        if (!nativeUiStarted) return;
        nativeUiStarted = false;
        Menu.Stop();
        PluginSettingsMenu.Stop();
        ScenarioSettingsMenu.Stop();
        ReportMenu.Stop();
        try
        {
            if (ThreadSafety.IsMainThread)
            {
                KamiToolKitLibrary.Dispose();
                return;
            }
            try
            {
                // All at once, each whatever becomes of the others.
                await Task.WhenAll(nativeWindows.Select(window => window.DisposeAsync().AsTask()));
            }
            finally
            {
                // Its hook has to go whatever became of the window.
                await KamiToolKitLibrary.DisposeAsync();
            }
        }
        catch (Exception e)
        {
            Log.Warning($"[NativeMenu] Closing it for the unload threw: {e}");
        }
    }

    // Leaving and the check share one callback, so no tick can start another stay in between.
    // The lift dies by itself well inside the timeout when it can't verify the inn.
    private bool DisposeOnceOutOfStay(long since)
    {
        if (ZoneControl.Current is { } zone && !Framework.IsFrameworkUnloading
            && Stopwatch.GetElapsedTime(since) < UnloadLiftTimeout)
        {
            if (zone.IsActive)
            {
                Log.Information("[Plugin] Unloaded during a stay -- leaving it before teardown.");
                Teardown.Run("unload leave", () => Game?.LeaveNow());
                Teardown.Run("unload zone revert", zone.Revert);
            }
            if (zone.GuardArmed) return false;
        }
        Dispose();
        return true;
    }

    private static readonly TimeSpan UnloadLiftTimeout = TimeSpan.FromSeconds(10);

    // Null-tolerant throughout: the constructor's failure path calls this on a half-built
    // instance, where anything past the throwing step was never assigned.
    private void Dispose()
    {
        try
        {
            DisposeSubsystems();
        }
        finally
        {
            // Dalamud disposes this plugin's hooks once Dispose returns or throws, so a run must be
            // stopped or lifted by then even when a step above threw. A no-op after a clean Game.Dispose.
            Teardown.Run("zone control dispose", () => ZoneControl.Current?.Dispose());
        }

        // Last, so it captures every other subsystem's teardown logging before the DLL unloads.
        Teardown.Run("diagnostic log shutdown", DiagnosticLog.Shutdown);
    }

    private void DisposeSubsystems()
    {
        Teardown.Run("unsubscribe draw", () => PluginInterface.UiBuilder.Draw -= windowSystem.Draw);
        Teardown.Run("unsubscribe framework update", () => Framework.Update -= OnFrameworkUpdate);
        Teardown.Run("unsubscribe open config ui", () => PluginInterface.UiBuilder.OpenConfigUi -= ToggleConfigUi);
        Teardown.Run("unsubscribe open main ui", () => PluginInterface.UiBuilder.OpenMainUi -= ToggleMainUi);
        Teardown.Run("unsubscribe territory changed", () => ClientState.TerritoryChanged -= OnTerritoryChanged);
        Teardown.Run("unsubscribe logout", () => ClientState.Logout -= OnLogout);
        Teardown.Run("unsubscribe duty started", () => DutyState.DutyStarted -= OnDutyStarted);
        Teardown.Run("unsubscribe duty wiped", () => DutyState.DutyWiped -= OnDutyWiped);
        Teardown.Run("unsubscribe duty completed", () => DutyState.DutyCompleted -= OnDutyCompleted);

        Teardown.Run("remove windows", windowSystem.RemoveAllWindows);

        Teardown.Run("report form stop", () => ReportForm?.Stop());
        Teardown.Run("report source dispose", () => ReportSource?.Dispose());
        Teardown.Run("timeline debug shutdown", TimelineDebug.Shutdown);
        Teardown.Run("multiplayer dispose", () => Multiplayer?.Dispose());
        Teardown.Run("game dispose", () => Game?.Dispose());
        Teardown.Run("natives dispose", Natives.Dispose);
        Teardown.Run("opcode updater dispose", () => opcodeUpdater?.Dispose());
        Teardown.Run("log manager dispose", () => LogManager?.Dispose());
        Teardown.Run("config window dispose", () => ConfigWindow?.Dispose());
        Teardown.Run("main window dispose", () => MainWindow?.Dispose());
        Teardown.Run("failure banner dispose", () => FailureBanner?.Dispose());
#if DEBUG
        Teardown.Run("damage debug window dispose", () => DamageDebugWindow?.Dispose());
#endif

        if (commandsRegistered)
        {
            Teardown.Run("remove command", () => CommandManager.RemoveHandler(CommandName));
        }
    }

    private unsafe void OnFrameworkUpdate(IFramework framework)
    {
        // FrameDeltaTime, not framework.UpdateDelta: UpdateDelta is wall-clock
        // truncated to whole ms, so summing it drifts. FrameDeltaTime is the
        // full-precision delta the game ticks its own animations with.
        var fw = CSFramework.Instance();
        if (fw == null) return;
        // First: the zone guard must run when Game.Tick is paused or throwing.
        Natives.Tick(fw->FrameDeltaTime);
        // Both ticks reach code driven by whatever a relay sent; neither may take the frame
        // pump down.
        try { Runs.Tick(); }
        catch (Exception e) { DiagnosticLog.Warn($"[Plugin] Runs.Tick threw: {e}"); }
        try { Game.Tick(fw->FrameDeltaTime); }
        catch (Exception e) { DiagnosticLog.Warn($"[Plugin] Game.Tick threw: {e}"); }
#if DEBUG
        try { DamageDebugWindow.Instance?.Tick(fw->FrameDeltaTime); }
        catch (Exception e) { DiagnosticLog.Warn($"[Plugin] DamageDebugWindow.Tick threw: {e}"); }
#endif
        try
        {
            // Every frame, not just while the settings are drawn: peers read what the host has
            // selected whether or not its window is open.
            if (Multiplayer.SessionCode != null)
            {
                Multiplayer.PublishSelectedScenario(MenuModel.Scenario);
                Multiplayer.PublishScenarioSettings(MenuModel.Scenario);
            }
            Multiplayer.Tick(fw->FrameDeltaTime);
        }
        catch (Exception e) { DiagnosticLog.Warn($"[Plugin] Multiplayer.Tick threw: {e}"); }
        // Last: the window shows this frame's outcome, and its clicks run outside the game's own
        // handling of them.
        try
        {
            compactMenu.Tick(Game.World.Map.IsInInstance, Game.Status, Config.SmallMenuInSim);
            Menu.Tick(Stopwatch.GetElapsedTime(0).TotalSeconds);
        }
        catch (Exception e)
        {
            DiagnosticLog.Warn($"[NativeMenu] The menu's tick threw: {e}");
            Menu.Break($"its tick threw {e.GetType().Name}");
        }
        TickSettings(PluginSettingsMenu);
        TickSettings(ScenarioSettingsMenu);
        TickSettings(ReportMenu);
        ReportForm.Tick();
    }

    private static void TickSettings(SettingsSwitch settings)
    {
        try { settings.Tick(); }
        catch (Exception e)
        {
            DiagnosticLog.Warn($"[NativeMenu] A settings window's tick threw: {e}");
            settings.Break($"its tick threw {e.GetType().Name}");
        }
    }

    private void OnTerritoryChanged(uint territory)
    {
        ZoneControl.NoteTerritoryChanged(territory);
        var row = DataManager.GetExcelSheet<TerritoryType>()?.GetRowOrDefault(territory);
        var isInn = row?.TerritoryIntendedUse.RowId == 2; // TerritoryIntendedUse.Inn
        if (!isInn)
        {
            var name = row?.PlaceName.ValueNullable?.Name.ExtractText() ?? string.Empty;
            LogManager.LogEnterInstance(territory, name);
        }

        if (!isInn)
        {
            Menu.Close();
            // The sim's own arenas are no reason to: they can be used during a run.
            if (!Game.World.Map.IsInInstance)
            {
                PluginSettingsMenu.Close();
                ScenarioSettingsMenu.Close();
                ReportMenu.Close();
            }
            return;
        }
        if (Config.OpenSimMenuOnInn)
            Menu.Open();
    }

    private void OnLogout(int type, int code) => ZoneControl.NoteLogout(type, code);

    private void OnDutyStarted(IDutyStateEventArgs args)
        => LogManager.LogCombatStart(args.TerritoryType.RowId);

    private void OnDutyWiped(IDutyStateEventArgs args)
        => LogManager.LogCombatEnd(args.TerritoryType.RowId, wipe: true);

    private void OnDutyCompleted(IDutyStateEventArgs args)
        => LogManager.LogCombatEnd(args.TerritoryType.RowId, wipe: false);

    private void OnCommand(string command, string args)
    {
        switch (args.Trim())
        {
            case "config":
                ToggleConfigUi();
                break;
            case "start":
                Runs.Start(MenuModel.Selection, solo: false);
                break;
            case "start solo":
                Runs.Start(MenuModel.Selection, solo: true);
                break;
            case "pause":
                Game.TogglePause();
                break;
            case "reset":
                Runs.Reset();
                break;
            case "leave":
                Runs.Leave();
                break;
            case "circles":
                ChatGui.Print(AnoMech.Core.UserActions.GroundCircles.Show());
                break;
            case "glow":
                ChatGui.Print(GlowTest.Play());
                break;
            case "oops":
                RaiseDrill.BotFails = !RaiseDrill.BotFails;
                ChatGui.Print(RaiseDrill.BotFails
                    ? "[SimGym] Damage Down test on: a bot messes up early in FRU P1, then walks into the wall. From the next start."
                    : "[SimGym] Damage Down test off.");
                break;
            case "drill":
                RaiseDrill.Armed = !RaiseDrill.Armed;
                ChatGui.Print(RaiseDrill.Armed
                    ? "[SimGym] Raise test on: in FRU P1 Utopian Sky is lightning and a bot walks into you. From the next start."
                    : "[SimGym] Raise test off.");
                break;
            default:
                Menu.Toggle();
                break;
        }
    }

    public void ToggleConfigUi() => PluginSettingsMenu.Toggle();
    public void ToggleMainUi() => Menu.Toggle();

    public void ReportBug()
    {
        ReportForm.Open();
        ReportMenu.Toggle();
    }

    // For the multiplayer server, which only the old window has.
    public void OpenSettings()
    {
        ConfigWindow.IsOpen = true;
        ConfigWindow.BringToFront();
    }
}
