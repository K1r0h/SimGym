using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using AnoMech.Core.Game.Party;
using AnoMech.Scenarios;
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
    Action ScenarioSettings, Action ReportBug, Action<bool> Compact);

// The main menu as a game window, laid out like the Duty Finder. Every node is made in OnSetup and
// only changed after that; the game frees them with the window.
internal sealed unsafe class NativeMenuAddon : WindowAddon
{
    // The bar on top and the window under it, as in the game's Duty Finder.
    public static readonly Vector2 FullSize = new(482, 698);
    private static readonly Vector2 CompactSize = new(336, 160);

    private const float BarHeight = 34;
    private static readonly Vector2 BarAt = new(2, 2);
    private static readonly Vector2 BarSize = new(478, 32);
    // In the bar. The names stay where they are, whichever of them a scenario has.
    private const float RegionLabelRight = 346;
    private const float RegionLeft = 352;
    private const float RegionStep = 34;
    private static readonly Vector2 RegionSize = new(RegionStep, 20);

    // From here on in the window, not counting the bar.
    private const float Left = 14;
    private const float ContentWidth = 455;
    private const float ListTop = 168;
    private const float ListHeight = 240;
    private const float BodyTop = 414;
    private const float BodyBottom = 608;
    private const float ButtonTop = 618;
    private const float CompactButtonLeft = Left + 34;
    private const float CoachSize = 66;
    private const float NoteLineHeight = 16;
    private const int NoteChars = 58;
    private static readonly Vector2 ButtonSize = new(144, 28);

    // The Raid Finder's own.
    private static uint IconOf(DutyCategory category) => category switch
    {
        DutyCategory.Savage => 61802,
        DutyCategory.Extreme => 61804,
        DutyCategory.Chaotic => 61850,
        _ => UltimateIcon,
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
    private readonly List<CategoryNode> categories = [];
    private readonly Dictionary<MenuOption, OptionNodes> options = [];
    private readonly List<RegionNode> regions = [];

    private ResNode bar = null!;
    private ResNode body = null!;
    private TextNode regionLabel = null!;
    private CheckboxNode countdown = null!;
    private SecondsNode seconds = null!;
    private TextNode secondsLabel = null!;
    private IconImageNode jobIcon = null!;
    private TextNode level = null!;
    private TextNode jobName = null!;
    private SimpleImageNode roleIcon = null!;
    private TextNode roleName = null!;
    private SwitchPartNode fightSwitch = null!;
    private SwitchPartNode optionsSwitch = null!;
    private TextNode categoryTitle = null!;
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

    // Survives closing the window.
    private bool showOptions;
    private int shows;

    protected override void Build()
    {
        body = new ResNode();
        AddNode(body);
        BuildBar();
        Resize(small: false);
        BuildHeader();
        BuildFightTab();
        BuildOptionsTab();
        BuildFooter();
        LoadCoach();
    }

    protected override void Forget()
    {
        shownSignature = null;
        shows = 0;
        always.Clear();
        full.Clear();
        fightTab.Clear();
        optionsTab.Clear();
        categories.Clear();
        options.Clear();
        regions.Clear();
        // Loaded or still loading with no node to own it.
        coachTexture?.ContinueWith(load => load.Result.Dispose(), TaskContinuationOptions.OnlyOnRanToCompletion);
        coachTexture = null;
    }

    private void Resize(bool small)
    {
        compact = small;
        SetWindowSize(small ? CompactSize : FullSize);
        var top = small ? 0 : BarHeight;
        var size = Size - new Vector2(0, top);
        body.Position = new Vector2(0, top);
        body.Size = size;
        if (WindowNode is not { } window) return;
        window.Position = new Vector2(0, top);
        window.Size = size;
        // Or the game sizes it to the frame again.
        window.CollisionNode.RemoveNodeFlags(NodeFlags.Fill);
        KeepClickArea();
    }

    private T Add<T>(List<NodeBase> group, T node) where T : NodeBase
    {
        node.AttachNode(body);
        group.Add(node);
        return node;
    }

    private static TextNode Text(float x, float y, float width, float height, uint size, Vector4 color, AlignmentType alignment = AlignmentType.Left)
        => new()
        {
            Position = new Vector2(x, y), Size = new Vector2(width, height), FontSize = size, TextColor = color, TextOutlineColor = MenuColors.Edge,
            AlignmentType = alignment,
        };

    private void BuildBar()
    {
        bar = new ResNode { Position = BarAt, Size = BarSize };
        AddNode(bar);
        new BarNode { Size = BarSize }.AttachNode(bar);
        Roomy(new CircleButtonNode
        {
            Position = new Vector2(4, 2), Size = new Vector2(28, 28), Icon = CircleButtonIcon.GearCog,
            TextTooltip = "Plugin settings: bots, ping, music, this menu", OnClick = () => queue(actions.Settings),
        }).AttachNode(bar);
        regionLabel = Text(RegionLabelRight - 128, 6, 128, 20, 12, MenuColors.White, AlignmentType.Right);
        regionLabel.AttachNode(bar);
        regionLabel.String = "Region";
        foreach (var name in MenuModel.RegionOrder)
        {
            var region = new RegionNode(name)
            {
                Position = new Vector2(RegionLeft + regions.Count * RegionStep, 6), Size = RegionSize, OnClick = () => queue(() => model.SelectStratGroup(name)),
            };
            region.AttachNode(bar);
            regions.Add(region);
        }
    }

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
            Position = new Vector2(356, 57), Size = new Vector2(28, 28), TexturePath = "ui/uld/ContentsFinder.tex", TextureSize = new Vector2(28, 28),
            WrapMode = WrapMode.Stretch,
        });
        roleName = Add(full, Text(387, 58, 70, 26, 23, MenuColors.Heading));
        roleName.FontType = FontType.TrumpGothic;

        fightSwitch = Add(full, new SwitchPartNode { Text = "Fight", Part = SwitchPart.Left, Position = new Vector2(18, 97), Size = new Vector2(224, 24) });
        optionsSwitch = Add(full, new SwitchPartNode { Text = "Options", Part = SwitchPart.Right, Position = new Vector2(242, 97), Size = new Vector2(224, 24) });
        Add(full, new SwitchFrameNode { Position = new Vector2(16, 94), Size = new Vector2(453, 29) });
        fightSwitch.OnClick = () => queue(() => ShowTab(options: false));
        optionsSwitch.OnClick = () => queue(() => ShowTab(options: true));
    }

    private void BuildFightTab()
    {
        var offered = model.Categories;
        for (var i = 0; i < offered.Count; i++)
        {
            var category = offered[i];
            var button = Add(fightTab, new CategoryNode(IconOf(category))
            {
                Position = new Vector2(16 + i * 35, 127), Size = new Vector2(CategoryNode.ButtonSize, CategoryNode.ButtonSize), TextTooltip = category.Title(),
            });
            button.OnClick = () => queue(() => model.Category = category);
            categories.Add(button);
        }
        categoryTitle = Add(fightTab, Text(24 + offered.Count * 35, 127, 260, 36, 14, MenuColors.White));
        // Where the game's own Duty Finder has its round buttons.
        AddRound(fightTab, CircleButtonIcon.Edit, Left + ContentWidth - 28, actions.ScenarioSettings,
            "Scenario settings: what to force instead of leaving it to chance", y: 131);
        Add(fightTab, new HorizontalLineNode { Position = new Vector2(Left, 164), Size = new Vector2(ContentWidth, 4) });
        list = Add(fightTab, new ListNode<MenuRow, MenuRowNode>
        {
            Position = new Vector2(Left, ListTop), Size = new Vector2(458, ListHeight), AutoResetScroll = false, SelectOnNavigation = false,
            OnOptionSelected = row => queue(() => PickRow(row)),
        });
        Add(fightTab, new HorizontalLineNode { Position = new Vector2(Left, ListTop + ListHeight), Size = new Vector2(ContentWidth, 4) });
        AddOptions(MenuOption.StartFrom, 6);
        AddOptions(MenuOption.Strategy, 5);
        BuildCountdown();
        AddOptions(MenuOption.Role, MenuModel.RoleLabels.Length);
    }

    private void AddOptions(MenuOption option, int inline)
        => options[option] = new OptionNodes(body, option, inline, ContentWidth, (picked, index) => queue(() => PickOption(picked, index)));

    private void BuildCountdown()
    {
        countdown = Add(fightTab, new CheckboxNode
        {
            Size = new Vector2(104, 20), String = "Countdown", OnChecked = on => queue(() => SwitchCountdown(on)),
            TextTooltip = "Counts down to the pull, with the boss waiting. Applies from the next start.",
        });
        seconds = Add(fightTab, new SecondsNode { Size = new Vector2(100, 28) });
        secondsLabel = Add(fightTab, Text(0, 0, 80, 20, 14, MenuColors.Text));
        secondsLabel.String = "seconds";
    }

    private void BuildOptionsTab()
    {
        const float x = 26;
        Add(optionsTab, Text(Left, 132, 300, 16, 12, MenuColors.Heading)).String = "Practice";
        solo = AddCheckbox("Solo", x, 152, on => model.SoloMode = on);
        godMode = AddCheckbox("God mode", x, 176, actions.GodMode);
        autoRestart = AddCheckbox("Auto-restart", x, 200, actions.AutoRestart);
        streak = Add(optionsTab, Text(260, 200, 200, 20, 14, MenuColors.Text));
        AddOptions(MenuOption.Waymarks, 4);
    }

    private CheckboxNode AddCheckbox(string label, float x, float y, Action<bool> set)
        => Add(optionsTab, new CheckboxNode
        {
            Position = new Vector2(x, y), Size = new Vector2(200, 20), String = label, OnChecked = on => queue(() => set(on)),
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

        AddRound(full, CircleButtonIcon.Exclamation, Left, actions.ReportBug, "Report a bug");
        compactButton = AddRound(always, CircleButtonIcon.UpArrow, CompactButtonLeft, () => actions.Compact(!compact), "Shrink or grow this window");
        pause = Add(always, new TextButtonNode { Size = ButtonSize, OnClick = () => queue(actions.Pause) });
        stop = Add(always, new TextButtonNode { Size = ButtonSize, OnClick = () => queue(actions.Stop) });
        start = Add(always, new TextButtonNode { Size = ButtonSize, OnClick = () => queue(StartRun) });
    }

    // With the seconds just typed, even if the box hasn't been left yet.
    private void StartRun()
    {
        TakeSeconds(leaving: true);
        actions.Start();
    }

    private void SwitchCountdown(bool on)
    {
        TakeSeconds(leaving: true);
        model.CountdownOn = on;
    }

    // Before the view is made, so the box is never set back to a number it has just left behind.
    public void TakeSeconds(bool leaving = false)
    {
        if (!model.CountdownOn) seconds.PutBack(model.CountdownLength);
        else if (seconds.Changed(model.CountdownLength, leaving) is { } length) model.CountdownLength = length;
    }

    private CircleButtonNode AddRound(List<NodeBase> group, CircleButtonIcon icon, float x, Action click, string tooltip, float y = ButtonTop)
        => Add(group, Roomy(new CircleButtonNode
        {
            Position = new Vector2(x, y), Size = new Vector2(28, 28), Icon = icon, TextTooltip = tooltip, OnClick = () => queue(click),
        }));

    // Takes the click a little outside the picture too.
    private static CircleButtonNode Roomy(CircleButtonNode button)
    {
        const float margin = 3;
        button.CollisionNode.Position = new Vector2(-margin, -margin);
        button.CollisionNode.Size = button.Size + new Vector2(2 * margin, 2 * margin);
        return button;
    }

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

    private void PickRow(MenuRow row)
    {
        shownSignature = null;
        model.Pick(row);
    }

    private void PickOption(MenuOption option, int index)
    {
        if (index < 0) return;
        switch (option)
        {
            case MenuOption.Strategy when index < model.StratsInGroup.Count:
                model.SelectStrat(model.StratsInGroup[index]);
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
        KeepClickArea();
        LogClickArea();
        // A stay's way out stays in reach, so Escape and the X leave it alone.
        RespectCloseAll = !inInstance;
        // Shrunk beside the party list, it would catch a controller's cursor on its way through the HUD. The mouse still
        // reaches it. UNVERIFIED in the game with a controller.
        InternalAddon->DisableFocusability = inInstance && view.Compact;
        if (WindowNode is { } window && window.ShowCloseButton == inInstance) window.ShowCloseButton = !inInstance;

        var job = Plugin.PlayerState.ClassJob;
        var signature = $"{view.Signature()}|{showOptions}|{job.RowId}|{Plugin.PlayerState.Level}";
        if (signature == shownSignature) return;
        shownSignature = signature;

        if (compact != view.Compact) Resize(view.Compact);
        ShowBar(view);
        // Before the hiding below: setting a text can show its node again.
        ShowJob(view);
        foreach (var node in full) node.IsVisible = !compact;
        foreach (var node in fightTab) node.IsVisible = !compact && !showOptions;
        foreach (var node in optionsTab) node.IsVisible = !compact && showOptions;

        fightSwitch.Selected = !showOptions;
        optionsSwitch.Selected = showOptions;
        ShowCategories(view);
        ShowRows(view);
        ShowOptions(view);
        ShowFooter(view, ShowOptionGroups(view));
        InternalAddon->UpdateCollisionNodeList(false);
    }

    // The game takes no click outside the window's own collision node, so that has to cover the bar and all of the
    // window under it. Anything that sizes the window sets it back to the frame alone.
    private void KeepClickArea()
    {
        if (WindowNode is not { } window) return;
        var above = new Vector2(0, compact ? 0 : -BarHeight);
        if (window.CollisionNode.Position == above && window.CollisionNode.Size == Size) return;
        if (shows > 0) Plugin.Log.Information($"[NativeMenu] The click area had become {window.CollisionNode.Position} {window.CollisionNode.Size}.");
        window.CollisionNode.Position = above;
        window.CollisionNode.Size = Size;
    }

    private void LogClickArea()
    {
        if (++shows is not (2 or 120)) return;
        FFXIVClientStructs.FFXIV.Common.Math.Bounds area;
        InternalAddon->GetWindowBounds(&area);
        Plugin.Log.Information($"[NativeMenu] Click area {area.Pos1.X},{area.Pos1.Y} to {area.Pos2.X},{area.Pos2.Y}; window at {InternalAddon->X},{InternalAddon->Y}, {Size} x {InternalAddon->Scale}.");
    }

    private void ShowBar(MenuView view)
    {
        bar.IsVisible = !compact;
        regionLabel.IsVisible = !compact && view.Regions.Count > 0;
        for (var i = 0; i < regions.Count; i++)
        {
            var shown = !compact && i < view.Regions.Count;
            regions[i].IsVisible = shown;
            if (shown) regions[i].Show(view.Regions[i]);
        }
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

    private void ShowCategories(MenuView view)
    {
        for (var i = 0; i < categories.Count && i < view.Categories.Count; i++)
        {
            categories[i].Selected = view.Categories[i].Selected;
            categories[i].IsEnabled = view.Categories[i].Enabled;
        }
        categoryTitle.String = view.CategoryTitle;
        // Setting a text can show its node again.
        categoryTitle.IsVisible = !compact && !showOptions;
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
                if (option == MenuOption.Role) ShowCountdown(null, y);
                continue;
            }
            // Over the role, which every scenario has.
            if (option == MenuOption.Role) y = ShowCountdown(view.Countdown, y);
            nodes.Show(group, new Vector2(Left, y));
            y += OptionNodes.Height;
        }

        var waymarks = options[MenuOption.Waymarks];
        if (!compact && showOptions && view.Waymarks is { } presets) waymarks.Show(presets, new Vector2(Left, AutoRestartTop(view) + 32));
        else waymarks.Hide();
        return showOptions ? AutoRestartTop(view) + (view.Waymarks is null ? 28 : 76) : y;
    }

    // Returns where it ends.
    private float ShowCountdown(MenuCountdown? view, float y)
    {
        var shown = view is not null;
        countdown.IsVisible = shown;
        seconds.IsVisible = shown;
        secondsLabel.IsVisible = shown;
        if (view is not { } due) return y;
        countdown.Position = new Vector2(Left + 12, y + 6);
        seconds.Position = new Vector2(Left + 122, y + 2);
        secondsLabel.Position = new Vector2(Left + 228, y + 6);
        if (countdown.IsChecked != due.On) countdown.SetValueSilent(due.On);
        seconds.Show(due);
        return y + 34;
    }

    private void ShowOptions(MenuView view)
    {
        ShowCheck(solo, view.Solo);
        ShowCheck(godMode, view.GodMode);
        ShowCheck(autoRestart, view.AutoRestart);
        streak.String = view.Streak;
        streak.IsVisible = !compact && showOptions;
        var top = AutoRestartTop(view);
        godMode.Position = new Vector2(26, top - 24);
        autoRestart.Position = new Vector2(26, top);
        streak.Position = new Vector2(260, top);
    }

    // No gap where Solo would be.
    private static float AutoRestartTop(MenuView view) => view.Solo.Visible ? 200 : 176;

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
        compactButton.Position = new Vector2(CompactButtonLeft, ButtonTop);
        PlaceButtons(view, view.Pause is null ? 120 : 82, 468, ButtonTop);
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
