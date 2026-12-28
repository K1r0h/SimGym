using System.Collections.Generic;
using System.Linq;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Ai;
using AnoMech.Core.SimObjects;
using Dalamud.Bindings.ImGui;

namespace AnoMech.Scenarios;

// One leg of a chain: a scenario that plays a whole phase, and when it follows on the clock of the
// leg before it. The arena changes at ArrivesAt; the scenario's own clock starts at StartsAt.
// MusicPlaysOn: the leg before it has already put on its track.
public sealed record ChainLeg(string Name, IScenario Scenario, float ArrivesAt = 0f, float StartsAt = 0f, bool MusicPlaysOn = false);

// Whole phases back to back, from any of them on. A leg runs exactly as it does alone, only later: it
// schedules from the moment it is run, and hears events and ticks on its own clock. To add a phase,
// add a leg.
public abstract class ScenarioChain : IScenario
{
    private readonly IReadOnlyList<ChainLeg> legs;
    private readonly List<(IScenario Scenario, float StartedAt)> started = [];
    private readonly ScenarioChainSettings settings;
    // The one the last run was started with.
    private string? region;

    protected ScenarioChain(string name, IPhase phase, params ChainLeg[] legs)
    {
        Name = name;
        Phase = phase;
        this.legs = legs;
        settings = new(legs.Select(leg => leg.Scenario.SettingsOverrides).ToList());
        AiStrats = legs.SelectMany(leg => leg.Scenario.AiStrats).Select(ai => ai.Group).Distinct()
            .Select(IScenarioAi (group) => new ChainAi(group, legs.Select(leg => leg.Scenario).ToList(), legs.Select(leg => StratIn(leg.Scenario, group)).ToList())).ToList();
    }

    public string Name { get; }
    public ScenarioScope Scope => ScenarioScope.FullPull;
    // e.g. "P1 to P2", as far as it has legs.
    public string Covers => $"{legs[0].Scenario.Phase.Name} to {legs[^1].Scenario.Phase.Name}";
    public IPhase Phase { get; }
    public IPhase StartPhase => legs[Checkpoint].Scenario.Phase;
    public float? StartsAfterPull => Checkpoint == 0 ? FirstLegStartsAfterPull : 0f;
    // Retail's delay between the countdown's zero and the first leg's own zero.
    protected virtual float FirstLegStartsAfterPull => 0f;
    public void OnCountdown(SimWorld world, float pullsIn)
    {
        if (Checkpoint == 0) legs[0].Scenario.OnCountdown(world, pullsIn);
    }

    public PullFormation? PullFormation => Checkpoint == 0 ? FirstLegFormation(region) : null;
    protected virtual PullFormation? FirstLegFormation(string? region) => null;
    public float BgmSecondsAtStart => legs[Checkpoint].Scenario.BgmSecondsAtStart;
    public bool SupportsSolo => legs.All(leg => leg.Scenario.SupportsSolo);
    public IReadOnlyList<IScenarioAi> AiStrats { get; }

    // Every start and restart begins at the chosen one.
    public IReadOnlyList<string> Checkpoints => legs.Select(leg => leg.Name).ToList();

    // The leg the last run got to.
    public string? Playing => started.Count > 0 ? legs.First(leg => leg.Scenario == started[^1].Scenario).Name : null;

    public int Checkpoint
    {
        get => settings.Checkpoint;
        set => settings.Checkpoint = value;
    }

    public object SettingsOverrides => settings;

    // A page per leg; null when a leg only draws its own.
    public ScenarioSettings? Settings
    {
        get
        {
            var pages = new List<SettingsPage>();
            foreach (var leg in legs)
            {
                if (leg.Scenario.Settings is not { Pages: [var page] }) return null;
                pages.Add(page with { Name = leg.Name });
            }
            return new(pages);
        }
    }

    public IReadOnlyList<string> SettingsConflicts => legs.Skip(Checkpoint).SelectMany(leg => leg.Scenario.SettingsConflicts).ToList();

    public void DrawSettings()
    {
        var checkpoint = Checkpoint;
        var names = Checkpoints.ToArray();
        SettingsGrid.ItemWidth(140);
        if (ImGui.Combo("Start from##chaincheckpoint", ref checkpoint, names, names.Length)) Checkpoint = checkpoint;
        foreach (var leg in legs)
        {
            var forced = leg.Scenario.Settings is { ForcedCount: > 0 and var count } ? $" ({count} forced)" : "";
            if (!ImGui.TreeNode($"{leg.Name}{forced}###chainleg{leg.Name}")) continue;
            leg.Scenario.DrawSettings();
            ImGui.TreePop();
        }
    }

    // A phase without a strat of the group falls back to its first one; RegionTests fails on that.
    private static int StratIn(IScenario scenario, string? group)
        => scenario.AiStrats.Select((ai, index) => (ai, index)).FirstOrDefault(s => s.ai.Group == group).index;

    public void Run(SimWorld world, int? selectedAi)
    {
        started.Clear();
        var ai = selectedAi is { } idx && idx < AiStrats.Count ? (ChainAi)AiStrats[idx] : null;
        var strats = ai?.Strats;
        region = ai?.Group;
        var at = 0f;
        for (var i = Checkpoint; i < legs.Count; i++)
        {
            var leg = legs[i];
            var strat = strats?[i];
            if (i == Checkpoint)
            {
                Begin(world, leg.Scenario, strat);
                continue;
            }
            world.Damage.AfterPhase(Judging.None, at + leg.ArrivesAt, () => ArriveIn(world, leg));
            at += leg.StartsAt;
            world.Damage.AfterPhase(Judging.None, at, () => Begin(world, leg.Scenario, strat));
        }
    }

    private void Begin(SimWorld world, IScenario scenario, int? strat)
    {
        started.Add((scenario, world.Events.Elapsed));
        scenario.RunInstanceEvents(world);
        scenario.Run(world, strat);
    }

    private static void ArriveIn(SimWorld world, ChainLeg leg)
    {
        var phase = leg.Scenario.Phase;
        phase.Arrive(world);
        if (phase.Weather is { } weather) world.Map.SetWeather(weather);
        if (!leg.MusicPlaysOn && !Plugin.Config.SuppressBgm && phase.Bgm != 0) world.PlayBgm(phase.Bgm);
    }

    public void Tick(float delta, float elapsed)
    {
        foreach (var (scenario, startedAt) in started) scenario.Tick(delta, elapsed - startedAt);
    }

    public void OnActionResolved(ActionResolved resolved) => started.ForEach(leg => leg.Scenario.OnActionResolved(resolved));
    public void OnStatusAdded(StatusAdded added) => started.ForEach(leg => leg.Scenario.OnStatusAdded(added));
    public void OnStatusLost(StatusLost lost) => started.ForEach(leg => leg.Scenario.OnStatusLost(lost));
    public void OnTetherEnded(TetherEnded ended) => started.ForEach(leg => leg.Scenario.OnTetherEnded(ended));

    private sealed class ChainAi(string? group, IReadOnlyList<IScenario> legs, IReadOnlyList<int> strats) : IScenarioAi
    {
        public string Name => group ?? "Default";
        public string? Group => group;
        public IReadOnlyList<int> Strats => strats;
        public IReadOnlyList<IScenarioAi> Parts => legs.Zip(strats, (leg, strat) => leg.AiStrats[strat]).ToList();
    }
}

public sealed class ScenarioChainSettings(IReadOnlyList<object?> legs)
{
    // An index into the chain's Checkpoints.
    public int Checkpoint { get; set; }

    // Each leg's own overrides.
    public IReadOnlyList<object?> Legs => legs;
}
