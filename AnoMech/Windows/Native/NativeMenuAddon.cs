using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using AnoMech.Core.Game.Party;
using AnoMech.Windows.Menu;
using Dalamud.Interface.Textures.TextureWraps;
using FFXIVClientStructs.FFXIV.Component.GUI;
using KamiToolKit.Core.Enums;
using KamiToolKit.Core.Primitives;
using KamiToolKit.UI.Nodes;
using KamiToolKit.UI.Nodes.Components;
using KamiToolKit.UI.Nodes.Layout;
using KamiToolKit.UI.Nodes.Simplified;

namespace AnoMech.Windows.Native;

// What the window's buttons do. All of them run from the next framework tick, never inside the
// game's own handling of the click.
internal sealed record MenuActions(
    Action Start, Action Stop, Action Pause, Action<bool> GodMode, Action<bool> AutoRestart, Action<int> Waymark, Action Settings,
    Action ScenarioSettings, Action Multiplayer, Action ClassicMenu, Action<bool> Compact);

// The main menu as a game window, laid out like the Duty Finder. Every node is made in OnSetup and
// only changed after that; the game frees them with the window.
internal sealed unsafe class NativeMenuAddon : NativeAddon
{
    public static readonly Vector2 FullSize = new(482, 698);
    private static readonly Vector2 CompactSize = new(336, 160);

    private const float Left = 14;
    private const float ContentWidth = 455;
    private const float ListTop = 168;
    private const float ListHeight = 240;
    private const float BodyTop = 414;
    private const float BodyBottom = 642;
    private const float ButtonTop = 652;
    private const float CoachSize = 66;
    private const float NoteLineHeight = 16;
    private const int NoteChars = 58;
    private static readonly Vector2 ButtonSize = new(144, 28);

    // The totem each fight drops.
    private static readonly Dictionary<uint, uint> FightIcons = new()
    {
        [733] = 26526,
        [777] = 26532,
        [887] = 26588,
        [968] = 26627,
        [1122] = 26639,
        [1238] = 26670,
        [1363] = 26697,
    };
    private const uint UltimateIcon = 61832;
    private const uint JobIconBase = 62100;

    private readonly MenuModel model;
    private readonly MenuActions actions;
    private readonly Action<Action> queue;

    private readonly List<NodeBase> always = [];
    private readonly List<NodeBase> full = [];
    private readonly List<NodeBase> fightTab = [];
    private readonly List<NodeBase> optionsTab = [];
    private readonly List<FightNode> fights = [];
    private readonly Dictionary<MenuOption, OptionNodes> options = [];

    private IconImageNode jobIcon = null!;
    private TextNode level = null!;
    private TextNode jobName = null!;
    private SimpleImageNode roleIcon = null!;
    private TextNode roleName = null!;
    private SwitchHalfNode fightSwitch = null!;
    private SwitchHalfNode optionsSwitch = null!;
    private TextNode fightName = null!;
    private ListNode<MenuRow, MenuRowNode> list = null!;
    private CheckboxNode solo = null!;
    private CheckboxNode godMode = null!;
    private CheckboxNode autoRestart = null!;
    private TextNode streak = null!;
    private InsetNode noteBox = null!;
    private TextNode status = null!;
    private TextNode notes = null!;
    private ImGuiImageNode coach = null!;
    private CircleButtonNode compactButton = null!;
    private TextButtonNode pause = null!;
    private TextButtonNode stop = null!;
    private TextButtonNode start = null!;

    private Task<IDalamudTextureWrap>? coachTexture;
    private string? shownSignature;
    private bool compact;

    public NativeMenuAddon(MenuModel model, MenuActions actions, Action<Action> queue)
    {
        this.model = model;
        this.actions = actions;
        this.queue = queue;
        Size = FullSize;
    }

    // From the end of a clean OnSetup until the game frees the window.
    public bool Ready { get; private set; }
    public Exception? SetupError { get; private set; }
    public bool Exists => InternalAddon is not null;

    // Survives closing the window.
    private bool showOptions;

    protected override void OnSetup(AtkUnitBase* addon, Span<AtkValue> atkValueSpan)
    {
        try
        {
            Forget();
            SetupError = null;
            compact = false;
            SetWindowSize(FullSize);
            BuildHeader();
            BuildFightTab();
            BuildOptionsTab();
            BuildFooter();
            LoadCoach();
            Ready = true;
        }
        catch (Exception e)
        {
            SetupError = e;
        }
    }

    protected override void OnFinalize(AtkUnitBase* addon) => Forget();

    private void Forget()
    {
        Ready = false;
        shownSignature = null;
        always.Clear();
        full.Clear();
        fightTab.Clear();
        optionsTab.Clear();
        fights.Clear();
        options.Clear();
        // Loaded or still loading with no node to own it.
        coachTexture?.ContinueWith(load => load.Result.Dispose(), TaskContinuationOptions.OnlyOnRanToCompletion);
        coachTexture = null;
    }

    private T Add<T>(List<NodeBase> group, T node) where T : NodeBase
    {
        AddNode(node);
        group.Add(node);
        return node;
    }

    private static TextNode Text(float x, float y, float width, float height, uint size, Vector4 color, AlignmentType alignment = AlignmentType.Left)
        => new()
        {
            Position = new Vector2(x, y), Size = new Vector2(width, height), FontSize = size, TextColor = color, TextOutlineColor = MenuColors.Edge,
            AlignmentType = alignment,
        };

    private void BuildHeader()
    {
        Add(full, new InsetNode { Position = new Vector2(12, 38), Size = new Vector2(458, 52) });
        jobIcon = Add(full, new IconImageNode { Position = new Vector2(22, 56), Size = new Vector2(28, 28), IconId = UltimateIcon });
        level = Add(full, Text(24, 39, 200, 16, 12, MenuColors.Text));
        level.FontType = FontType.MiedingerMed;
        jobName = Add(full, Text(56, 55, 230, 34, 23, MenuColors.JobName));
        jobName.FontType = FontType.Jupiter;
        var role = Add(full, Text(324, 58, 34, 26, 23, MenuColors.Heading));
        role.FontType = FontType.TrumpGothic;
        role.String = "Role:";
        roleIcon = Add(full, new SimpleImageNode
        {
            Position = new Vector2(362, 57), Size = new Vector2(28, 28), TexturePath = "ui/uld/ContentsFinder.tex", TextureSize = new Vector2(28, 28),
            WrapMode = WrapMode.Stretch,
        });
        roleName = Add(full, Text(396, 58, 70, 26, 23, MenuColors.Heading));
        roleName.FontType = FontType.TrumpGothic;

        fightSwitch = Add(full, new SwitchHalfNode("Fight", left: true) { Position = new Vector2(18, 97), Size = new Vector2(224, 24) });
        optionsSwitch = Add(full, new SwitchHalfNode("Options", left: false) { Position = new Vector2(242, 97), Size = new Vector2(224, 24) });
        Add(full, new SimpleNineGridNode
        {
            Position = new Vector2(16, 94), Size = new Vector2(453, 29), TexturePath = "ui/uld/ToggleButton.tex", TextureCoordinates = new Vector2(124, 40),
            TextureSize = new Vector2(24, 26), TopOffset = 8, BottomOffset = 8, LeftOffset = 8, RightOffset = 8,
        });
        fightSwitch.OnClick = () => queue(() => ShowTab(options: false));
        optionsSwitch.OnClick = () => queue(() => ShowTab(options: true));
    }

    private void BuildFightTab()
    {
        for (var i = 0; i < model.Zones.Count; i++)
        {
            var zone = model.Zones[i];
            var fight = Add(fightTab, new FightNode(FightIcons.GetValueOrDefault(zone.TerritoryId, UltimateIcon))
            {
                Position = new Vector2(16 + i * 35, 127), Size = new Vector2(FightNode.FightSize, FightNode.FightSize), TextTooltip = zone.Name,
            });
            fight.OnClick = () => queue(() => model.SelectFight(zone));
            fights.Add(fight);
        }
        fightName = Add(fightTab, Text(24 + model.Zones.Count * 35, 127, 196, 36, 14, MenuColors.White));
        Add(fightTab, new HorizontalLineNode { Position = new Vector2(Left, 164), Size = new Vector2(ContentWidth, 4) });
        list = Add(fightTab, new ListNode<MenuRow, MenuRowNode>
        {
            Position = new Vector2(Left, ListTop), Size = new Vector2(458, ListHeight), AutoResetScroll = false, SelectOnNavigation = false,
            OnOptionSelected = row => queue(() => PickRow(row)),
        });
        Add(fightTab, new HorizontalLineNode { Position = new Vector2(Left, ListTop + ListHeight), Size = new Vector2(ContentWidth, 4) });
        AddOptions(MenuOption.StartFrom, 6);
        AddOptions(MenuOption.Region, 5);
        AddOptions(MenuOption.Strategy, 5);
        AddOptions(MenuOption.Countdown, 4);
        AddOptions(MenuOption.Role, MenuModel.RoleLabels.Length);
    }

    private void AddOptions(MenuOption option, int inline)
        => options[option] = new OptionNodes(this, option, inline, ContentWidth, (picked, index) => queue(() => PickOption(picked, index)));

    private void BuildOptionsTab()
    {
        const float x = 26;
        Add(optionsTab, Text(Left, 132, 300, 16, 12, MenuColors.Heading)).String = "Practice";
        solo = AddCheckbox("Solo", x, 152, on => model.SoloMode = on);
        godMode = AddCheckbox("God mode", x, 176, actions.GodMode);
        autoRestart = AddCheckbox("Auto-restart", x, 200, actions.AutoRestart);
        streak = Add(optionsTab, Text(260, 200, 200, 20, 14, MenuColors.Text));
        AddOptions(MenuOption.Waymarks, 4);
        Add(optionsTab, new HorizontalLineNode { Position = new Vector2(Left, 278), Size = new Vector2(ContentWidth, 4) });
        Add(optionsTab, Text(Left, 286, 300, 16, 12, MenuColors.Heading)).String = "More Windows";
        AddButton("Scenario settings", x, 308, actions.ScenarioSettings, "This scenario's own settings: which rolls to force, and more.");
        AddButton("Plugin settings", x + 212, 308, actions.Settings, "Everything else, this menu's look included.");
        AddButton("Old menu", x, 344, actions.ClassicMenu, "Shows the old menu until you close it.");
    }

    private CheckboxNode AddCheckbox(string label, float x, float y, Action<bool> set)
        => Add(optionsTab, new CheckboxNode
        {
            Position = new Vector2(x, y), Size = new Vector2(200, 20), String = label, OnChecked = on => queue(() => set(on)),
        });

    private TextButtonNode AddButton(string label, float x, float y, Action click, string tooltip)
        => Add(optionsTab, new TextButtonNode
        {
            Position = new Vector2(x, y), Size = new Vector2(200, 28), String = label, TextTooltip = tooltip, OnClick = () => queue(click),
        });

    private void BuildFooter()
    {
        noteBox = Add(always, new InsetNode());
        status = Add(always, Text(Left + 8, 0, 100, 20, 14, MenuColors.Text));
        status.TextFlags |= TextFlags.Ellipsis;
        notes = Add(full, Text(Left + 8, 0, ContentWidth - CoachSize - 24, 20, 12, MenuColors.Note, AlignmentType.TopLeft));
        notes.TextFlags |= TextFlags.MultiLine | TextFlags.WordWrap;
        notes.LineSpacing = (uint)NoteLineHeight;
        coach = Add(full, new ImGuiImageNode { Size = new Vector2(CoachSize, CoachSize), WrapMode = WrapMode.Stretch, Alpha = 0 });

        AddRound(full, CircleButtonIcon.GearCog, 14, actions.Settings, "Plugin settings");
        AddRound(full, CircleButtonIcon.Edit, 44, actions.ScenarioSettings, "Scenario settings");
        compactButton = AddRound(always, CircleButtonIcon.UpArrow, 74, () => actions.Compact(!compact), "Shrink or grow this window");
        pause = Add(always, new TextButtonNode { Size = ButtonSize, OnClick = () => queue(actions.Pause) });
        stop = Add(always, new TextButtonNode { Size = ButtonSize, OnClick = () => queue(actions.Stop) });
        start = Add(always, new TextButtonNode { Size = ButtonSize, OnClick = () => queue(actions.Start) });
    }

    private CircleButtonNode AddRound(List<NodeBase> group, CircleButtonIcon icon, float x, Action click, string tooltip)
        => Add(group, new CircleButtonNode
        {
            Position = new Vector2(x, ButtonTop), Size = new Vector2(28, 28), Icon = icon, TextTooltip = tooltip, OnClick = () => queue(click),
        });

    private void LoadCoach()
    {
        using var stream = typeof(NativeMenuAddon).Assembly.GetManifestResourceStream("coach.png")!;
        using var copy = new MemoryStream();
        stream.CopyTo(copy);
        coachTexture = Plugin.TextureProvider.CreateFromImageAsync(copy.ToArray());
    }

    // The node takes the texture over and frees it with itself.
    private void ShowCoachOnceLoaded()
    {
        if (coachTexture is not { IsCompleted: true } load) return;
        coachTexture = null;
        if (!load.IsCompletedSuccessfully)
        {
            Plugin.Log.Warning($"[NativeMenu] The picture didn't load: {load.Exception?.GetBaseException().Message}");
            return;
        }
        coach.LoadTexture(load.Result);
        coach.TextureSize = load.Result.Size;
        coach.Alpha = 1;
        coach.MarkDirty();
    }

    // A phase opens as it is picked, and folds or unfolds on every click after that.
    private void PickRow(MenuRow row)
    {
        shownSignature = null;
        var picked = row.Scenario != null && row.Scenario != model.Scenario;
        if (picked) model.Select(row.Scenario!);
        if (row.Folder is { } folder) model.SetFolderOpen(folder, picked || !row.Open);
    }

    private void PickOption(MenuOption option, int index)
    {
        if (index < 0) return;
        switch (option)
        {
            case MenuOption.Region when index < model.StratGroups.Count:
                model.SelectStratGroup(model.StratGroups[index]);
                break;
            case MenuOption.Strategy when index < model.StratsInGroup.Count:
                model.SelectStrat(model.StratsInGroup[index]);
                break;
            case MenuOption.Countdown:
                model.SelectCountdown(index);
                break;
            case MenuOption.Role:
                model.RoleIndex = index;
                break;
            case MenuOption.StartFrom when model.Scenario is Scenarios.ScenarioChain chain:
                chain.Checkpoint = index;
                break;
            case MenuOption.Waymarks:
                actions.Waymark(index);
                break;
        }
    }

    private void ShowTab(bool options)
    {
        showOptions = options;
        shownSignature = null;
    }

    public void Show(MenuView view, bool inInstance)
    {
        ShowCoachOnceLoaded();
        // A stay's way out stays in reach, so Escape and the X leave it alone.
        RespectCloseAll = !inInstance;
        if (WindowNode is { } window && window.ShowCloseButton == inInstance) window.ShowCloseButton = !inInstance;

        var job = Plugin.PlayerState.ClassJob;
        var signature = $"{view.Signature()}|{showOptions}|{job.RowId}|{Plugin.PlayerState.Level}";
        if (signature == shownSignature) return;
        shownSignature = signature;

        if (compact != view.Compact)
        {
            compact = view.Compact;
            SetWindowSize(compact ? CompactSize : FullSize);
        }
        foreach (var node in full) node.IsVisible = !compact;
        foreach (var node in fightTab) node.IsVisible = !compact && !showOptions;
        foreach (var node in optionsTab) node.IsVisible = !compact && showOptions;

        ShowJob(view);
        fightSwitch.Selected = !showOptions;
        optionsSwitch.Selected = showOptions;
        ShowFights(view);
        ShowRows(view);
        ShowOptions(view);
        ShowFooter(view, ShowOptionGroups(view));
        InternalAddon->UpdateCollisionNodeList(false);
    }

    private void ShowJob(MenuView view)
    {
        var job = Plugin.PlayerState.ClassJob;
        if (job.ValueNullable is not { } row) return;
        jobIcon.IconId = JobIconBase + job.RowId;
        level.String = $"LEVEL {Plugin.PlayerState.Level}";
        jobName.String = CultureInfo.InvariantCulture.TextInfo.ToTitleCase(row.Name.ExtractText());
        var (tank, healer) = view.Role is { } role
            ? (role.IsTank(), role is PartyRole.RegenHealer or PartyRole.ShieldHealer)
            : (row.Role == 1, row.Role == 4);
        roleIcon.TextureCoordinates = new Vector2(tank ? 0 : healer ? 28 : 56, 80);
        roleName.String = view.Role is { } chosen ? MenuModel.RoleLabels[(int)chosen + 1] : tank ? "Tank" : healer ? "Healer" : "DPS";
    }

    private void ShowFights(MenuView view)
    {
        for (var i = 0; i < fights.Count; i++)
        {
            fights[i].Selected = i == view.Fight;
            fights[i].IsEnabled = !view.FightLocked || i == view.Fight;
        }
        fightName.String = view.FightName;
        // Setting a text can show its node again.
        fightName.IsVisible = !compact && !showOptions;
    }

    private void ShowRows(MenuView view)
    {
        if (compact || showOptions)
        {
            // The rows too, not just the list around them: none may take a click meant for the other tab.
            foreach (var row in list.OptionNodes) row.IsVisible = false;
            return;
        }
        if (!list.Options.SequenceEqual(view.Rows))
        {
            var shrunk = view.Rows.Count < list.Options.Count;
            list.Options = view.Rows.ToList();
            // The list keeps its old position, which can be past the end of a shorter one.
            if (shrunk) list.ResetScroll();
        }
        list.SelectedOptions.Clear();
        if (view.SelectedRow >= 0) list.SelectedOptions.Add(list.Options[view.SelectedRow]);
        list.Update();
    }

    // Returns where the groups end.
    private float ShowOptionGroups(MenuView view)
    {
        var y = BodyTop;
        var fightShown = !compact && !showOptions;
        foreach (var (option, nodes) in options)
        {
            if (option == MenuOption.Waymarks) continue;
            if (!fightShown || view.Options.FirstOrDefault(group => group.Option == option) is not { } group)
            {
                nodes.Hide();
                continue;
            }
            nodes.Show(group, new Vector2(Left, y));
            y += OptionNodes.Height;
        }

        var waymarks = options[MenuOption.Waymarks];
        if (!compact && showOptions && view.Waymarks is { } presets) waymarks.Show(presets, new Vector2(Left, 232));
        else waymarks.Hide();
        return y;
    }

    private void ShowOptions(MenuView view)
    {
        ShowCheck(solo, view.Solo);
        ShowCheck(godMode, view.GodMode);
        ShowCheck(autoRestart, view.AutoRestart);
        streak.String = view.Streak;
        streak.IsVisible = !compact && showOptions;
        // No gap where Solo would be.
        var top = view.Solo.Visible ? 176 : 152;
        godMode.Position = new Vector2(26, top);
        autoRestart.Position = new Vector2(26, top + 24);
        streak.Position = new Vector2(260, top + 24);
    }

    private void ShowCheck(CheckboxNode node, MenuCheck check)
    {
        node.IsVisible = !compact && showOptions && check.Visible;
        if (node.IsChecked != check.Checked) node.SetValueSilent(check.Checked);
        node.IsEnabled = check.Enabled;
        node.TextTooltip = check.Tooltip;
    }

    private void ShowFooter(MenuView view, float top)
    {
        status.String = view.StatusLine;
        status.TextColor = MenuColors.Of(view.Tone);
        start.String = view.Start.Label;
        start.IsEnabled = view.Start.Enabled;
        stop.String = view.Stop.Label;
        stop.IsEnabled = view.Stop.Enabled;
        pause.IsVisible = view.Pause is not null;
        if (view.Pause is { } button)
        {
            pause.String = button.Label;
            pause.IsEnabled = button.Enabled;
            pause.TextTooltip = button.Tooltip ?? "";
        }
        compactButton.IsVisible = view.CanCompact;
        compactButton.Icon = compact ? CircleButtonIcon.ArrowDown : CircleButtonIcon.UpArrow;

        if (compact)
        {
            noteBox.Position = new Vector2(12, 40);
            noteBox.Size = new Vector2(CompactSize.X - 24, 64);
            status.Position = new Vector2(20, 44);
            status.Size = new Vector2(CompactSize.X - 40, 20);
            // What went wrong first.
            notes.IsVisible = true;
            notes.Position = new Vector2(20, 65);
            notes.Size = new Vector2(CompactSize.X - 40, 2 * NoteLineHeight);
            notes.String = MenuView.FitNotes(view.Notes.Take(1).ToList(), 2, NoteChars);
            notes.TextTooltip = view.Notes.Count > 1 ? string.Join('\n', view.Notes.Take(20)) : "";
            compactButton.Position = new Vector2(14, 112);
            PlaceButtons(view, 48, 322, 112);
            return;
        }

        if (showOptions) top = 390;
        var height = BodyBottom - top;
        noteBox.Position = new Vector2(Left, top);
        noteBox.Size = new Vector2(ContentWidth, height);
        status.Position = new Vector2(Left + 8, top + 5);
        status.Size = new Vector2(ContentWidth - 16, 20);
        notes.Position = new Vector2(Left + 8, top + 27);
        notes.Size = new Vector2(ContentWidth - CoachSize - 24, height - 31);
        notes.String = MenuView.FitNotes(view.Notes, (int)((height - 31) / NoteLineHeight), NoteChars);
        notes.TextTooltip = view.Notes.Count > 1 ? string.Join('\n', view.Notes.Take(20)) : "";
        coach.Position = new Vector2(Left + ContentWidth - CoachSize - 5, BodyBottom - CoachSize - 3);
        compactButton.Position = new Vector2(74, ButtonTop);
        PlaceButtons(view, view.Pause is null ? 180 : 108, 468, ButtonTop);
    }

    // Side by side over the whole stretch, Pause first while there is one.
    private void PlaceButtons(MenuView view, float left, float right, float y)
    {
        TextButtonNode[] shown = view.Pause is null ? [stop, start] : [pause, stop, start];
        const float gap = 2;
        var width = (right - left - gap * (shown.Length - 1)) / shown.Length;
        for (var i = 0; i < shown.Length; i++)
        {
            shown[i].Position = new Vector2(left + i * (width + gap), y);
            shown[i].Width = width;
        }
    }
}
