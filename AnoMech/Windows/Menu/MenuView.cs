using System;
using System.Collections.Generic;
using System.Linq;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Party;
using AnoMech.Scenarios;

namespace AnoMech.Windows.Menu;

// What the game and the run look like this moment.
public sealed record MenuFacts
{
    public SessionStatus Status { get; init; }
    public bool InInstance { get; init; }
    public bool InInn { get; init; }
    public IScenario? ActiveScenario { get; init; }
    public (SessionStatus Status, bool Ended, IScenario Scenario, IReadOnlyList<RunIssue> Issues, IReadOnlyList<CheckResult> Checks)? LastRun { get; init; }
    public string? StartRefusal { get; init; }
    public bool Waiting { get; init; }
    public bool GodMode { get; init; }
    public bool AutoRestart { get; init; }
    public bool AutoDisableAutoRestart { get; init; }
    public int Streak { get; init; }
    public bool Compact { get; init; }
    public float? PullsIn { get; init; }
    public bool CanPause { get; init; }
    public bool Held { get; init; }
    public float? ResumesIn { get; init; }
    public bool WasPaused { get; init; }

    public bool RunActive => Status >= SessionStatus.Running;
    public bool RunLive => RunSummary.IsLive(Status);
}

public enum MenuRowKind { Scenario, Phase, Fight, Expansion }

// Kind Phase: the phase's own row, which plays its full phase (Scenario null while it has none) and
// opens into its mechanics.
public sealed record MenuRow(MenuRowKind Kind, string Label, string Info, int Depth, IScenario? Scenario, string? Folder, bool Open)
{
    public IZone? Zone { get; init; }
    public Expansion? Expansion { get; init; }
    public bool Folds => Folder != null || Kind is MenuRowKind.Fight or MenuRowKind.Expansion;
}

public sealed record MenuCategory(DutyCategory Category, string Title, bool Selected, bool Enabled);

public enum MenuOption { Strategy, Role, StartFrom, Waymarks }

// AsDropdown: the choices don't fit side by side, or the option is a list in every fight.
public sealed record MenuOptionGroup(MenuOption Option, string Heading, IReadOnlyList<string> Choices, int Selected, bool AsDropdown);

// Available: the scenario has strats for it.
public sealed record MenuRegion(string Name, bool Available, bool Selected);

public sealed record MenuCountdown(bool On, int Seconds);

public sealed record MenuButton(string Label, bool Enabled, string? Tooltip = null);

public sealed record MenuCheck(bool Visible, bool Enabled, bool Checked, string Tooltip);

// Everything the game-style window shows, worked out without it.
public sealed record MenuView
{
    public required IReadOnlyList<MenuCategory> Categories { get; init; }
    public required string CategoryTitle { get; init; }
    public required IReadOnlyList<MenuRow> Rows { get; init; }
    public required int SelectedRow { get; init; }
    public required IReadOnlyList<MenuOptionGroup> Options { get; init; }
    public required MenuOptionGroup? Waymarks { get; init; }
    // All of them in their fixed order; empty for a scenario without any.
    public required IReadOnlyList<MenuRegion> Regions { get; init; }
    // Null for a scenario that never counts down.
    public required MenuCountdown? Countdown { get; init; }
    public required string StatusLine { get; init; }
    public required RunTone Tone { get; init; }
    public required IReadOnlyList<string> Notes { get; init; }
    public required MenuButton Start { get; init; }
    // Stop while a run plays, else Leave.
    public required MenuButton Stop { get; init; }
    public required bool StopsRun { get; init; }
    // Null while no run plays.
    public required MenuButton? Pause { get; init; }
    public required MenuCheck Solo { get; init; }
    public required MenuCheck GodMode { get; init; }
    public required MenuCheck AutoRestart { get; init; }
    public required string Streak { get; init; }
    public required PartyRole? Role { get; init; }
    public required bool CanMultiplayer { get; init; }
    public required bool CanCompact { get; init; }
    public required bool Compact { get; init; }

    public static MenuView Of(MenuModel model, MenuFacts facts)
    {
        // Switching scenarios inside a loaded zone skips the zone reload, so another zone's
        // scenario would run on the wrong territory.
        var locked = facts.InInstance && model.Scenario != null;
        var lockedTo = locked ? model.Scenario!.Phase.Zone : null;
        var category = lockedTo?.Category ?? model.Category;
        var rows = RowsOf(model, category, lockedTo);
        var (label, tone) = RunSummary.Of(facts.LastRun?.Status, facts.LastRun?.Ended ?? false, facts.LastRun?.Scenario == model.Scenario, facts.RunActive);
        if (facts.PullsIn is { } left) label = $"Pull in {MathF.Ceiling(left):F0}";
        else if (facts.ResumesIn is { } back) label = $"Back in {MathF.Ceiling(back):F0}";
        else if (facts.Held) label = "Paused";
        // So a run with a breather in it isn't mistaken for a full one.
        else if (facts.WasPaused && label != "Idle") label += " (paused)";
        var restart = facts.ActiveScenario is { } active && active == model.Scenario;
        return new()
        {
            Categories = model.Categories.Select(it => new MenuCategory(it, it.Title(), it == category, !locked || it == category)).ToList(),
            CategoryTitle = category.Title(),
            Rows = rows,
            SelectedRow = rows.ToList().FindIndex(row => row.Scenario != null && row.Scenario == model.Scenario),
            Options = OptionsOf(model),
            Waymarks = model.HasWaymarkChoice
                ? Group(MenuOption.Waymarks, "Waymarks", model.Scenario!.Phase.Zone.WaymarkPresets.Select(preset => preset.Name).ToList(), model.Waymark)
                : null,
            Regions = model.StratGroups is { Count: > 0 } groups
                ? MenuModel.RegionOrder.Select(region => new MenuRegion(region, groups.Contains(region), region == model.StratGroup)).ToList()
                : [],
            Countdown = model.Scenario?.StartsAfterPull is null ? null : new(model.CountdownOn, model.CountdownLength),
            StatusLine = model.Scenario is { } scenario ? $"{scenario.DisplayName()}: {label}" : "Select a scenario",
            Tone = tone,
            Notes = NotesOf(model, facts),
            Start = new(facts.Waiting ? "Waiting to start..." : restart ? "Restart" : "Start", facts.StartRefusal == null, facts.StartRefusal),
            Stop = new(facts.RunLive ? "Stop" : "Leave", facts.RunLive || facts.InInstance),
            StopsRun = facts.RunLive,
            Pause = facts.RunLive
                ? new(facts.Held && facts.ResumesIn is null ? "Resume" : "Pause", facts.Held || facts.CanPause, "Stops the fight where it is, with your cooldowns, combo and buffs. Resume puts you back where you were.")
                : null,
            Solo = new(model.Scenario is { SupportsSolo: true }, !facts.RunLive, model.SoloMode,
                facts.RunLive ? "Stop the current scenario before changing the run mode." : "Run without simulated party members or party AI."),
            GodMode = new(true, true, facts.GodMode, "Nobody goes down; what would have killed is still listed as a mistake."),
            AutoRestart = new(true, true, facts.AutoRestart, facts.AutoDisableAutoRestart
                ? "Restart the same scenario immediately after a successful run. A failed run turns this back off."
                : $"Restart the same scenario after every run, failed or not (Settings: {PluginSettings.StopRestartLabel} is off)."),
            Streak = $"Streak: {facts.Streak}",
            Role = model.RoleOverride,
            CanMultiplayer = facts is { InInn: true, InInstance: false },
            CanCompact = facts.InInstance,
            Compact = facts.Compact,
        };
    }

    // From this many fights on, a category sorts them under their expansions. Fewer are just a list, oldest first.
    public const int FightsToSort = 6;

    // The category's fights. lockedTo: a stay shows its own fight alone,
    // unfolded. What Start would run stays in sight, whatever is folded above it.
    private static List<MenuRow> RowsOf(MenuModel model, DutyCategory category, IZone? lockedTo)
    {
        var rows = new List<MenuRow>();
        // A selected fight the menu doesn't offer shows as well.
        var selected = model.Scenario?.Phase.Zone;
        var zones = lockedTo is { } only ? [only] : model.Zones.Append(selected).OfType<IZone>().Distinct().Where(zone => zone.Category == category).ToList();
        var sorted = zones.Count >= FightsToSort;
        foreach (var fights in zones.GroupBy(zone => zone.Expansion).OrderBy(group => group.Key))
        {
            var open = !sorted || model.IsExpansionOpen(category, fights.Key);
            if (sorted) rows.Add(new(MenuRowKind.Expansion, fights.Key.ToString(), $"Lv. {fights.Key.Level()}", 0, null, null, open) { Expansion = fights.Key });
            foreach (var zone in fights)
            {
                var unfolded = lockedTo != null || model.OpenZone == zone;
                // Folded away it still names the fight of the selected row under it.
                if (open || zone == selected) rows.Add(new(MenuRowKind.Fight, zone.Name, "", sorted ? 1 : 0, null, null, unfolded) { Zone = zone });
                var inside = FightRows(model, zone, sorted ? 2 : 1);
                rows.AddRange(open && unfolded ? inside : inside.Where(row => row.Scenario != null && row.Scenario == model.Scenario));
            }
        }
        return rows;
    }

    private static List<MenuRow> FightRows(MenuModel model, IZone zone, int depth)
    {
        var menu = model.MenuOf(zone);
        var rows = menu.Flat.Select(entry => RowOf(entry, depth)).ToList();
        foreach (var phase in menu.Phases)
        {
            var open = model.IsFolderOpen(phase.Key);
            var folder = phase.Mechanics.Count > 0 ? phase.Key : null;
            rows.Add(new(MenuRowKind.Phase, phase.Title, CountOf(phase.Mechanics.Count), depth, phase.Full?.Scenario, folder, open));
            // A closed folder still shows the selected mechanic, so what Start would run is never hidden.
            rows.AddRange(phase.Mechanics.Where(entry => open || entry.Scenario == model.Scenario).Select(entry => RowOf(entry, depth + 1)));
        }
        return rows;
    }

    private static MenuRow RowOf(MenuEntry entry, int depth)
        => new(MenuRowKind.Scenario, entry.Label, entry.Scenario is ScenarioChain { Checkpoint: > 0 } chain ? $"from {chain.Checkpoints[chain.Checkpoint]}" : "",
            depth, entry.Scenario, null, false);

    private static string CountOf(int mechanics) => mechanics switch
    {
        0 => "",
        1 => "1 mechanic",
        _ => $"{mechanics} mechanics",
    };

    private static List<MenuOptionGroup> OptionsOf(MenuModel model)
    {
        var options = new List<MenuOptionGroup>();
        if (model.Scenario is not { } scenario) return options;
        if (scenario is ScenarioChain chain) options.Add(Group(MenuOption.StartFrom, "Start From", chain.Checkpoints, chain.Checkpoint, alwaysList: true));
        if (model.HasStratChoice)
        {
            var strats = model.StratsInGroup;
            // A single one is no choice; the region already says it.
            if (strats.Count > 1)
                options.Add(Group(MenuOption.Strategy, "Strategy", strats.Select(i => scenario.AiStrats[i].Name).ToList(), strats.ToList().IndexOf(model.Strat)));
        }
        options.Add(Group(MenuOption.Role, "Role", MenuModel.RoleLabels, model.RoleIndex));
        return options;
    }

    private static MenuOptionGroup Group(MenuOption option, string heading, IReadOnlyList<string> choices, int selected, bool alwaysList = false)
        => new(option, heading, choices, selected, alwaysList || !ChoiceRow.Fits(choices));

    // The reason Start is off comes first: it is what the player has to act on.
    private static List<string> NotesOf(MenuModel model, MenuFacts facts)
    {
        var notes = new List<string>();
        if (facts.StartRefusal is { } refusal) notes.Add(refusal);
        if (facts is { InInn: false, InInstance: false }) notes.Add("Scenarios can only be started from an inn: return to one to run a scenario.");
        if (facts.LastRun is { } run && (!run.Ended || run.Scenario == model.Scenario)) notes.AddRange(RunNotes(run.Issues, run.Checks));
        else if (notes.Count == 0 && model.Scenario != null)
            notes.Add("Ready. Start loads the arena and begins.");
        return notes;
    }

    // The one that ended the run first: a missed damage check, else what went wrong, else how the last check went.
    public static IEnumerable<string> RunNotes(IReadOnlyList<RunIssue> issues, IReadOnlyList<CheckResult> checks)
    {
        var results = checks.Reverse().Select(check => (check.Met, Text: check.Describe())).ToList();
        return results.Where(check => !check.Met).Select(check => check.Text)
            .Concat(issues.Select(issue => FormattableString.Invariant($"{issue.Time:F1}s  {issue.Description}")))
            .Concat(results.Where(check => check.Met).Select(check => check.Text));
    }

    // The first notes that fit, wrapped lines counted, and how many are left over.
    public static string FitNotes(IReadOnlyList<string> notes, int maxLines, int lineChars)
    {
        var shown = new List<string>();
        var lines = 0;
        for (var i = 0; i < notes.Count; i++)
        {
            var needed = Math.Max(1, (notes[i].Length + lineChars - 1) / lineChars);
            var room = maxLines - lines - (i < notes.Count - 1 ? 1 : 0);
            if (needed > room && (shown.Count > 0 || room < 1))
            {
                shown.Add($"... and {notes.Count - i} more");
                break;
            }
            shown.Add(notes[i]);
            lines += needed;
        }
        return string.Join('\n', shown);
    }

    // Changes whenever something shown does.
    public string Signature() => string.Join('|',
        string.Join(';', Categories), string.Join(';', Rows.Select(row => $"{row.Label},{row.Info},{row.Depth},{row.Open}")), SelectedRow,
        string.Join(';', Options.Append(Waymarks).Select(group => group is null ? "" : $"{group.Option},{string.Join(',', group.Choices)},{group.Selected}")),
        string.Join(';', Regions), Countdown, StatusLine, Tone, string.Join(';', Notes), Start, Stop, StopsRun, Pause, Solo, GodMode, AutoRestart, Streak, Role, CanMultiplayer, CanCompact, Compact);
}
