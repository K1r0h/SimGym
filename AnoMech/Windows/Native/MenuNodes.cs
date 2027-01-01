using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Windows.Menu;
using FFXIVClientStructs.FFXIV.Component.GUI;
using KamiToolKit.Core.Enums;
using KamiToolKit.Core.Interfaces;
using KamiToolKit.Services.Timelines;
using KamiToolKit.UI;
using KamiToolKit.UI.Nodes;
using KamiToolKit.UI.Nodes.Components;
using KamiToolKit.UI.Nodes.Simplified;
using Lumina.Text.ReadOnly;

namespace AnoMech.Windows.Native;

// UIColor rows, which follow the player's theme.
internal static class MenuColors
{
    public static Vector4 White => ColorHelper.GetColor(50);
    public static Vector4 Text => ColorHelper.GetColor(8);
    public static Vector4 Heading => ColorHelper.GetColor(2);
    public static Vector4 Muted => ColorHelper.GetColor(3);
    public static Vector4 Edge => ColorHelper.GetColor(7);
    public static Vector4 JobName => ColorHelper.GetColor(22);
    public static Vector4 Note => ColorHelper.GetColor(25);

    public static Vector4 Of(RunTone tone) => ColorHelper.GetColor(tone switch
    {
        RunTone.Good => 45,
        RunTone.Mistake => 31,
        RunTone.Failed => 15,
        _ => 8u,
    });
}

// The dark box the game puts text in.
internal sealed class InsetNode : SimpleNineGridNode
{
    public InsetNode()
    {
        TexturePath = "ui/uld/BgParts.tex";
        TextureCoordinates = new Vector2(61, 37);
        TextureSize = new Vector2(16, 16);
        TopOffset = BottomOffset = LeftOffset = RightOffset = 7;
    }
}

internal sealed unsafe class MenuRowNode : ListItemNode<MenuRow>, IListItemNode
{
    private const float Indent = 20;
    private const float ArrowWidth = 20;
    private const float InfoWidth = 110;

    private readonly SimpleNineGridNode header;
    private readonly SimpleImageNode arrow;
    private readonly TextNode label;
    private readonly TextNode info;

    public static float ItemHeight => 24;

    public MenuRowNode()
    {
        // The bar the Duty Finder has behind an expansion's name.
        header = new SimpleNineGridNode
        {
            TexturePath = "ui/uld/ListItemB.tex", TextureCoordinates = new Vector2(0, 24), TextureSize = new Vector2(48, 28),
            LeftOffset = 12, RightOffset = 12, IsVisible = false,
        };
        header.AttachNode(this);
        arrow = new SimpleImageNode
        {
            TexturePath = "ui/uld/ListItemB.tex",
            TextureSize = new Vector2(24, 24),
            Size = new Vector2(24, 24),
            WrapMode = WrapMode.Stretch,
            IsVisible = false,
        };
        arrow.AttachNode(this);
        label = new TextNode { FontSize = 14, TextColor = MenuColors.Text, TextOutlineColor = MenuColors.Edge };
        label.AddTextFlags(TextFlags.Ellipsis);
        label.AttachNode(this);
        info = new TextNode { FontSize = 12, AlignmentType = AlignmentType.Right, TextColor = MenuColors.Muted, TextOutlineColor = MenuColors.Edge };
        info.AttachNode(this);
    }

    protected override void SetNodeData(MenuRow row)
    {
        header.IsVisible = row.Kind == MenuRowKind.Expansion;
        label.TextColor = row.Kind is MenuRowKind.Expansion or MenuRowKind.Fight ? MenuColors.White : MenuColors.Text;
        arrow.IsVisible = row.Folds;
        arrow.TextureCoordinates = new Vector2(row.Open ? 24 : 0, 0);
        label.String = row.Label;
        info.String = row.Info;
        info.FontSize = row.Kind == MenuRowKind.Expansion ? 14u : 12u;
        info.TextColor = row.Kind == MenuRowKind.Expansion ? MenuColors.White : MenuColors.Muted;
        Place(row);
    }

    protected override void OnSizeChanged()
    {
        base.OnSizeChanged();
        Place(ItemData);
    }

    private void Place(MenuRow? row)
    {
        var indent = (row?.Depth ?? 0) * Indent;
        var left = ArrowWidth + 4 + indent;
        header.Size = new Vector2(Width, Height);
        arrow.Position = new Vector2(indent, 0);
        label.Position = new Vector2(left, 0);
        label.Size = new Vector2(Math.Max(1, Width - left - (row?.Info is "" ? 4 : InfoWidth)), Height);
        info.Position = new Vector2(Width - InfoWidth - 6, 0);
        info.Size = new Vector2(InfoWidth, Height);
    }
}

internal enum SwitchPart { Left, Middle, Right }

// One part of the Duty Finder's gold and blue switch.
internal sealed unsafe class SwitchPartNode : ButtonBase
{
    private static readonly Vector2 LabelAt = new(4, 3);
    private readonly SimpleNineGridNode background;
    private readonly TextNode label;

    public SwitchPartNode()
    {
        background = new SimpleNineGridNode { TexturePath = "ui/uld/ToggleButton.tex", TopOffset = 4, BottomOffset = 6 };
        background.AttachNode(this);
        label = new TextNode { AlignmentType = AlignmentType.Center, FontSize = 14, TextColor = MenuColors.White, Position = LabelAt };
        label.AttachNode(this);
        LoadThreePartTimelines(this, background, label, LabelAt);
        Data->Nodes[0] = label.NodeId;
        Data->Nodes[1] = background.NodeId;
        InitializeComponentEvents();
        Part = SwitchPart.Left;
    }

    // The texture has the two ends; the middle is the left one without its rounded edge.
    public SwitchPart Part
    {
        set
        {
            background.U = value switch { SwitchPart.Left => 0, SwitchPart.Middle => 9, _ => 25 };
            background.TextureSize = new Vector2(value == SwitchPart.Middle ? 16 : 25, 32);
            background.LeftOffset = value == SwitchPart.Left ? 16 : value == SwitchPart.Middle ? 4 : 8;
            background.RightOffset = value == SwitchPart.Right ? 16 : value == SwitchPart.Middle ? 4 : 8;
        }
    }

    public string Text { set => label.String = value; }
    public bool Selected { set => background.V = value ? 32 : 0; }

    protected override void OnSizeChanged()
    {
        base.OnSizeChanged();
        background.Size = Size;
        label.Size = new Vector2(Width - 2 * LabelAt.X, Height - 6);
    }
}

internal sealed class SwitchFrameNode : SimpleNineGridNode
{
    public SwitchFrameNode()
    {
        TexturePath = "ui/uld/ToggleButton.tex";
        TextureCoordinates = new Vector2(124, 40);
        TextureSize = new Vector2(24, 26);
        TopOffset = BottomOffset = LeftOffset = RightOffset = 8;
    }
}

internal sealed unsafe class RadioNode : ButtonBase
{
    public const float RadioHeight = 16;
    private static readonly Vector2 LabelAt = new(20, 0);
    private readonly SimpleImageNode mark;
    private readonly TextNode label;

    public RadioNode()
    {
        mark = new SimpleImageNode
        {
            TexturePath = "ui/uld/RadioButtonA.tex",
            TextureSize = new Vector2(16, 16),
            Size = new Vector2(16, 16),
            WrapMode = WrapMode.Stretch,
        };
        mark.AttachNode(this);
        label = new TextNode { FontSize = 14, Position = LabelAt, TextColor = MenuColors.Text, TextOutlineColor = MenuColors.Edge };
        label.AttachNode(this);
        LoadThreePartTimelines(this, mark, label, LabelAt);
        Data->Nodes[0] = label.NodeId;
        Data->Nodes[1] = mark.NodeId;
        InitializeComponentEvents();
    }

    public string Text { set => label.String = value; }
    public bool Selected { set => mark.U = value ? 16 : 0; }

    protected override void OnSizeChanged()
    {
        base.OnSizeChanged();
        label.Size = new Vector2(Math.Max(1, Width - LabelAt.X), Height);
    }
}

internal sealed class CategoryNode : ButtonBase
{
    public const float ButtonSize = 36;
    // At its own size, as the game has it: the frame covers the icon's silver edge.
    private static readonly Vector2 IconAt = new(2, 2);
    private static readonly Vector2 IconSize = new(32, 32);
    private readonly IconImageNode icon;
    private readonly SimpleImageNode frame;

    public CategoryNode(uint iconId)
    {
        icon = new IconImageNode { IconId = iconId, TextureSize = IconSize, Size = IconSize, Position = IconAt };
        icon.AttachNode(this);
        frame = new SimpleImageNode
        {
            TexturePath = "ui/uld/BgParts.tex",
            TextureSize = new Vector2(36, 36),
            Size = new Vector2(ButtonSize, ButtonSize),
            WrapMode = WrapMode.Stretch,
        };
        frame.AttachNode(this);
        LoadThreePartTimelines(this, frame, icon, IconAt);
        InitializeComponentEvents();
        Selected = false;
    }

    public bool Selected { set => frame.TextureCoordinates = new Vector2(value ? 69 : 141, 1); }
}

// A dropdown that reports what is picked by its place in the list.
//
// One of the library's per number of rows, made when it is first needed. The library frees an opened list's rows to
// get another number of them, while the game still draws them: a crash.
internal sealed class ChoiceListNode : ResNode
{
    private const int MostRows = 8;

    private readonly Dictionary<int, StringDropDownNode> byRows = [];
    private StringDropDownNode? current;
    private List<string> choices = [];
    private ReadOnlySeString tooltip;

    public Action<int>? Picked { get; init; }

    internal static int RowsOf(int choices) => Math.Clamp(choices, 1, MostRows);

    public override ReadOnlySeString TextTooltip
    {
        get => tooltip;
        set
        {
            tooltip = value;
            foreach (var list in byRows.Values) list.TextTooltip = value;
        }
    }

    public override bool IsVisible
    {
        get => base.IsVisible;
        set
        {
            base.IsVisible = value;
            foreach (var list in byRows.Values) list.IsVisible = value && list == current;
        }
    }

    protected override void OnSizeChanged()
    {
        base.OnSizeChanged();
        foreach (var list in byRows.Values) list.Size = Size;
    }

    public void Show(IReadOnlyList<string> due, int selected)
    {
        if (current is null || !choices.SequenceEqual(due))
        {
            Fold();
            choices = due.ToList();
            var list = ListOf(RowsOf(choices.Count));
            list.Options = choices;
            current = list;
        }
        foreach (var list in byRows.Values) list.IsVisible = IsVisible && list == current;
        current.SelectedOption = selected >= 0 ? choices[selected] : null;
    }

    public void Fold()
    {
        if (current is { IsCollapsed: false }) current.Collapse(false);
    }

    private StringDropDownNode ListOf(int rows)
    {
        if (byRows.TryGetValue(rows, out var made)) return made;
        var list = new StringDropDownNode { MaxListOptions = MostRows, Size = Size, TextTooltip = tooltip };
        list.OnOptionSelected = choice => Picked?.Invoke(choices.IndexOf(choice));
        list.AttachNode(this);
        return byRows[rows] = list;
    }
}

// The Duty Finder's bar over its window. The game has the same gold one in every theme.
internal sealed class BarNode : SimpleNineGridNode
{
    public BarNode()
    {
        TexturePath = "ui/uld/ContentsFinderDisplay.tex";
        TextureCoordinates = new Vector2(1, 33);
        TextureSize = new Vector2(30, 30);
        TopOffset = BottomOffset = LeftOffset = RightOffset = 14;
    }
}

// A region's name in the bar, lit and dim like the Duty Finder's languages.
internal sealed class RegionNode : ButtonBase
{
    private const float Lit = 1f;
    private const float Dim = 0.3f;
    private const float Unavailable = 0.1f;

    private readonly TextNode label;

    public RegionNode(string name)
    {
        label = new TextNode
        {
            FontType = FontType.MiedingerMed, FontSize = 14, AlignmentType = AlignmentType.Left, TextColor = MenuColors.White, TextOutlineColor = MenuColors.Edge,
        };
        label.AttachNode(this);
        label.String = name;
        // The states of a button. None of them sets the label's alpha: that tells the regions apart.
        AddTimeline(new TimelineBuilder()
            .BeginFrameSet(1, 59)
            .AddLabelPair(1, 9, 1)
            .AddLabelPair(10, 19, 2)
            .AddLabelPair(20, 29, 3)
            .AddLabelPair(30, 39, 7)
            .AddLabelPair(40, 49, 6)
            .AddLabelPair(50, 59, 4)
            .EndFrameSet()
            .Build());
        label.AddTimeline(new TimelineBuilder()
            .AddFrameSetWithFrame(1, 19, 1, Vector2.Zero)
            .AddFrameSetWithFrame(20, 29, 20, new Vector2(0, 1))
            .AddFrameSetWithFrame(30, 59, 30, Vector2.Zero)
            .Build());
        InitializeComponentEvents();
    }

    public void Show(MenuRegion region)
    {
        label.Alpha = !region.Available ? Unavailable : region.Selected ? Lit : Dim;
        IsEnabled = region.Available;
    }

    protected override void OnSizeChanged()
    {
        base.OnSizeChanged();
        label.Size = Size;
    }
}

// The box the seconds are typed in.
//
// The game takes the number over when typing ends, and reads an empty box as 0. So the box is watched rather than
// asked to report: what was typed is still there after that.
internal sealed unsafe class SecondsNode : NumericInputNode
{
    private readonly NumberWatch watch = new();

    public SecondsNode()
    {
        Min = Configuration.MinCountdown;
        Max = Configuration.MaxCountdown;
        Step = 1;
        Component->WrapValue = false;
    }

    // The number to keep now, if it is a new one. leaving: typing ends here, whatever the box says.
    public int? Changed(int kept, bool leaving = false)
    {
        var changed = watch.Look(Component->IsActive, Component->EvaluatedString.ToString(), Value, kept, leaving);
        if (changed is null) PutBack(kept);
        return changed;
    }

    // Leaves what is being typed alone.
    public void PutBack(int seconds)
    {
        if (!Component->IsActive && Value != seconds) SetValueSilent(seconds);
    }

    public void Show(MenuCountdown countdown)
    {
        IsEnabled = countdown.On;
        AddButton.IsEnabled = countdown.On;
        SubtractButton.IsEnabled = countdown.On;
        PutBack(countdown.Seconds);
    }
}

// A small grey heading over its choices: side by side when they fit, else a dropdown. The nodes are
// made once and reused, whatever is selected.
internal sealed class OptionNodes
{
    public const float Height = 38;
    private const float HeadingHeight = 16;

    private readonly TextNode heading;
    private readonly List<RadioNode> radios = [];
    private readonly ChoiceListNode dropdown;
    private readonly float width;

    public OptionNodes(ResNode parent, MenuOption option, int inline, float width, Action<MenuOption, int> picked)
    {
        this.width = width;
        heading = new TextNode { FontSize = 12, TextColor = MenuColors.Heading, TextOutlineColor = MenuColors.Edge, Size = new Vector2(width, HeadingHeight) };
        heading.AttachNode(parent);
        for (var i = 0; i < inline; i++)
        {
            var index = i;
            var radio = new RadioNode { Size = new Vector2(48, RadioNode.RadioHeight), OnClick = () => picked(option, index) };
            radios.Add(radio);
            radio.AttachNode(parent);
        }
        dropdown = new ChoiceListNode { Size = new Vector2(width - 16, 24), Picked = index => picked(option, index) };
        dropdown.AttachNode(parent);
        Hide();
    }

    public void Hide()
    {
        heading.IsVisible = false;
        foreach (var radio in radios) radio.IsVisible = false;
        HideDropdown();
    }

    public void Show(MenuOptionGroup group, Vector2 at)
    {
        heading.IsVisible = true;
        heading.Position = at;
        heading.String = group.Heading;
        var asDropdown = group.AsDropdown || group.Choices.Count > radios.Count;
        var columns = ChoiceRow.Columns(group.Choices, width).ToList();
        for (var i = 0; i < radios.Count; i++)
        {
            var radio = radios[i];
            var shown = !asDropdown && i < group.Choices.Count;
            radio.IsVisible = shown;
            if (!shown) continue;
            radio.Position = at + new Vector2(columns[i].X, HeadingHeight + 2);
            radio.Size = new Vector2(columns[i].Width, RadioNode.RadioHeight);
            radio.Text = group.Choices[i];
            radio.Selected = i == group.Selected;
        }

        if (!asDropdown)
        {
            HideDropdown();
            return;
        }
        dropdown.IsVisible = true;
        dropdown.Position = at + new Vector2(12, HeadingHeight - 2);
        dropdown.Show(group.Choices, group.Selected);
    }

    private void HideDropdown()
    {
        dropdown.Fold();
        dropdown.IsVisible = false;
    }
}

// A line or a box of text to type in.
internal sealed unsafe class TypedNode : TextInputNode
{
    private const float LineHeight = 14;

    private readonly bool lines;
    private string text = "";

    public TypedNode(bool lines, Action<string> typed)
    {
        this.lines = lines;
        AutoSelectAll = false;
        OnInputReceived = now =>
        {
            text = now.ExtractText();
            typed(text);
        };
        if (!lines) return;
        // UNVERIFIED: which of these the game reads once the node stands. Return ends typing; long text wraps.
        TextInputFlags |= TextInputFlags.WordWrap | TextInputFlags.MultiLine;
        Component->ComponentTextData.Flags2 |= TextInputFlags2.WordWrap | TextInputFlags2.MultiLine;
        CurrentTextNode.TextFlags = TextFlags.MultiLine | TextFlags.WordWrap;
        CurrentTextNode.LineSpacing = (uint)LineHeight;
        PlaceholderTextNode.AlignmentType = AlignmentType.TopLeft;
        TextLimitsNode.AlignmentType = AlignmentType.BottomRight;
    }

    protected override void OnSizeChanged()
    {
        base.OnSizeChanged();
        if (!lines) return;
        // The hint where the typing starts, and the last line for the count of characters.
        PlaceholderTextNode.Position = CurrentTextNode.Position;
        CurrentTextNode.Size -= new Vector2(0, LineHeight);
        Component->ComponentTextData.MaxWidth = (uint)CurrentTextNode.Width;
        Component->ComponentTextData.MaxLine = (uint)(CurrentTextNode.Height / LineHeight);
    }

    // Leaves what is being typed alone, and with it the cursor.
    public void Show(string now, string hint, int maxChars)
    {
        MaxCharacters = maxChars;
        if (PlaceholderString.ExtractText() != hint) PlaceholderString = hint;
        if (now == text) return;
        text = now;
        SetValueSilent(now);
    }
}
