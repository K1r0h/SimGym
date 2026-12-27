using System.Collections.Generic;
using System.Numerics;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Ai;
using AnoMech.Core.SimObjects;

namespace AnoMech.Scenarios;

// The mechanic timeline for one encounter fragment. Shared identity lives on the owning
// IZone (via Phase.Zone) and IPhase; a scenario declares only what is its own.
public interface IScenario : IWorldEventListener
{
    string Name { get; }

    // Its phase — usually `=> TopZone.P5`.
    IPhase Phase { get; }

    // How much of the fight it plays. A fight with a full phase gets a folder of mechanics per phase
    // in the menu (see ScenarioMenu).
    ScenarioScope Scope => ScenarioScope.Mechanic;

    bool SupportsSolo => false;

    // Core replication works for any scenario; this also needs the debug-bot AI replay plumbing
    // (IMultiplayerReplayable).
    bool SupportsMultiplayer => false;

    // Selectable strats. Run's selectedAi indexes this (null = solo); region buttons derive
    // from each strat's IScenarioAi.Group.
    IReadOnlyList<IScenarioAi> AiStrats { get; }

    // The phase a run opens in; differs from Phase only for a chain begun at a later checkpoint.
    IPhase StartPhase => Phase;

    // How far into the phase's track the real fight is when this scenario starts.
    float BgmSecondsAtStart => 0f;

    // How long after the pull the scenario's own clock starts, for one that opens with a countdown;
    // null for one that starts at once.
    float? StartsAfterPull => null;

    // Where the party waits out the countdown and what it runs to at zero; null leaves it where it spawned.
    PullFormation? PullFormation => null;

    // Run is through and a countdown holds the clock: for what the enemies do until the pull and right after it.
    void OnCountdown(SimWorld world, float pullsIn) { }

    void Run(SimWorld world, int? selectedAi);
    void Tick(float delta, float elapsed) { }

    // What the player may force, described for any window to show. Null for a scenario that only
    // draws its own (DrawSettings).
    ScenarioSettings? Settings => null;

    // The fight-wide rolls only: one setting the whole sim shares.
    void DrawSettings()
    {
        if (Settings is { } settings) SettingsPanel.Draw(settings);
    }

    // Mechanic roles a single player carries -- a Limit Cut number, an Accretion, a tether. Not
    // part of DrawSettings: these are per seat, and mixing them into the fight-wide panel is
    // what made them hard to read. Drawn in their own dialog instead.
    bool HasPerPlayerSettings => false;
    void DrawPerPlayerSettings() { }

    // Stays editable while a multiplayer fight is running, unlike DrawSettings (e.g. a bot
    // tank's mitigation plan).
    void DrawMultiplayerSettings() { }

    // The overrides object DrawSettings edits, for the lobby's read-only summary
    // (ScenarioSettingsSummary); null when there is nothing to configure.
    object? SettingsOverrides => null;

    // Per-player settings the fight can't produce together (see SettingsConflicts). A start is
    // refused while this is non-empty, rather than running something the host didn't ask for.
    IReadOnlyList<string> SettingsConflicts => [];

    // Deterministic instance-progress replay (native DirectorUpdate/AddEffect calls) with no
    // host-only dependency, so ScenarioSession.Start schedules it for a peer too.
    void RunInstanceEvents(SimWorld world) { }
}

// Both in PartyRole order.
public sealed record PullFormation(IReadOnlyList<Vector2> Waits, IReadOnlyList<Vector2> Opens)
{
    // Scattered south of the boss: medians of 213 FRU pulls, with the tanks and the first melee moved apart.
    public static IReadOnlyList<Vector2> ScatteredSouth { get; } =
        [new(-1.2f, 7.2f), new(2f, 6.7f), new(-9.7f, 6.6f), new(0, 14f), new(-2.8f, 10.2f), new(6.8f, 7.1f), new(-6.3f, 9.2f), new(9.2f, 10.4f)];
}

public enum ScenarioScope
{
    Mechanic,
    FullPhase,
    FullPull,
}

public static class ScenarioExtensions
{
    // e.g. "P5 Delta". Saved selections match on FullName, so a rename loses them.
    public static string DisplayName(this IScenario scenario)
    {
        var phase = scenario.Phase;
        // An intermission ("I1") is known by its mechanic.
        return phase.Name is "" or ['I', _] ? scenario.Name : $"{phase.Name} {scenario.Name}";
    }

    public static string FullName(this IScenario scenario)
        => $"{scenario.Phase.Zone.Name} — {scenario.DisplayName()}";
}
