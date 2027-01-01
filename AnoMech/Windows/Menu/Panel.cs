using System;
using System.Collections.Generic;
using System.Linq;

namespace AnoMech.Windows.Menu;

public enum PanelKind { Box, TabFrame, Title, Heading, Text, Note, Small, Radio, Tab, Check, Number, Button, Previous, Next, TextLine, TextBox, Dropdown }

// One thing in a settings window, with where it goes in the window's own units.
public sealed record PanelItem(PanelKind Kind, string Text, float X, float Y, float Width, float Height)
{
    public bool Selected { get; init; }
    public bool Enabled { get; init; } = true;
    public string Tooltip { get; init; } = "";
    // A dropdown's.
    public IReadOnlyList<string> Choices { get; init; } = [];
    // The number, or the dropdown's picked index.
    public int Value { get; init; }
    public (int Min, int Max, int Step) Range { get; init; }
    // Gets the new number, the picked index, or 0 and 1 for a check; anything for the rest.
    public Action<int>? Act { get; init; }
    // Gets the new text of a TextLine or TextBox, whose Text is what is typed there.
    public Action<string>? Typed { get; init; }
    // What an empty one says, and how much fits in it.
    public string Hint { get; init; } = "";
    public int MaxChars { get; init; }

    public string Signature => string.Join(',', Kind, Text, X, Y, Width, Height, Selected, Enabled, Tooltip, Hint, Value, Range, string.Join('/', Choices));
}

// Everything a settings window shows, worked out without it.
public sealed record PanelView(string Title, float Width, float Height, IReadOnlyList<PanelItem> Items)
{
    // The main menu's.
    public const float MaxHeight = 698;
    // The window makes its nodes once, this many of each kind.
    public static int Room(PanelKind kind) => kind switch
    {
        PanelKind.Heading => 24,
        PanelKind.Small => 40,
        PanelKind.Radio => 80,
        PanelKind.Check => 16,
        PanelKind.Dropdown => 12,
        PanelKind.Title or PanelKind.Tab => 8,
        PanelKind.Button => 6,
        PanelKind.Number => 4,
        _ => 2,
    };

    public string Signature => string.Join('|', Items.Select(item => item.Signature).Prepend($"{Title},{Width},{Height}"));
}

// How a row of choices in the main menu shares out its width.
internal static class ChoiceRow
{
    // The round mark, counted in characters.
    private const int MarkChars = 3;
    // As many characters as one row has room for, the marks counted in.
    private const int RowChars = 58;
    private const int MaxChoices = 9;
    private const float Indent = 12;
    private const float MaxColumn = 150;

    private static int CharsOf(IReadOnlyList<string> choices) => choices.Sum(choice => choice.Length + MarkChars);
    public static bool Fits(IReadOnlyList<string> choices) => choices.Count <= MaxChoices && CharsOf(choices) <= RowChars;

    // Each choice gets room by the length of its text.
    public static IEnumerable<(float X, float Width)> Columns(IReadOnlyList<string> choices, float width)
    {
        var charWidth = (width - Indent) / CharsOf(choices);
        var x = Indent;
        foreach (var choice in choices)
        {
            var column = MathF.Min(MaxColumn, (choice.Length + MarkChars) * charWidth);
            yield return (x, column - 4);
            x += column;
        }
    }
}

// How wide a text comes out in the game's own font, which nothing can measure before the window exists.
public static class TextWidth
{
    // Size 14, from the space to the tilde.
    private static readonly byte[] Widths =
    [
        4, 4, 6, 8, 9, 11, 10, 4, 6, 6, 4, 9, 4, 5, 4, 7, 9, 9, 9, 9, 9, 9, 9, 9, 9, 9, 5, 5, 9, 9, 9, 8,
        13, 10, 9, 10, 11, 8, 8, 11, 11, 4, 4, 10, 8, 13, 11, 12, 9, 12, 10, 8, 8, 11, 10, 14, 10, 10, 10, 6, 7, 6, 8, 7,
        7, 8, 9, 8, 9, 9, 5, 9, 9, 4, 4, 8, 4, 14, 9, 9, 9, 9, 6, 7, 5, 9, 8, 13, 8, 8, 7, 6, 5, 6, 7,
    ];

    private const float SmallScale = 0.92f;

    public static float Of(string text) => text.Sum(Of);
    private static float Of(char c) => c - ' ' is >= 0 and var at && at < Widths.Length ? Widths[at] : 14;
    // Size 12.
    public static float Small(string text) => MathF.Ceiling(Of(text) * SmallScale);

    // As much of it as fits in size 12.
    public static string Cut(string text, float width)
    {
        if (Small(text) <= width) return text;
        while (text.Length > 0 && Small(text + "...") > width) text = text[..^1];
        return text + "...";
    }

    // In size 12, broken between words where it can.
    public static IEnumerable<string> Wrap(string text, float width)
    {
        foreach (var line in text.Split('\n'))
        {
            var start = 0;
            var space = -1;
            var used = 0f;
            for (var i = 0; i < line.Length; i++)
            {
                used += Of(line[i]) * SmallScale;
                if (used > width - 1 && i > start)
                {
                    var end = space > start ? space + 1 : i;
                    yield return line[start..end];
                    start = end;
                    used = line[start..(i + 1)].Sum(Of) * SmallScale;
                }
                if (line[i] == ' ') space = i;
            }
            yield return line[start..];
        }
    }
}

// Puts settings under one another, two side by side where both have the room.
internal sealed class PanelLayout(float top, float windowWidth)
{
    public const float Left = 14;
    private const float Indent = 12;
    private const float TitleHeight = 20;
    private const float HeadingHeight = 16;
    private const float RowHeight = 24;
    private const float GroupGap = 5;
    private const float Mark = 20;
    private const float MinGap = 10;
    private const float MaxGap = 24;
    private const float ColumnGap = 20;

    // Need: the least width it can do with. Make: its items for the spot and width it gets.
    private sealed record Cell(float Need, float Height, Func<float, float, float, IEnumerable<PanelItem>> Make);

    private readonly List<PanelItem> items = [];
    private readonly List<Cell> row = [];
    private float rowTop = top;

    private float Full => windowWidth - 2 * Left;
    private float Right => windowWidth - Left;

    public float Bottom => rowTop + (row.Count > 0 ? row.Max(cell => cell.Height) : 0);
    public IReadOnlyList<PanelItem> Items => [.. items, .. RowItems()];

    public PanelLayout Copy()
    {
        var copy = new PanelLayout(rowTop, windowWidth);
        copy.items.AddRange(items);
        copy.row.AddRange(row);
        return copy;
    }

    private void Add(Cell cell)
    {
        if (row.Count > 1 || row.Count == 1 && row[0].Need + ColumnGap + cell.Need > Full) EndRow();
        row.Add(cell);
    }

    public void EndRow()
    {
        items.AddRange(RowItems());
        rowTop = Bottom;
        row.Clear();
    }

    // The second one starts in the middle, or as far left of it as it has to.
    private IEnumerable<PanelItem> RowItems()
    {
        if (row.Count == 0) return [];
        if (row.Count == 1) return row[0].Make(Left, rowTop, Full);
        var second = MathF.Max(MathF.Min(Left + Full / 2, Right - row[1].Need), Left + row[0].Need + ColumnGap);
        return [.. row[0].Make(Left, rowTop, second - ColumnGap - Left), .. row[1].Make(second, rowTop, Right - second)];
    }

    public void Group(string title)
    {
        EndRow();
        if (items.Count > 0) rowTop += GroupGap;
        if (title.Length == 0) return;
        items.Add(new(PanelKind.Title, title, Left, rowTop, Full, TitleHeight - 2));
        rowTop += TitleHeight;
    }

    // heading: empty right under a title that says it already, where it has the row to itself.
    public void Choice(string heading, IReadOnlyList<string> choices, int selected, Action<int> pick, string tooltip = "", bool alwaysList = false)
    {
        var under = heading.Length > 0 ? HeadingHeight : 0;
        var headingNeed = TextWidth.Small(heading);
        var radiosNeed = Indent + choices.Sum(choice => Mark + TextWidth.Of(choice)) + (choices.Count - 1) * MinGap;
        var radios = !alwaysList && radiosNeed <= Full;
        var need = radios ? radiosNeed : Indent + choices.Max(TextWidth.Small) + 40;
        Add(new(MathF.Max(headingNeed, need), under + RowHeight - 2, (x, y, width) => [.. Heading(heading, x, y, width), .. Controls(x + Indent, y + under, width - Indent)]));
        if (heading.Length == 0) EndRow();

        IEnumerable<PanelItem> Controls(float x, float y, float width)
        {
            if (!radios)
            {
                yield return new(PanelKind.Dropdown, "", x, y - 2, MathF.Min(width, need - Indent + 20), 24) { Choices = choices, Value = selected, Tooltip = tooltip, Act = pick };
                yield break;
            }
            var gap = MathF.Min(MaxGap, MinGap + (width - (radiosNeed - Indent)) / Math.Max(1, choices.Count - 1));
            for (var i = 0; i < choices.Count; i++)
            {
                var choice = i;
                var wide = Mark + TextWidth.Of(choices[i]);
                yield return new(PanelKind.Radio, choices[i], x, y + 2, wide, 16) { Selected = i == selected, Tooltip = tooltip, Act = _ => pick(choice) };
                x += wide + gap;
            }
        }
    }

    private static IEnumerable<PanelItem> Heading(string text, float x, float y, float width)
        => text.Length > 0 ? [new(PanelKind.Heading, text, x, y, width, HeadingHeight)] : [];

    public void Check(string label, bool on, Action<bool> set, string tooltip = "", bool enabled = true)
    {
        var wide = Mark + TextWidth.Of(label) + 4;
        Add(new(Indent + wide, RowHeight, (x, y, _) =>
            [new(PanelKind.Check, label, x + Indent, y + 2, wide, 20) { Selected = on, Tooltip = tooltip, Enabled = enabled, Act = value => set(value != 0) }]));
    }

    public void Number(string heading, int value, (int Min, int Max, int Step) range, Action<int> set, string tooltip = "", bool enabled = true)
        => Add(new(MathF.Max(TextWidth.Small(heading), Indent + 120), HeadingHeight + 30, (x, y, width) =>
        [
            .. Heading(heading, x, y, width),
            new(PanelKind.Number, "", x + Indent, y + HeadingHeight, 120, 28) { Value = value, Range = range, Tooltip = tooltip, Enabled = enabled, Act = set },
        ]));

    public void Button(string label, Action click, string tooltip = "")
        => Add(new(Indent + ButtonWidth, 32, (x, y, _) => [new(PanelKind.Button, label, x + Indent, y + 2, ButtonWidth, 28) { Tooltip = tooltip, Act = _ => click() }]));

    private const float ButtonWidth = 200;
}
