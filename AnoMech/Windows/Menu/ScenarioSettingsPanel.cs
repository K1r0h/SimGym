using System;
using System.Collections.Generic;
using System.Linq;
using AnoMech.Scenarios;

namespace AnoMech.Windows.Menu;

// The selected scenario's settings as the game-style window shows them: a full pull one phase at a
// time, and anything too long for the window in parts.
public sealed class ScenarioSettingsPanel(MenuModel model)
{
    // Wide enough for nearly all choices to lie open, and for two short settings side by side.
    private const float Width = 680;
    private const float Top = 40;
    private const float TabsHeight = 34;
    private const float FooterHeight = 56;
    private const float MaxContent = PanelView.MaxHeight - FooterHeight;

    private IScenario? shown;
    private int page;
    private int part;

    // False for a scenario that only draws its own settings.
    public bool Offered => model.Scenario is null or { Settings: not null };

    public PanelView View()
    {
        if (shown != model.Scenario)
        {
            shown = model.Scenario;
            page = part = 0;
        }
        if (model.Scenario is not { Settings: { } settings } scenario)
            return new("Scenario settings", Width, 90, [new(PanelKind.Text, "Pick a scenario in the main menu first.", 26, 46, Width - 52, 20)]);

        page = Math.Clamp(page, 0, settings.Pages.Count - 1);
        var header = Header(scenario, settings, out var top);
        var parts = PartsOf(settings.Pages[page], header, top);
        part = Math.Clamp(part, 0, parts.Count - 1);
        // As tall as its longest part, so the buttons that turn them stay put.
        var bottom = parts.Max(layout => layout.Bottom);
        return new($"{scenario.DisplayName()} settings", Width, bottom + FooterHeight,
            [.. header, .. parts[part].Items, .. Footer(settings, bottom, parts.Count)]);
    }

    private List<PanelItem> Header(IScenario scenario, ScenarioSettings settings, out float top)
    {
        var header = new PanelLayout(Top, Width);
        if (scenario is ScenarioChain chain) header.Choice("Start From", chain.Checkpoints, chain.Checkpoint, index => chain.Checkpoint = index, alwaysList: true);
        header.EndRow();
        top = header.Bottom;
        var items = header.Items.ToList();
        if (settings.Pages.Count < 2) return items;

        const float left = 18;
        const float right = Width - 16;
        var width = (right - left) / settings.Pages.Count;
        for (var i = 0; i < settings.Pages.Count; i++)
        {
            var (index, tab) = (i, settings.Pages[i]);
            var forced = tab.Forced.Count;
            items.Add(new(PanelKind.Tab, forced > 0 ? $"{tab.Name} ({forced})" : tab.Name, left + i * width, top + 5, width, 24)
            {
                Selected = i == page,
                // Which end of the row it is.
                Value = i == 0 ? -1 : i == settings.Pages.Count - 1 ? 1 : 0,
                Act = _ => (page, part) = (index, 0),
            });
        }
        items.Add(new(PanelKind.TabFrame, "", left - 2, top + 2, right - left + 5, 29));
        top += TabsHeight;
        return items;
    }

    private static List<PanelLayout> PartsOf(SettingsPage page, IReadOnlyList<PanelItem> header, float top)
    {
        var parts = new List<PanelLayout> { new(top, Width) };
        var sections = page.Shown.GroupBy(setting => setting.Section).ToList();
        // A lone one is what the window's title says already.
        foreach (var section in sections) Add(sections.Count > 1 ? section.Key : "", section.ToList());
        return parts;

        // Whole on this part or the next, else split.
        void Add(string title, List<ScenarioSetting> settings)
        {
            if (!Fits(parts[^1], header, title, settings) && parts[^1].Items.Count > 0) parts.Add(new(top, Width));
            if (settings.Count == 1 || Fits(parts[^1], header, title, settings))
            {
                Lay(parts[^1], title, settings);
                return;
            }
            var half = settings.Count / 2;
            Add(title, settings[..half]);
            Add(title, settings[half..]);
        }
    }

    private static bool Fits(PanelLayout into, IReadOnlyList<PanelItem> header, string title, IEnumerable<ScenarioSetting> section)
    {
        var trial = into.Copy();
        Lay(trial, title, section);
        return trial.Bottom <= MaxContent && header.Concat(trial.Items).GroupBy(item => item.Kind).All(kind => kind.Count() <= PanelView.Room(kind.Key));
    }

    private static void Lay(PanelLayout layout, string title, IEnumerable<ScenarioSetting> section)
    {
        layout.Group(title);
        foreach (var setting in section)
            layout.Choice(setting.Heading == title ? "" : setting.Heading, setting.Choices, setting.Selected, index => setting.Selected = index);
    }

    private IEnumerable<PanelItem> Footer(ScenarioSettings settings, float top, int parts)
    {
        var forced = settings.ForcedCount;
        var tooltip = string.Join('\n', settings.Pages.SelectMany(each => each.Forced.Select(setting => NameOf(each, setting))));
        const float reset = Width - PanelLayout.Left - 144;
        var box = reset - PanelLayout.Left - (parts > 1 ? 70 : 8);
        yield return new(PanelKind.Box, "", PanelLayout.Left, top + 9, box, 30);
        yield return new(forced > 0 ? PanelKind.Note : PanelKind.Text,
            forced switch { 0 => "Nothing forced", 1 => "1 setting forced", _ => $"{forced} settings forced" },
            PanelLayout.Left + 10, top + 14, box - 20, 20) { Tooltip = tooltip };
        if (parts > 1)
        {
            yield return new(PanelKind.Previous, "", reset - 64, top + 10, 28, 28) { Enabled = part > 0, Tooltip = "Back", Act = _ => part-- };
            yield return new(PanelKind.Next, "", reset - 34, top + 10, 28, 28) { Enabled = part < parts - 1, Tooltip = "More settings", Act = _ => part++ };
        }
        yield return new(PanelKind.Button, "Reset all", reset, top + 10, 144, 28)
            { Enabled = forced > 0, Tooltip = "Puts every setting back to its first choice, in all phases.", Act = _ => settings.Reset() };
    }

    private static string NameOf(SettingsPage page, ScenarioSetting setting)
    {
        string[] path = [page.Name, setting.Section, setting.Heading == setting.Section ? "" : setting.Heading];
        var choice = setting.Selected >= 0 ? setting.Choices[setting.Selected] : "set elsewhere";
        return $"{string.Join(", ", path.Where(name => name.Length > 0))}: {choice}";
    }
}
