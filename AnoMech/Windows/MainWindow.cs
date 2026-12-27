using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Numerics;
using System.Reflection;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Components;
using Dalamud.Interface.Utility;
using Dalamud.Interface.Windowing;
using AnoMech.Core.Map;
using AnoMech.Core;
using AnoMech.Core.Game.Ai;
using AnoMech.Core.Game.Party;
using SessionStatus = AnoMech.Core.Game.SessionStatus;
using PracticeLoop = AnoMech.Core.Game.PracticeLoop;
using AnoMech.Core.SimObjects;
using AnoMech.Scenarios;
using AnoMech.Windows.Menu;
using static AnoMech.Core.Game.Game;
using AnoMech.Core.Native.Implementations;

namespace AnoMech.Windows;

public unsafe class MainWindow : Window, IDisposable, IClassicMenu
{
    private const float ScenarioButtonExtraPadding = 6f;
    private const float SetupDropdownWidth = 180f;

    internal static readonly Vector4 StartColor = new(0.18f, 0.40f, 0.24f, 0.92f);
    internal static readonly Vector4 StopColor = new(0.45f, 0.14f, 0.16f, 0.92f);
    private static readonly Vector4 StopRunColor = new(0.30f, 0.30f, 0.33f, 0.92f);
    private static readonly Vector4 RunningColor = new(0.35f, 0.85f, 0.45f, 1f);
    private static readonly Vector4 MistakeColor = new(1f, 0.65f, 0.25f, 1f);
    private static readonly Vector4 FailedColor = new(1f, 0.38f, 0.35f, 1f);
    // Fixed rather than theme-derived: Dalamud's default ButtonActive is red, which reads as
    // "stop"/error next to the semantic Start/Stop buttons.
    private static readonly Vector4 SelectionColor = new(0.30f, 0.55f, 0.85f, 1f);
    private static readonly Vector4 SelectionHoveredColor = new(0.28f, 0.50f, 0.78f, 0.92f);
    private static readonly Vector4 SelectionActiveColor = new(0.22f, 0.42f, 0.68f, 1f);
    private static readonly Vector4 HoverColor = new(0.24f, 0.39f, 0.60f, 0.88f);

    private readonly Plugin plugin;
    private readonly TitleBarButton autoCollapseButton;
    private readonly MenuModel model;
    internal ScenarioPanelWindow ScenarioPanel { get; }
    internal PartyPanelWindow PartyPanel { get; }
    private readonly MultiplayerUi multiplayerUi;
    internal Vector2 ScenarioPanelAnchor { get; private set; }
    internal Vector2 RightPanelAnchor { get; private set; }
    internal float ScenarioPanelHeight { get; private set; }
    internal bool IsActuallyCollapsed { get; private set; }
    private float _windowChromeHeight;

#if DEBUG
    private string _seedText = "";
#endif

#if DEBUG
    private readonly DebugMenu debugMenu;
#endif

    // The title bar still shows while the window is collapsed for the run.
    private static string Title(bool failed) => $"SimGym{(failed ? " — Failed" : "")}###SimGymMain";

    public MainWindow(Plugin plugin, MenuModel model)
        : base(Title(failed: false))
    {
        var uiScale = ImGuiHelpers.GlobalScale;
        SizeConstraints = new WindowSizeConstraints
        {
            MinimumSize = new Vector2(220, 80) * uiScale,
            MaximumSize = new Vector2(float.MaxValue, float.MaxValue)
        };
        Flags |= ImGuiWindowFlags.AlwaysAutoResize;

        this.plugin = plugin;
        this.model = model;
        ScenarioPanel = new ScenarioPanelWindow(this);
        PartyPanel = new PartyPanelWindow(this, Plugin.Multiplayer);
        multiplayerUi = new MultiplayerUi(plugin);
        IsOpen = false;

        autoCollapseButton = new TitleBarButton
        {
            Icon = FontAwesomeIcon.CompressAlt,
            IconOffset = new Vector2(1f, 1f),
            Priority = 2,
            Click = _ =>
            {
                Plugin.Config.AutoCollapseWhileRunning = !Plugin.Config.AutoCollapseWhileRunning;
                Plugin.Config.Save();
            },
            ShowTooltip = () => ImGui.SetTooltip(
                $"Auto-collapse while running: {(Plugin.Config.AutoCollapseWhileRunning ? "On" : "Off")}"),
        };
        TitleBarButtons.Add(autoCollapseButton);

        // Small gear opens the settings window (same toggle as /anomech config).
        TitleBarButtons.Add(new TitleBarButton
        {
            Icon = FontAwesomeIcon.Cog,
            IconOffset = new Vector2(2f, 1f) * uiScale,
            Priority = 0,
            Click = _ => plugin.ToggleConfigUi(),
            ShowTooltip = () => ImGui.SetTooltip("Settings"),
        });
        TitleBarButtons.Add(new TitleBarButton
        {
            Icon = FontAwesomeIcon.Bug,
            IconOffset = new Vector2(2f, 1f) * uiScale,
            Priority = 1,
            Click = _ => plugin.ReportBug(),
            ShowTooltip = () => ImGui.SetTooltip("Report a bug"),
        });
#if DEBUG
        debugMenu = new DebugMenu(plugin);
#endif
    }

    public void Dispose()
    {
#if DEBUG
        debugMenu.Dispose();
#endif
    }

    private bool _wasInInstance;
    private bool _wasScenarioActive;
    private SessionStatus _lastStatus;
    private bool _clearCollapsedRequest;

    // In a session the run counts from the start handshake, before Game has one.
    private bool RunActive => Plugin.Multiplayer.SessionCode != null ? Plugin.Multiplayer.IsRunning : Plugin.Game.Status >= SessionStatus.Running;

    private bool InSession => Plugin.Multiplayer.InSession;
    private bool IsGuest => Plugin.Multiplayer.SessionCode != null && !Plugin.Multiplayer.IsHost;

    // The whole window becomes the multiplayer setup screen until a session starts.
    private bool _showMultiplayerSetup;
    public bool ShowingMultiplayerSetup => _showMultiplayerSetup && !InSession;
    private bool _wasInSession;

    public void CloseMultiplayerSetup() => _showMultiplayerSetup = false;

    // For the window that shows them on their own.
    internal void DrawScenarioSettings()
    {
        if (model.Scenario is not { } scenario) ImGui.TextDisabled("Select a scenario");
        else if (InSession) multiplayerUi.DrawScenarioSettings(scenario);
        else
        {
            scenario.DrawSettings();
            scenario.DrawMultiplayerSettings();
        }
    }

    // A session that ended on someone else's terms reopens the setup screen, where its reason
    // is shown; leaving on our own returns to the scenario view.
    private void TrackSessionEnd()
    {
        var inSession = InSession;
        if (inSession) _showMultiplayerSetup = false;
        else if (_wasInSession && Plugin.Multiplayer.SessionEndReason != null) _showMultiplayerSetup = true;
        _wasInSession = inSession;
    }

    // A guest runs whatever the host picked, so its window shows that scenario.
    private void FollowHostScenario()
    {
        if (!IsGuest || Plugin.Multiplayer.TryResolveScenario() is not { } hostScenario) return;
        if (model.Scenario != hostScenario) model.Select(hostScenario, persist: false);
    }

    // The window is collapsible while a scenario runs, and expands again when the run ends.
    // Outside a run, fake-zone sessions keep it expanded so the next action is visible.
    public override void PreOpenCheck()
    {
        TrackSessionEnd();
        FollowHostScenario();
        if (_clearCollapsedRequest)
        {
            Collapsed = null;
            CollapsedCondition = ImGuiCond.None;
            _clearCollapsedRequest = false;
        }

        var scenarioActive = RunActive;
        var status = Plugin.Game.Status;
        WindowName = Title(Plugin.Game.LastRun is { } lastRun && RunSummary.IsFailed(lastRun.Status));
        if (scenarioActive && !_wasScenarioActive)
        {
            if (Plugin.Config.AutoCollapseWhileRunning)
                RequestCollapsed(true);
        }
        // Not on a failure the run plays on from: expanding mid-fight gets in the way.
        if (status >= SessionStatus.Frozen && status != _lastStatus)
        {
            RequestCollapsed(false);
        }
        else if (!scenarioActive && _wasScenarioActive)
        {
            RequestCollapsed(false);
        }

        var inInstance = Plugin.Game.World.Map.IsInInstance;
        if (inInstance)
        {
            if (!plugin.Menu.UsesNative) IsOpen = true;
            ShowCloseButton = false;
            RespectCloseHotkey = false;
            if (scenarioActive)
                Flags &= ~ImGuiWindowFlags.NoCollapse;
            else
                Flags |= ImGuiWindowFlags.NoCollapse;
            if (!_wasInInstance)
            {
                ScenarioPanel.Close();
                if (!scenarioActive)
                    RequestCollapsed(false);
            }
        }
        else
        {
            ShowCloseButton = true;
            RespectCloseHotkey = true;
            Flags &= ~ImGuiWindowFlags.NoCollapse;
            if (_wasInInstance)
                CollapsedCondition = ImGuiCond.FirstUseEver;
        }

        _wasScenarioActive = scenarioActive;
        _lastStatus = status;
        _wasInInstance = inInstance;
    }

    private void RequestCollapsed(bool collapsed)
    {
        Collapsed = collapsed;
        CollapsedCondition = ImGuiCond.Always;
        _clearCollapsedRequest = true;
    }

    public override void PreDraw()
    {
        autoCollapseButton.IconColor = Plugin.Config.AutoCollapseWhileRunning
            ? StyleColor(ImGuiCol.Text)
            : StyleColor(ImGuiCol.TextDisabled);

        var uiScale = ImGuiHelpers.GlobalScale;
        var minimumHeight = 80f;
        if (ScenarioPanel.RequestedOpen && ScenarioPanel.NaturalHeight > 0f)
            minimumHeight = Math.Max(minimumHeight, (_windowChromeHeight + ScenarioPanel.NaturalHeight) / uiScale);
        SizeConstraints = new WindowSizeConstraints
        {
            MinimumSize = new Vector2(220f, minimumHeight),
            MaximumSize = new Vector2(float.MaxValue, float.MaxValue)
        };
    }

    public override void PostDraw()
    {
        var window = ImGuiP.FindWindowByName(WindowName);
        IsActuallyCollapsed = !window.IsNull && window.Collapsed;
    }

    public override void Draw()
    {
        var windowPos = ImGui.GetWindowPos();
        var contentTop = windowPos.Y + ImGui.GetFrameHeight();
        ScenarioPanelAnchor = new Vector2(windowPos.X, contentTop);
        _windowChromeHeight = contentTop - windowPos.Y;
        ScenarioPanelHeight = windowPos.Y + ImGui.GetWindowSize().Y - contentTop;
        RightPanelAnchor = new Vector2(windowPos.X + ImGui.GetWindowSize().X, contentTop);
        if (ShowingMultiplayerSetup)
            multiplayerUi.DrawSetupScreen(() => _showMultiplayerSetup = false);
        else
            DrawMainContent();
    }

    // Size the left panel to the widest scenario label so names never clip as scenarios are added.
    internal float ScenarioPanelWindowWidth()
    {
        var style = ImGui.GetStyle();
        var widest = 0f;
        foreach (var zone in Plugin.Game.Catalog.ListedZones)
        {
            widest = Math.Max(widest, ImGui.CalcTextSize(zone.Name).X + style.IndentSpacing);
            var menu = Plugin.Game.Catalog.MenuOf(zone);
            foreach (var entry in menu.Flat)
                widest = Math.Max(widest, ImGui.CalcTextSize(entry.Label).X + style.IndentSpacing
                    + (entry.Scenario is ScenarioChain ? CheckpointWidth + style.ItemSpacing.X : 0f));
            foreach (var entry in menu.Phases.SelectMany(phase => phase.Mechanics))
                widest = Math.Max(widest, ImGui.CalcTextSize(entry.Label).X + style.IndentSpacing * 3);
        }
        var measured = widest
            + style.FramePadding.X * 2
            + style.CellPadding.X * 2
            + style.ScrollbarSize
            + ScenarioButtonExtraPadding * 2 * ImGuiHelpers.GlobalScale;
        var contentWidth = Math.Max(180f * ImGuiHelpers.GlobalScale, measured);
        return contentWidth + style.WindowPadding.X * 2;
    }

    internal void DrawScenariosPanel()
    {
        // Switching scenarios inside a loaded zone skips the zone reload, so another zone's
        // scenario would run on the wrong territory.
        var lockedZone = Plugin.Game.World.Map.IsInInstance ? model.Scenario?.Phase.Zone : null;
        ImGui.TextUnformatted(lockedZone?.Name ?? "Scenarios");
        ImGui.Separator();

        if (lockedZone != null)
        {
            var right = ImGui.GetCursorScreenPos().X + ImGui.GetContentRegionAvail().X;
            DrawZoneScenarios(lockedZone, right);
            return;
        }
        foreach (var zone in Plugin.Game.Catalog.ListedZones)
        {
            var shouldOpen = model.OpenZone == zone;
            ImGui.SetNextItemOpen(shouldOpen, ImGuiCond.Always);
            var containsSelection = ZoneContains(zone, model.Scenario);
            var headerColor = BlendColor(
                StyleColor(ImGuiCol.WindowBg),
                StyleColor(ImGuiCol.Header),
                0.72f);
            ImGui.PushStyleColor(ImGuiCol.Header,
                containsSelection ? BlendColor(headerColor, SelectionColor, 0.58f) : headerColor);
            ImGui.PushStyleColor(ImGuiCol.HeaderHovered, containsSelection ? SelectionHoveredColor : HoverColor);
            ImGui.PushStyleColor(ImGuiCol.HeaderActive, SelectionActiveColor);
            var open = ImGui.CollapsingHeader($"{zone.Name}###scenario-zone-{zone.GetType().FullName}");
            ImGui.PopStyleColor(3);
            if (containsSelection) DrawSelectionAccent();
            var sectionRight = ImGui.GetItemRectMax().X;
            if (open != shouldOpen) model.OpenZone = open ? zone : null;
            if (!open) continue;
            ImGui.Indent();
            DrawZoneScenarios(zone, sectionRight);
            ImGui.Unindent();
        }
    }

    private void DrawZoneScenarios(IZone zone, float sectionRight)
    {
        var buttonPadding = ImGui.GetStyle().FramePadding;
        buttonPadding.X += ScenarioButtonExtraPadding * ImGuiHelpers.GlobalScale;
        ImGui.PushStyleVar(ImGuiStyleVar.FramePadding, buttonPadding);
        ImGui.PushStyleVar(ImGuiStyleVar.ButtonTextAlign, new Vector2(0f, 0.5f));
        var menu = Plugin.Game.Catalog.MenuOf(zone);
        foreach (var entry in menu.Flat) DrawScenarioEntry(entry, sectionRight);
        foreach (var phase in menu.Phases)
        {
            if (phase.Full is { } full) DrawScenarioEntry(full, sectionRight);
            else
            {
                ImGui.AlignTextToFramePadding();
                ImGui.TextUnformatted(phase.Title);
            }
            DrawMechanicFolder(phase, sectionRight);
        }
        ImGui.PopStyleVar(2);
    }

    // A closed folder still shows the selected mechanic, so what Start would run is never hidden.
    private void DrawMechanicFolder(PhaseMenu phase, float sectionRight)
    {
        if (phase.Mechanics.Count == 0) return;
        ImGui.Indent();
        var wasOpen = model.IsFolderOpen(phase.Key);
        ImGui.SetNextItemOpen(wasOpen, ImGuiCond.Always);
        var open = ImGui.TreeNodeEx($"Mechanics ({phase.Mechanics.Count})###mechanics-{phase.Key}",
            ImGuiTreeNodeFlags.SpanAvailWidth | ImGuiTreeNodeFlags.NoTreePushOnOpen);
        if (open != wasOpen) model.SetFolderOpen(phase.Key, open);
        ImGui.Indent();
        foreach (var entry in phase.Mechanics)
            if (open || entry.Scenario == model.Scenario) DrawScenarioEntry(entry, sectionRight);
        ImGui.Unindent();
        ImGui.Unindent();
    }

    private static float CheckpointWidth => 110f * ImGuiHelpers.GlobalScale;

    private void DrawScenarioEntry(MenuEntry entry, float sectionRight)
    {
        var scenario = entry.Scenario;
        var chain = scenario as ScenarioChain;
        var guest = IsGuest;
        var selected = model.Scenario == scenario;
        var mpUnsupported = InSession && !scenario.SupportsMultiplayer;
        if (selected) PushSelectedScenarioStyle();
        else PushScenarioHoverStyle();
        // Zone-qualified: two zones can hold same-named scenarios (UMAD and UCOB
        // both have a P5 "Exaflares"), and a shared ImGui id makes the second
        // button unclickable.
        ImGui.PushID(scenario.FullName());
        var buttonWidth = sectionRight - ImGui.GetCursorScreenPos().X;
        if (chain != null) buttonWidth -= CheckpointWidth + ImGui.GetStyle().ItemSpacing.X;
        ImGui.BeginDisabled(mpUnsupported || guest);
        var clicked = ImGui.Button(entry.Label, new Vector2(buttonWidth, 0));
        ImGui.EndDisabled();
        if ((mpUnsupported || guest) && ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
            ImGui.SetTooltip(guest ? "The host picks the scenario." : "This scenario doesn't support multiplayer.");
        if (selected)
        {
            DrawSelectionAccent();
            ImGui.PopStyleColor(3);
        }
        else
        {
            ImGui.PopStyleColor(2);
        }
        if (chain != null)
        {
            ImGui.SameLine();
            ImGui.BeginDisabled(mpUnsupported || guest);
            clicked |= DrawCheckpoint(chain);
            ImGui.EndDisabled();
        }
        ImGui.PopID();
        if (clicked) model.Select(scenario);
    }

    // True when one was picked, which selects the chain too: Start would otherwise run something else.
    private static bool DrawCheckpoint(ScenarioChain chain)
    {
        var names = chain.Checkpoints.ToArray();
        var checkpoint = chain.Checkpoint;
        ImGui.SetNextItemWidth(CheckpointWidth);
        var picked = ImGui.Combo("##checkpoint", ref checkpoint, names, names.Length);
        if (picked) chain.Checkpoint = checkpoint;
        if (ImGui.IsItemHovered()) ImGui.SetTooltip("Start from this phase, on every restart too.");
        return picked;
    }

    private const string MpDisabledReason = "Disabled in a multiplayer session.";

    private void DrawMainContent()
    {
        var inSession = InSession;
        if (model.Scenario == null)
        {
            DrawScenarioPanelToggle();
            ImGui.SameLine();
            ImGui.TextDisabled("Select a scenario");
            if (inSession) DrawSession();
            else DrawMultiplayerButton();
            return;
        }

        var game = Plugin.Game;
        var mpGuest = IsGuest;
        model.Reconcile(inSession, mpGuest);
#if DEBUG
        if (inSession) game.EventTimeScale = 1f;
#endif

        DrawScenarioHeader(game);
        if (inSession) DrawSession();
        DrawPrimaryActions(game, inSession);
        if (!inSession) DrawSoloOption(game);
        DrawLocationHint();
        DrawRunOptions(game, Plugin.Practice, inSession);

        ImGui.Spacing();
        DrawSections(model.Scenario, inSession, mpGuest);
    }

#if DEBUG
    private void DrawSeedControl()
    {
        ImGui.SetNextItemWidth(120f * ImGuiHelpers.GlobalScale);
        ImGui.InputTextWithHint("Seed##run-seed", "random", ref _seedText, 16, ImGuiInputTextFlags.CharsDecimal);
        if (_seedText.Length > 0)
        {
            ImGui.SameLine();
            if (ImGui.SmallButton("Clear##run-seed")) _seedText = "";
        }

        model.Seed = null;
        if (int.TryParse(_seedText.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var seed)) model.Seed = seed;

        // The world keeps its last run's Rng until the next start reseeds it.
        var lastText = Plugin.Game.World.Rng.Seed.ToString(CultureInfo.InvariantCulture);
        ImGui.TextUnformatted($"Last seed: {lastText}");
        ImGui.SameLine();
        if (ImGui.SmallButton("Reuse##last-seed")) _seedText = lastText;
        ImGui.SameLine();
        if (ImGui.SmallButton("Copy##last-seed")) ImGui.SetClipboardText(lastText);
        ImGui.Separator();
    }

    // In a session MultiplayerManager owns DebugBotControl.Enabled per run, so route through its
    // sticky toggle (as the Party panel does); solo nothing else writes the flag.
    private void DrawBotControlsPlayer(bool inSession)
    {
        var mp = Plugin.Multiplayer;
        if (inSession)
        {
            var botControlled = mp.DebugBotControlled;
            ImGui.BeginDisabled(mp.Session.Started);
            if (ImGui.Checkbox("Bot controls player##bot-controls-player", ref botControlled))
                mp.SetDebugBotControlled(botControlled);
            ImGui.EndDisabled();
        }
        else
        {
            var enabled = DebugBotControl.Enabled;
            if (ImGui.Checkbox("Bot controls player##bot-controls-player", ref enabled))
                DebugBotControl.Enabled = enabled;
        }
        if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
            ImGui.SetTooltip(inSession
                ? "Your seat is driven by the strat's AI. Locked once the fight starts."
                : "Your character is driven by the strat's AI, like a bot in your role.");
        ImGui.Separator();
    }
#endif

    private void DrawSections(IScenario scenario, bool inSession, bool mpGuest)
    {
        // In a session the seat comes from the Party panel, so Setup can be left with nothing.
        var hasSetup = !inSession || model.HasStratChoice || model.HasWaymarkChoice;
        if (hasSetup)
        {
            if (ImGui.TreeNodeEx("Setup###scenario-setup-v3",
                    ImGuiTreeNodeFlags.DefaultOpen | ImGuiTreeNodeFlags.FramePadding))
            {
                if (SettingsGrid.Begin("##scenario-setup-grid"))
                {
                    if (!inSession) DrawRoleSelector();
                    DrawStratSelector(mpGuest);
                    DrawWaymarkSelector();
                    SettingsGrid.End();
                }
                ImGui.TreePop();
            }
            ImGui.Spacing();
        }

        if (ImGui.TreeNodeEx("Scenario settings###scenario-config-v3",
                ImGuiTreeNodeFlags.FramePadding))
        {
            DrawScenarioSettings();
            ImGui.TreePop();
        }

#if DEBUG
        ImGui.Spacing();
        if (ImGui.TreeNodeEx("Debug###debug-v3",
                ImGuiTreeNodeFlags.FramePadding))
        {
            DrawSeedControl();
            DrawBotControlsPlayer(inSession);
            ImGui.BeginDisabled(inSession);
            ImGui.BeginGroup();
            debugMenu.DrawSpeedControl();
            ImGui.EndGroup();
            ImGui.EndDisabled();
            if (inSession && ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
                ImGui.SetTooltip(MpDisabledReason);
            debugMenu.DrawDebugContent();
            ImGui.TreePop();
        }
#endif
    }

    private void DrawScenarioHeader(AnoMech.Core.Game.Game game)
    {
        var uiScale = ImGuiHelpers.GlobalScale;
        var contentStart = ImGui.GetCursorScreenPos();
        var scenario = model.Scenario!;

        DrawScenarioPanelToggle();
        ImGui.SameLine();
        ImGui.TextDisabled($"{scenario.Phase.Zone.Name} —");
        ImGui.SameLine(0f, 4f * uiScale);
        ImGui.TextUnformatted(scenario.DisplayName());
        DrawRunStatus(game);

        var dividerColor = StyleColor(ImGuiCol.TextDisabled);
        dividerColor.W *= 0.35f;
        var dividerY = contentStart.Y + ImGui.GetFrameHeight();
        ImGui.GetWindowDrawList().AddLine(
            new Vector2(ImGui.GetWindowPos().X, dividerY),
            new Vector2(ImGui.GetWindowPos().X + ImGui.GetWindowSize().X, dividerY),
            ImGui.GetColorU32(dividerColor),
            1f * uiScale);
        ImGui.SetCursorScreenPos(new Vector2(
            contentStart.X,
            dividerY + ImGui.GetStyle().ItemSpacing.Y));
    }

    // Left-aligned after the name: a right-aligned widget isn't always given the room to draw.
    private void DrawRunStatus(AnoMech.Core.Game.Game game)
    {
        var (label, color) = RunStatus(game);
        ImGui.SameLine(0f, 8f * ImGuiHelpers.GlobalScale);
        ImGui.TextColored(color, $"· {label}");
        if (game.LastRun is not { } run || run.Issues.Count + run.Checks.Count == 0 || !ImGui.IsItemHovered()) return;
        ImGui.BeginTooltip();
        foreach (var note in MenuView.RunNotes(run.Issues, run.Checks)) ImGui.TextUnformatted(note);
        ImGui.EndTooltip();
    }

    private (string Label, Vector4 Color) RunStatus(AnoMech.Core.Game.Game game)
    {
        var (label, tone) = RunSummary.Of(game.LastRun?.Status, game.LastRun?.Ended ?? false, game.LastRun?.Scenario == model.Scenario, RunActive);
        return (label, tone switch
        {
            RunTone.Good => RunningColor,
            RunTone.Mistake => MistakeColor,
            RunTone.Failed => FailedColor,
            _ => StyleColor(ImGuiCol.TextDisabled),
        });
    }

    private void DrawScenarioPanelToggle()
    {
        if (DrawQuietIconButton(
                "scenario-panel-toggle",
                FontAwesomeIcon.Columns,
                active: ScenarioPanel.RequestedOpen))
            ScenarioPanel.ToggleRequested();
    }

    private static bool DrawQuietIconButton(string id, FontAwesomeIcon icon, bool active = false)
    {
        var button = StyleColor(ImGuiCol.Button);
        if (active)
        {
            var activeColor = StyleColor(ImGuiCol.ButtonActive);
            button = BlendColor(button, activeColor, 0.72f);
            button.W = MathF.Max(button.W, activeColor.W * 0.9f);
        }
        else
        {
            button.W *= 0.42f;
        }
        var hovered = StyleColor(ImGuiCol.ButtonHovered);
        if (active)
            hovered = BlendColor(hovered, StyleColor(ImGuiCol.ButtonActive), 0.55f);
        else
            hovered.W *= 0.78f;
        ImGui.PushStyleColor(ImGuiCol.Button, button);
        ImGui.PushStyleColor(ImGuiCol.ButtonHovered, hovered);
        if (active)
        {
            var border = AdjustColor(StyleColor(ImGuiCol.ButtonActive), 1.18f);
            border.W = 0.9f;
            ImGui.PushStyleColor(ImGuiCol.Border, border);
            ImGui.PushStyleVar(ImGuiStyleVar.FrameBorderSize, 1f * ImGuiHelpers.GlobalScale);
        }
        ImGui.PushStyleVar(
            ImGuiStyleVar.FramePadding,
            new Vector2(5f, 2f) * ImGuiHelpers.GlobalScale);
        var clicked = ImGuiComponents.IconButton(id, icon);
        ImGui.PopStyleVar(active ? 2 : 1);
        ImGui.PopStyleColor(active ? 3 : 2);
        return clicked;
    }

    private void DrawPrimaryActions(AnoMech.Core.Game.Game game, bool inSession)
    {
        var uiScale = ImGuiHelpers.GlobalScale;
        var actionSize = new Vector2(140f * uiScale, 32f * uiScale);
        if (!inSession)
            DrawStartButton(game, actionSize);
        else if (RunActive)
        {
            if (DrawSemanticButton("Stop", actionSize, StopColor))
                plugin.Runs.Reset();
        }
        else
            multiplayerUi.DrawStartButton(actionSize, model.Selection);

        if (!inSession && RunSummary.IsLive(game.Status))
        {
            ImGui.SameLine();
            if (DrawSemanticButton("Stop###stop", actionSize, StopRunColor))
                plugin.Runs.Reset();
            ImGui.SameLine();
            ImGui.BeginDisabled(!game.Held && game.LastRun is not { CanHold: true });
            if (DrawSemanticButton($"{(game.Held && game.LastRun?.ResumesIn is null ? "Resume" : "Pause")}###pause", actionSize, StopRunColor))
                game.TogglePause();
            ImGui.EndDisabled();
        }
        else if (game.World.Map.IsInInstance)
        {
            ImGui.SameLine();
            if (DrawSemanticButton(inSession ? "Return to inn###leave-instance" : "Leave###leave-instance", actionSize, StopColor))
                plugin.Runs.Leave();
            if (inSession && ImGui.IsItemHovered())
                ImGui.SetTooltip("Takes the whole party back to the inn. Everyone stays in the session.");
        }
        else if (!inSession && !RunActive)
        {
            DrawMultiplayerButton(actionSize);
        }
    }

    private void DrawSession()
    {
        multiplayerUi.DrawSessionStrip(PartyPanel);
        multiplayerUi.DrawSessionMessages(model.Selection);
    }

    // Sessions start from the inn, like any scenario.
    private void DrawMultiplayerButton(Vector2 size = default)
    {
#if DEBUG
        if (!ZoneControl.IsInInn() || Plugin.Game.World.Map.IsInInstance) return;
        ImGui.SameLine();
        if (ImGui.Button("Multiplayer", size)) _showMultiplayerSetup = true;
#endif
    }

    // A start replaces whatever run is standing, so it needs no Stop first.
    private void DrawStartButton(AnoMech.Core.Game.Game game, Vector2 size)
    {
        var solo = model.SoloSelected;
        var selection = model.Selection;
        var refusal = plugin.Runs.StartRefusal(selection, solo);
        var restart = game.ActiveScenario is { } active && active == model.Scenario;
        var label = plugin.Runs.StartWaitingOn != null ? "Waiting to start..." : restart ? "Restart" : "Start";
        ImGui.BeginDisabled(refusal != null);
        if (DrawSemanticButton($"{label}###start", size, StartColor))
            plugin.Runs.Start(selection, solo);
        ImGui.EndDisabled();
        if (refusal != null && ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
            ImGui.SetTooltip(refusal);
    }

    private static bool DrawSemanticButton(string label, Vector2 size, Vector4 color)
    {
        PushSemanticColors(color);
        var clicked = ImGui.Button(label, size);
        PopSemanticColors();
        return clicked;
    }

    internal static void PushSemanticColors(Vector4 color)
    {
        ImGui.PushStyleColor(ImGuiCol.Button, color);
        ImGui.PushStyleColor(ImGuiCol.ButtonHovered, AdjustColor(color, 1.16f));
        ImGui.PushStyleColor(ImGuiCol.ButtonActive, AdjustColor(color, 0.84f));
    }

    internal static void PopSemanticColors() => ImGui.PopStyleColor(3);

    private static void PushSelectedScenarioStyle()
    {
        ImGui.PushStyleColor(ImGuiCol.Button, BlendColor(StyleColor(ImGuiCol.Button), SelectionColor, 0.78f));
        ImGui.PushStyleColor(ImGuiCol.ButtonHovered, SelectionHoveredColor);
        ImGui.PushStyleColor(ImGuiCol.ButtonActive, SelectionActiveColor);
    }

    private static void PushScenarioHoverStyle()
    {
        ImGui.PushStyleColor(ImGuiCol.ButtonHovered, HoverColor);
        ImGui.PushStyleColor(ImGuiCol.ButtonActive, SelectionActiveColor);
    }

    private static void DrawSelectionAccent()
    {
        var min = ImGui.GetItemRectMin();
        var max = ImGui.GetItemRectMax();
        var accentWidth = 3f * ImGuiHelpers.GlobalScale;
        ImGui.GetWindowDrawList().AddRectFilled(
            min,
            new Vector2(min.X + accentWidth, max.Y),
            ImGui.GetColorU32(SelectionColor));
    }

    private bool ZoneContains(IZone zone, IScenario? scenario) =>
        scenario != null && Plugin.Game.Catalog.PhasesOf(zone).Any(p => Plugin.Game.Catalog.ScenariosOf(p).Contains(scenario));

    private static Vector4 StyleColor(ImGuiCol color) => *ImGui.GetStyleColorVec4(color);

    private static Vector4 BlendColor(Vector4 from, Vector4 to, float amount) =>
        Vector4.Lerp(from, to, amount);

    private static Vector4 AdjustColor(Vector4 color, float factor) => new(
        Math.Clamp(color.X * factor, 0f, 1f),
        Math.Clamp(color.Y * factor, 0f, 1f),
        Math.Clamp(color.Z * factor, 0f, 1f),
        color.W);

    private void DrawSoloOption(AnoMech.Core.Game.Game game)
    {
        if (!model.Scenario!.SupportsSolo) return;
        var running = RunSummary.IsLive(game.Status);
        ImGui.BeginDisabled(running);
        var solo = model.SoloMode;
        if (ImGui.Checkbox("Solo", ref solo)) model.SoloMode = solo;
        ImGui.EndDisabled();
        if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
            ImGui.SetTooltip(running
                ? "Stop the current scenario before changing the run mode."
                : "Run without simulated party members or party AI.");
    }

    // God mode and auto-restart are disabled while a session is being set up or is live; forced
    // off, not just disabled, so a stale value can't apply.
    private static void DrawRunOptions(AnoMech.Core.Game.Game game, PracticeLoop practice, bool mpActive)
    {
        ImGui.Spacing();
        if (mpActive) game.GodMode = false;
        ImGui.BeginDisabled(mpActive);
        var god = game.GodMode;
        if (ImGui.Checkbox("God mode", ref god)) game.GodMode = god;
        ImGui.EndDisabled();
        if (mpActive && ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
            ImGui.SetTooltip(MpDisabledReason);
        ImGui.SameLine();
        // A host rerunning on its own would desync the session, so this is solo-only.
        if (mpActive) practice.AutoRestart = false;
        ImGui.BeginDisabled(mpActive);
        var autoRestart = practice.AutoRestart;
        if (ImGui.Checkbox("Auto-restart", ref autoRestart)) practice.AutoRestart = autoRestart;
        ImGui.EndDisabled();
        if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
            ImGui.SetTooltip(mpActive
                ? MpDisabledReason
                : practice.AutoDisableAutoRestart
                    ? "Restart the same scenario immediately after a successful run. A failed run turns this back off."
                    : "Restart the same scenario after every run, failed or not (Settings: Disable auto-restart on failure is off).");
        ImGui.SameLine();
        ImGui.TextDisabled($"Streak: {practice.Streak}");
    }

    // Changing it while a scenario is loaded re-places the markers immediately (same live-feedback
    // loop as the position readout).
    private void DrawWaymarkSelector()
    {
        if (!model.HasWaymarkChoice) return;
        var presets = model.Scenario!.Phase.Zone.WaymarkPresets;
        var labels = new string[presets.Count];
        for (var i = 0; i < presets.Count; i++) labels[i] = presets[i].Name;

        SettingsGrid.Row("Waymarks:");
        ImGui.SetNextItemWidth(SetupDropdownWidth * ImGuiHelpers.GlobalScale);
        var waymark = model.Waymark;
        if (ImGui.Combo("##waymarks", ref waymark, labels, labels.Length))
        {
            model.SelectWaymark(waymark);
            if (Plugin.Game.World.Map.IsInInstance)
                Plugin.Game.World.PlaceWaymarks(presets[waymark].Markers);
        }
    }

    private void DrawRoleSelector()
    {
        var idx = model.RoleIndex;
        SettingsGrid.Row("Role:");
        ImGui.SetNextItemWidth(SetupDropdownWidth * ImGuiHelpers.GlobalScale);
        if (ImGui.Combo("##role", ref idx, MenuModel.RoleLabels, MenuModel.RoleLabels.Length))
            model.RoleIndex = idx;
    }

    // Only meaningful when a scenario offers more than one strat; hidden otherwise.
    // When the scenario declares StratGroups, a region-button row is drawn above the
    // dropdown and the dropdown is filtered to the selected region.
    private void DrawStratSelector(bool mpGuest)
    {
        if (!model.HasStratChoice) return;
        ImGui.BeginDisabled(mpGuest);
        if (model.StratGroups.Count > 0) DrawRegionButtons();
        DrawStratDropdown();
        ImGui.EndDisabled();
        if (mpGuest && ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
            ImGui.SetTooltip("Only the host's selection is used in multiplayer.");
    }

    private void DrawRegionButtons()
    {
        var groups = model.StratGroups;
        SettingsGrid.Row("Region:");
        for (var i = 0; i < groups.Count; i++)
        {
            if (i > 0) ImGui.SameLine();
            var group = groups[i];
            var selected = model.StratGroup == group;
            if (selected) ImGui.PushStyleColor(ImGuiCol.Button, ImGui.GetColorU32(ImGuiCol.ButtonActive));
            ImGui.PushID($"region{i}");
            if (ImGui.Button(group)) model.SelectStratGroup(group);
            ImGui.PopID();
            if (selected) ImGui.PopStyleColor();
        }
    }

    private void DrawStratDropdown()
    {
        SettingsGrid.Row("Strategy:");
        var strats = model.StratsInGroup;
        if (strats.Count == 0)
        {
            ImGui.TextDisabled("(no strats for this region yet)");
            return;
        }

        var labels = new string[strats.Count];
        for (var i = 0; i < strats.Count; i++) labels[i] = model.Scenario!.AiStrats[strats[i]].Name;
        var picked = Math.Max(0, strats.ToList().IndexOf(model.Strat));
        ImGui.SetNextItemWidth(SetupDropdownWidth * ImGuiHelpers.GlobalScale);
        if (ImGui.Combo("##strat", ref picked, labels, labels.Length)) model.SelectStrat(strats[picked]);
    }

    private void DrawLocationHint()
    {
        if (ZoneControl.IsInInn()) return;
        ImGui.TextDisabled("Scenarios only run in an inn");
        ImGui.SameLine();
        ImGuiComponents.HelpMarker("Scenarios can only be started from an inn — return to one to run a scenario.");
    }
}
