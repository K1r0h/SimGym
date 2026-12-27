using AnoMech.Windows.Menu;

namespace AnoMech.Tests.Windows;

internal static class PanelChecks
{
    private const float Edge = 14;

    // Nothing cut off, nothing over anything else, and nodes enough to show it all.
    public static void AssertLaidOut(PanelView view)
    {
        Assert.That(view.Height, Is.LessThanOrEqualTo(PanelView.MaxHeight), view.Title);
        foreach (var kind in view.Items.GroupBy(item => item.Kind)) Assert.That(kind.Count(), Is.LessThanOrEqualTo(PanelView.Room(kind.Key)), $"{kind.Key}");
        foreach (var item in view.Items)
        {
            Assert.That(item.X, Is.GreaterThanOrEqualTo(Edge), $"{item}");
            Assert.That(item.X + item.Width, Is.LessThanOrEqualTo(view.Width - Edge + 2), $"{item}");
            Assert.That(TextNeed(item), Is.LessThanOrEqualTo(item.Width), $"{item}");
            Assert.That(item.Y + item.Height, Is.LessThanOrEqualTo(view.Height - 6), $"{item}");
        }
        var solid = view.Items.Where(item => item.Kind is not (PanelKind.Box or PanelKind.TabFrame)).ToList();
        for (var i = 0; i < solid.Count; i++)
            foreach (var other in solid.Skip(i + 1))
                Assert.That(Overlap(solid[i], other), Is.False, $"{solid[i]} and {other}");
    }

    private static float TextNeed(PanelItem item) => item.Kind switch
    {
        PanelKind.Radio or PanelKind.Check => 20 + TextWidth.Of(item.Text),
        PanelKind.Button => 32 + TextWidth.Of(item.Text),
        PanelKind.Tab => 8 + TextWidth.Of(item.Text),
        PanelKind.Heading or PanelKind.Small => TextWidth.Small(item.Text),
        PanelKind.TextLine or PanelKind.TextBox => 16 + TextWidth.Small(item.Hint),
        PanelKind.Dropdown => 32 + item.Choices.Max(TextWidth.Small),
        _ => TextWidth.Of(item.Text),
    };

    // A dropdown's frame is let into the heading over it, as in the main menu.
    private static bool Overlap(PanelItem a, PanelItem b)
        => a.X + 0.01f < b.X + b.Width && b.X + 0.01f < a.X + a.Width && a.Y + 2.01f < b.Y + b.Height && b.Y + 2.01f < a.Y + a.Height;

    public static PanelItem Item(this PanelView view, PanelKind kind, string text) => view.Items.Single(item => item.Kind == kind && item.Text == text);

    // The control under a heading: its radios, or its dropdown or number.
    public static IReadOnlyList<PanelItem> Under(this PanelView view, string heading)
    {
        var at = view.Items.ToList().FindIndex(item => item.Kind is PanelKind.Heading or PanelKind.Title && item.Text == heading);
        Assert.That(at, Is.GreaterThanOrEqualTo(0), heading);
        return view.Items.Skip(at + 1).TakeWhile(item => item.Kind is PanelKind.Radio or PanelKind.Dropdown or PanelKind.Number).ToList();
    }

    public static void Pick(this PanelView view, string heading, string choice)
    {
        var controls = view.Under(heading);
        if (controls is [{ Kind: PanelKind.Dropdown } list]) list.Act!(list.Choices.ToList().IndexOf(choice));
        else controls.Single(radio => radio.Text == choice).Act!(0);
    }
}
