using System;
using System.Collections.Generic;
using System.Linq;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Ai;
using AnoMech.Core.Game.Party;
using AnoMech.Core.SimObjects;

namespace AnoMech.Scenarios.Fru.P1Fatebreaker;

[Flags]
public enum FruP1Parts
{
    Opener = 1,
    UtopianSky = 2,
    ImageCyclonicBreak = 4,
    TurnOfTheHeavens = 8,
    BurnishedGlory = 16,
    FallOfFaith = 32,
    Towers = 64,
    All = Opener | UtopianSky | ImageCyclonicBreak | TurnOfTheHeavens | BurnishedGlory | FallOfFaith | Towers,
}

// A stretch of P1. Every piece is written on the phase's one clock, whose zero is 5s before the
// first Cyclonic Break; `startsAt` is where on it the run begins.
public abstract class FruP1Scenario(string name, FruP1Parts parts, float startsAt = 0f) : IScenario
{
    public string Name => name;
    public IPhase Phase => FruZone.P1;
    public ScenarioScope Scope => parts == FruP1Parts.All ? ScenarioScope.FullPhase : ScenarioScope.Mechanic;
    public float BgmSecondsAtStart => startsAt;

    public IReadOnlyList<IScenarioAi> AiStrats => [new FruP1FatebreakerAi(parts, startsAt), new FruP1FatebreakerAi(parts, startsAt, lpdu: true), new FruP1FatebreakerJpAi(parts, startsAt)];

    public ScenarioSettings Settings => new(FruP1FatebreakerSettings.Describe(overrides, parts));
    public object SettingsOverrides => overrides;
    private readonly FruP1FatebreakerStateOverrides overrides = new();

    private FruP1Stage stage = null!;
    private FruP1Towers? towers;

    public void Run(SimWorld world, int? selectedAi)
    {
        var state = new FruP1FatebreakerState(world.Rng, overrides, world.Party.PlayerRole);
        var ai = selectedAi is { } idx && idx < AiStrats.Count ? (IScenarioAi<FruP1FatebreakerState>)AiStrats[idx] : null;
        ai?.Run(state, world);

        stage = new FruP1Stage(world, startsAt, tanksSwapAtTheFirstMark: ai is FruP1FatebreakerJpAi);
        stage.SpawnFatebreaker(hidden: !parts.HasFlag(FruP1Parts.Opener) && parts.HasFlag(FruP1Parts.TurnOfTheHeavens));
        if (Scope == ScenarioScope.FullPhase)
        {
            world.Damage.Begin(FruDamageChecks.P1);
            world.Damage.Track(stage.Fatebreaker, FruDamageChecks.FatebreakerHealth);
            world.Damage.EndsWhenBeaten(FruP1Towers.DefeatedAt, FruP1Towers.EnrageLandsAt, () => world.CallOffMechanics(stage.Fatebreaker));
        }
        if (parts.HasFlag(FruP1Parts.Opener)) new FruP1Opener(stage, state).Schedule();
        if (parts.HasFlag(FruP1Parts.UtopianSky)) new FruP1UtopianSky(stage, state).Schedule();
        if (parts.HasFlag(FruP1Parts.ImageCyclonicBreak)) new FruP1ImageCyclonicBreak(stage, state).Schedule();
        if (parts.HasFlag(FruP1Parts.TurnOfTheHeavens)) new FruP1TurnOfTheHeavens(stage, state).Schedule();
        if (parts.HasFlag(FruP1Parts.BurnishedGlory))
        {
            stage.AutoAttacks(79.02f);
            stage.At(79.12f, stage.BurnishedGlory);
        }
        if (parts.HasFlag(FruP1Parts.FallOfFaith)) new FruP1FallOfFaith(stage, state).Schedule();
        towers = parts.HasFlag(FruP1Parts.Towers) ? new FruP1Towers(stage, state) : null;
        towers?.Schedule();
        if (RaiseDrill.BotFails && parts.HasFlag(FruP1Parts.Opener))
            stage.At(Judging.None, 14.9f, () => world.Party.ActiveMembers().OfType<SimPartyNpc>().LastOrDefault(b => b.Role.IsDps())?.Die(FruActions.CyclonicBreakBait.ActionId, "the test"));
        // After the opener, under Burnished Glory's cast and after Fall of Faith.
        foreach (var gap in (float[])[19.5f, 78.5f, 113.2f]) world.Raises.Gap(gap - startsAt, FruConstants.Geometry.ArenaRadius);
        BotMitigation.Schedule(world, startsAt, FruP1Mitigation.Plan, () => stage.Fatebreaker, () => stage.BusterTank);
    }

    public void OnCountdown(SimWorld world, float pullsIn)
    {
        if (parts.HasFlag(FruP1Parts.Opener)) stage.WaitForThePull(pullsIn);
    }

    public void OnActionResolved(ActionResolved resolved) => towers?.OnActionResolved(resolved);

    public void OnStatusLost(StatusLost lost) => stage.OnStatusLost(lost);
}
