using System.Collections.Generic;
using System.Linq;

namespace AnoMech.Scenarios;

public sealed record MenuEntry(IScenario Scenario, string Label);

// Full is null while nobody has built the phase's full run yet.
public sealed record PhaseMenu(string Key, string Title, MenuEntry? Full, IReadOnlyList<MenuEntry> Mechanics);

// How one fight's scenarios are laid out for picking. A fight with a full phase shows its full pulls,
// then each phase with a folder of its mechanics; any other is a flat list.
public sealed class ScenarioMenu
{
    public IReadOnlyList<MenuEntry> Flat { get; }
    public IReadOnlyList<PhaseMenu> Phases { get; }

    public ScenarioMenu(ScenarioCatalog catalog, IZone zone)
    {
        var scenarios = catalog.PhasesOf(zone).SelectMany(catalog.ScenariosOf).ToList();
        if (scenarios.All(s => s.Scope != ScenarioScope.FullPhase))
        {
            Flat = scenarios.Select(s => new MenuEntry(s, s.DisplayName())).ToList();
            Phases = [];
            return;
        }

        Flat = scenarios.Where(s => s.Scope == ScenarioScope.FullPull).Select(s => new MenuEntry(s, LabelOf(s))).ToList();
        Phases = catalog.PhasesOf(zone)
            .Select(phase => (phase, own: catalog.ScenariosOf(phase).Where(s => s.Scope != ScenarioScope.FullPull).ToList()))
            .Where(p => p.own.Count > 0)
            .Select(p => PhaseOf(zone, p.phase, p.own))
            .ToList();
    }

    public IEnumerable<MenuEntry> Entries
        => Flat.Concat(Phases.SelectMany(p => p.Full is { } full ? p.Mechanics.Prepend(full) : p.Mechanics));

    private static PhaseMenu PhaseOf(IZone zone, IPhase phase, IReadOnlyList<IScenario> own)
    {
        var title = TitleOf(phase);
        var full = own.FirstOrDefault(s => s.Scope == ScenarioScope.FullPhase);
        return new(
            $"{zone.Name} — {phase.Name}",
            title,
            full is null ? null : new MenuEntry(full, $"{title} (Full)"),
            own.Where(s => s != full).Select(s => new MenuEntry(s, s.Name)).ToList());
    }

    private static string LabelOf(IScenario scenario)
        => scenario is ScenarioChain { Covers: var covers } ? $"{scenario.Name} ({covers})" : scenario.Name;

    // "P3" reads "Phase 3"; other names, like an intermission's, stay as they are.
    private static string TitleOf(IPhase phase)
        => phase.Name is ['P', .. var number] && int.TryParse(number, out _) ? $"Phase {number}" : phase.Name;
}
