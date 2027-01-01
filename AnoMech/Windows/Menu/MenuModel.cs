using System;
using System.Collections.Generic;
using System.Linq;
using AnoMech.Core.Game.Ai;
using AnoMech.Core.Game.Party;
using AnoMech.Scenarios;

namespace AnoMech.Windows.Menu;

// What the main menu has selected and may select, whichever window draws it.
public sealed class MenuModel
{
    // Index 0 = Auto (null override); indices 1..8 map to (PartyRole)(idx - 1).
    // Labels are the canonical raid role abbreviations: MT/OT tanks, H1/H2 healers
    // (H1 = regen), M1/M2 melee DPS, R1/R2 ranged DPS (R1 = phys).
    public static readonly string[] RoleLabels = ["Auto", "MT", "OT", "H1", "H2", "M1", "M2", "R1", "R2"];

    private readonly ScenarioCatalog catalog;
    private readonly Configuration config;
    private readonly Action save;

    // Remembered per zone so switching between scenarios in the same encounter keeps the chosen layout.
    private readonly Dictionary<IZone, int> waymarkMemory = new();
    // The last region picked per grouped scenario, restored on a switch back to it.
    private readonly Dictionary<IScenario, string> stratGroupMemory = new();
    private readonly Dictionary<IZone, IScenario> scenarioMemory = new();

    public MenuModel(ScenarioCatalog catalog, Configuration config, Action save)
    {
        this.catalog = catalog;
        this.config = config;
        this.save = save;
    }

    public IReadOnlyList<IZone> Zones => catalog.ListedZones;
    public ScenarioMenu MenuOf(IZone zone) => catalog.MenuOf(zone);

    public IScenario? Scenario { get; private set; }
    // The fight whose scenarios are listed; null with all of them folded.
    public IZone? OpenZone { get; set; }

    // Only what has a fight to show: an empty one would read as a promise.
    public IReadOnlyList<DutyCategory> Categories => Zones.Select(zone => zone.Category).Distinct().Order().ToList();

    private DutyCategory? category;
    public DutyCategory Category
    {
        get => category ?? (Categories.Contains(DutyCategory.Ultimate) ? DutyCategory.Ultimate : Categories[0]);
        set => category = value;
    }
    public PartyRole? RoleOverride { get; set; }
    public bool SoloMode { get; set; }
    // Replayed by every Start while set; null rolls a fresh one each time.
    public int? Seed { get; set; }

    // Index into the selected scenario's AiStrats; -1 when a grouped scenario's selected region has
    // no strats (Start is then gated off).
    public int Strat { get; private set; }

    // Null for an ungrouped scenario; filters AiStrats otherwise.
    public string? StratGroup { get; private set; }

    // Index into the selected zone's WaymarkPresets.
    public int Waymark { get; private set; }

    public ScenarioSelection? Selection => Scenario is { } scenario
        ? new ScenarioSelection(scenario, HasStartableStrat ? Strat : null, Waymark, Seed, RoleOverride)
        : null;

    public bool SoloSelected => Scenario is { SupportsSolo: true } && SoloMode;

    public int RoleIndex
    {
        get => RoleOverride is { } role ? (int)role + 1 : 0;
        set => RoleOverride = value == 0 ? null : (PartyRole)(value - 1);
    }

    public bool CountdownOn
    {
        get => config.PullCountdown;
        set
        {
            config.PullCountdown = value;
            save();
        }
    }

    // Kept while the countdown is off, and not to be changed then.
    public int CountdownLength
    {
        get => config.CountdownLength;
        set
        {
            if (!config.PullCountdown || Configuration.CountdownWithin(value) is var length && length == config.CountdownLength) return;
            config.CountdownLength = length;
            save();
        }
    }

    public void Restore()
    {
        if (string.IsNullOrEmpty(config.LastSelectedScenario)) return;
        // What Duty Completion was called before.
        var last = config.LastSelectedScenario.Replace("— Full pull", "— Duty Completion", StringComparison.Ordinal);
        if (catalog.Scenarios.FirstOrDefault(s => string.Equals(s.FullName(), last, StringComparison.Ordinal)) is { } scenario)
        {
            if (Zones.Contains(scenario.Phase.Zone)) Select(scenario, persist: false);
        }
    }

    // Resets the per-scenario choices (strat, waymark, remembered region) too.
    public void Select(IScenario scenario, bool persist = true)
    {
        if (Scenario is { } previous) waymarkMemory[previous.Phase.Zone] = Waymark;

        Scenario = scenario;
        OpenZone = scenario.Phase.Zone;
        Category = OpenZone.Category;
        scenarioMemory[OpenZone] = scenario;
        SoloMode = false;
        Strat = 0;
        Waymark = waymarkMemory.GetValueOrDefault(OpenZone);
        if (Waymark < 0 || Waymark >= OpenZone.WaymarkPresets.Count) Waymark = 0;
        // ReconcileStrat snaps null to the first region.
        StratGroup = stratGroupMemory.GetValueOrDefault(scenario);
        ReconcileStrat();

        if (!persist) return;
        config.LastSelectedScenario = scenario.FullName();
        save();
    }

    // The scenario last picked in that fight, else its first.
    public void SelectFight(IZone zone)
    {
        if (Scenario?.Phase.Zone == zone)
        {
            OpenZone = zone;
            return;
        }
        if ((scenarioMemory.GetValueOrDefault(zone) ?? catalog.MenuOf(zone).Entries.FirstOrDefault()?.Scenario) is { } scenario) Select(scenario);
    }

    public void SetFolderOpen(string key, bool open)
    {
        if (config.SetMechanicFolderOpen(key, open)) save();
    }

    // Open unless the player folded it, so it is that which is kept.
    private static string FoldedKey(DutyCategory category, Expansion expansion) => $"{category} {expansion} folded";

    public bool IsExpansionOpen(DutyCategory category, Expansion expansion) => !IsFolderOpen(FoldedKey(category, expansion));
    public void SetExpansionOpen(DutyCategory category, Expansion expansion, bool open) => SetFolderOpen(FoldedKey(category, expansion), !open);

    // A click on a row of the list.
    public void Pick(MenuRow row)
    {
        switch (row.Kind)
        {
            case MenuRowKind.Expansion when row.Expansion is { } expansion:
                SetExpansionOpen(Category, expansion, !row.Open);
                return;
            case MenuRowKind.Fight when row.Zone is { } zone:
                if (row.Open) OpenZone = null;
                else SelectFight(zone);
                return;
        }
        // A phase opens as it is picked, and folds or unfolds on every click after that.
        var picked = row.Scenario != null && row.Scenario != Scenario;
        if (picked) Select(row.Scenario!);
        if (row.Folder is { } folder) SetFolderOpen(folder, picked || !row.Open);
    }

    public bool IsFolderOpen(string key) => config.OpenMechanicFolders.Contains(key);

    // Every frame: Start reads these whether or not they are drawn.
    // In a session the role comes from the Party panel seat, and only the host's region/strat
    // is broadcast and run; each is reset, not just disabled, so a stale pick can't apply.
    public void Reconcile(bool inSession, bool guest)
    {
        if (inSession) RoleOverride = null;
        if (guest)
        {
            Strat = 0;
            StratGroup = null;
        }
        ReconcileStrat();
    }

    // The same in every fight, however its strats are listed.
    public static readonly string[] RegionOrder = ["NA", "EU", "JP"];

    // Distinct region labels from the strats' IScenarioAi.Group; empty = ungrouped. One RegionOrder doesn't know comes last.
    public IReadOnlyList<string> StratGroups
        => Scenario is { } scenario
            ? scenario.AiStrats.Select(ai => ai.Group).OfType<string>().Distinct()
                .OrderBy(group => Array.IndexOf(RegionOrder, group) is >= 0 and var place ? place : RegionOrder.Length).ToList()
            : [];

    // Indices into AiStrats that the selected region offers.
    public IReadOnlyList<int> StratsInGroup
        => Scenario is { } scenario
            ? Enumerable.Range(0, scenario.AiStrats.Count).Where(i => StratGroups.Count == 0 || scenario.AiStrats[i].Group == StratGroup).ToList()
            : [];

    public bool HasStratChoice => Scenario is { } scenario && (StratGroups.Count > 0 || scenario.AiStrats.Count > 1);
    public bool HasWaymarkChoice => Scenario is { Phase.Zone.WaymarkPresets.Count: > 1 };

    // Grouped scenarios need a real strat in the active region.
    private bool HasStartableStrat
        => Scenario is { } scenario
           && (StratGroups.Count == 0 || Strat >= 0 && Strat < scenario.AiStrats.Count && scenario.AiStrats[Strat].Group == StratGroup);

    public void SelectStrat(int strat)
    {
        Strat = strat;
        ReconcileStrat();
    }

    public void SelectStratGroup(string group)
    {
        if (Scenario is not { } scenario || !StratGroups.Contains(group)) return;
        StratGroup = group;
        stratGroupMemory[scenario] = group;
        ReconcileStrat();
    }

    public void SelectWaymark(int waymark)
    {
        if (Scenario is not { } scenario) return;
        Waymark = waymark;
        waymarkMemory[scenario.Phase.Zone] = waymark;
    }

    // Strat stays an absolute index into AiStrats (what RunScenario consumes): for a grouped
    // scenario, a strat of the selected region (its first when the pick isn't in it, -1 when it has
    // none); otherwise in range.
    private void ReconcileStrat()
    {
        if (Scenario is not { } scenario) return;
        var groups = StratGroups;
        if (groups.Count == 0)
        {
            if (scenario.AiStrats.Count > 1) Strat = Math.Clamp(Strat, 0, scenario.AiStrats.Count - 1);
            return;
        }
        if (StratGroup is null || !groups.Contains(StratGroup)) StratGroup = groups[0];
        var inGroup = StratsInGroup;
        if (inGroup.Count == 0) Strat = -1;
        else if (!inGroup.Contains(Strat)) Strat = inGroup[0];
    }
}
