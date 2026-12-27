using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Windows.Menu;
using FFXIVClientStructs.FFXIV.Component.GUI;
using KamiToolKit.Core.Enums;
using KamiToolKit.Core.Primitives;
using KamiToolKit.UI.Nodes;
using KamiToolKit.UI.Nodes.Components;
using KamiToolKit.UI.Nodes.Simplified;

namespace AnoMech.Windows.Native;

// Shows a PanelView: a fixed stock of nodes of every kind, handed out to the view's items in order.
internal sealed unsafe class PanelAddon(Action<Action> queue, Func<(WindowBounds? Main, IReadOnlyList<WindowBounds> Others)> around) : WindowAddon
{
    private readonly List<IStock> stocks = [];
    private string? shownSignature;

    protected override void Forget()
    {
        shownSignature = null;
        stocks.Clear();
    }

    protected override void Build()
    {
        Place();
        Stock<InsetNode>(PanelKind.Box, _ => new InsetNode(), (_, _) => { });
        Stock<SwitchPartNode>(PanelKind.Tab, click => new SwitchPartNode { OnClick = () => click(0) }, (node, item) =>
        {
            node.Part = item.Value switch { < 0 => SwitchPart.Left, > 0 => SwitchPart.Right, _ => SwitchPart.Middle };
            node.Text = item.Text;
            node.Selected = item.Selected;
        });
        Stock<SwitchFrameNode>(PanelKind.TabFrame, _ => new SwitchFrameNode(), (_, _) => { });
        StockText(PanelKind.Title, 14, MenuColors.JobName);
        StockText(PanelKind.Heading, 12, MenuColors.Heading);
        StockText(PanelKind.Text, 14, MenuColors.Text);
        StockText(PanelKind.Note, 14, MenuColors.Note);
        StockText(PanelKind.Small, 12, MenuColors.Text);
        Stock<RadioNode>(PanelKind.Radio, click => new RadioNode { OnClick = () => click(0) }, (node, item) =>
        {
            node.Text = item.Text;
            node.Selected = item.Selected;
            node.IsEnabled = item.Enabled;
        });
        Stock<CheckboxNode>(PanelKind.Check, click => new CheckboxNode { Size = new Vector2(200, 20), OnChecked = on => click(on ? 1 : 0) }, (node, item) =>
        {
            node.String = item.Text;
            if (node.IsChecked != item.Selected) node.SetValueSilent(item.Selected);
            node.IsEnabled = item.Enabled;
        });
        Stock<NumericInputNode>(PanelKind.Number, click => new NumericInputNode { OnValueUpdate = value => click(value) }, (node, item) =>
        {
            node.Min = item.Range.Min;
            node.Max = item.Range.Max;
            node.Step = item.Range.Step;
            if (node.Value != item.Value) node.SetValueSilent(item.Value);
            node.IsEnabled = item.Enabled;
        });
        Stock<TextButtonNode>(PanelKind.Button, click => new TextButtonNode { OnClick = () => click(0) }, (node, item) =>
        {
            node.String = item.Text;
            node.IsEnabled = item.Enabled;
        });
        StockRound(PanelKind.Previous, CircleButtonIcon.LeftArrow);
        StockRound(PanelKind.Next, CircleButtonIcon.RightArrow);
        StockTyped(PanelKind.TextLine, lines: false);
        StockTyped(PanelKind.TextBox, lines: true);
        // Last, so an open list lies over everything else.
        Stock<ChoiceListNode>(PanelKind.Dropdown, click => new ChoiceListNode { Picked = click }, (node, item) => node.Show(item.Choices, item.Value), node => node.Fold());
    }

    private void StockText(PanelKind kind, uint size, Vector4 color)
        => Stock<TextNode>(kind, _ => new TextNode { FontSize = size, TextColor = color, TextOutlineColor = MenuColors.Edge, AlignmentType = AlignmentType.Left },
            (node, item) => node.String = item.Text);

    private void StockRound(PanelKind kind, CircleButtonIcon icon)
        => Stock<CircleButtonNode>(kind, click => new CircleButtonNode { Icon = icon, OnClick = () => click(0) }, (node, item) => node.IsEnabled = item.Enabled);

    private void Stock<T>(PanelKind kind, Func<Action<int>, T> make, Action<T, PanelItem> fill, Action<T>? putAway = null) where T : NodeBase
        => stocks.Add(new Stock<T>(this, kind, use => make(value => use(item =>
        {
            shownSignature = null;
            item.Act?.Invoke(value);
        })), fill, putAway, queue));

    private void StockTyped(PanelKind kind, bool lines)
        => stocks.Add(new Stock<TypedNode>(this, kind, use => new TypedNode(lines, text => use(item => item.Typed?.Invoke(text))),
            (node, item) => node.Show(item.Text, item.Hint, item.MaxChars), null, queue));

    // The library has put it where it was last closed, or in the middle of the screen the first time.
    private void Place()
    {
        var screen = new Vector2(AtkStage.Instance()->ScreenSize.Width, AtkStage.Instance()->ScreenSize.Height);
        var at = new Vector2(InternalAddon->X, InternalAddon->Y);
        var middle = screen / 2 - Size / 2;
        var never = Vector2.Distance(at, middle) < 2;
        var (main, others) = around();
        SetWindowPosition(WindowPlacement.Of(Size * InternalAddon->Scale, screen, never ? null : at, main, others));
    }

    public void Show(PanelView view)
    {
        if (view.Signature is var signature && signature == shownSignature) return;
        shownSignature = signature;

        if (Title.ToString() != view.Title) Title = view.Title;
        if (Size != new Vector2(view.Width, view.Height))
        {
            SetWindowSize(view.Width, view.Height);
            KeepOnScreen();
        }
        foreach (var stock in stocks) stock.Show(view.Items);
        InternalAddon->UpdateCollisionNodeList(false);
    }

    private void KeepOnScreen()
    {
        var lowest = AtkStage.Instance()->ScreenSize.Height - Size.Y * InternalAddon->Scale;
        if (InternalAddon->Y > lowest) SetWindowPosition(new Vector2(InternalAddon->X, MathF.Max(0, lowest)));
    }
}

internal interface IStock
{
    void Show(IReadOnlyList<PanelItem> items);
}

// The nodes of one kind.
internal sealed class Stock<T> : IStock where T : NodeBase
{
    private readonly PanelKind kind;
    private readonly Action<T, PanelItem> fill;
    private readonly Action<T>? putAway;
    private readonly List<T> nodes = [];
    private readonly PanelItem?[] shown;

    // make gets what the node calls when it is used.
    public Stock(NativeAddon addon, PanelKind kind, Func<Action<Action<PanelItem>>, T> make, Action<T, PanelItem> fill, Action<T>? putAway, Action<Action> queue)
    {
        this.kind = kind;
        this.fill = fill;
        this.putAway = putAway;
        shown = new PanelItem?[PanelView.Room(kind)];
        for (var i = 0; i < shown.Length; i++)
        {
            var index = i;
            var node = make(use =>
            {
                // What it stood for when it was clicked: by the time the click runs it can stand for something else.
                if (shown[index] is not { } item) return;
                queue(() => use(item));
            });
            node.IsVisible = false;
            nodes.Add(node);
            addon.AddNode(node);
        }
    }

    public void Show(IReadOnlyList<PanelItem> items)
    {
        var due = items.Where(item => item.Kind == kind).ToList();
        if (due.Count > nodes.Count) throw new InvalidOperationException($"{due.Count} {kind} items, room for {nodes.Count}");
        for (var i = 0; i < nodes.Count; i++)
        {
            var node = nodes[i];
            if (i >= due.Count)
            {
                shown[i] = null;
                putAway?.Invoke(node);
                node.IsVisible = false;
                continue;
            }
            var item = due[i];
            // Not while it is filled: a node may report the value it is given.
            shown[i] = null;
            // Only when they change: it goes on while the player types in one.
            if (node.Position != new Vector2(item.X, item.Y)) node.Position = new Vector2(item.X, item.Y);
            if (node.Size != new Vector2(item.Width, item.Height)) node.Size = new Vector2(item.Width, item.Height);
            node.TextTooltip = item.Tooltip;
            fill(node, item);
            node.IsVisible = true;
            shown[i] = item;
        }
    }
}
