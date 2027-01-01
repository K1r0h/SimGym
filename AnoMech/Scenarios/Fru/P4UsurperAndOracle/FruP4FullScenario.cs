using System.Collections.Generic;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Ai;
using AnoMech.Core.SimObjects;
using AnoMech.Scenarios.Fru.P4CrystallizeTime;
using AnoMech.Scenarios.Fru.P4DarklitDragonsong;

namespace AnoMech.Scenarios.Fru.P4UsurperAndOracle;

// All of P4 on its real timeline, until both bosses are gone. The clock's zero is 10s before Materialization.
public sealed class FruP4FullScenario : IScenario
{
    public string Name => "Full phase";
    public IPhase Phase => FruZone.P4;
    public ScenarioScope Scope => ScenarioScope.FullPhase;

    public IReadOnlyList<IScenarioAi> AiStrats => strats;
    private readonly IReadOnlyList<IScenarioAi> strats = [FruP4Ai.Na(), FruP4Ai.NaPlayerTakesSomberDance(), FruP4Ai.Jp(), FruP4Ai.Lpdu(playerTakesSomberDance: false), FruP4Ai.Lpdu(playerTakesSomberDance: true)];

    public ScenarioSettings Settings => new(FruP4Settings.Describe(overrides));
    public object SettingsOverrides => overrides;
    private readonly FruP4StateOverrides overrides = new();

    private FruP4Interludes? interludes;
    private FruP4DarklitDragonsong? darklit;
    private FruP4CrystallizeTime? crystallize;

    public void Run(SimWorld world, int? selectedAi)
    {
        var ai = selectedAi is { } idx && idx < AiStrats.Count ? (FruP4Ai)AiStrats[idx] : null;
        var state = new FruP4State(world.Rng, world.Party.PlayerRole, overrides, FruP4AkhMorn.WayOf(ai));
        ai?.Run(state, world);

        darklit = null;
        crystallize = null;
        var stage = new FruP4Stage(world);
        interludes = new FruP4Interludes(stage, state, callOff: () =>
        {
            darklit?.CallOff();
            crystallize?.CallOff();
            darklit = null;
            crystallize = null;
            world.CallOffMechanics(stage.Usurper, stage.Oracle, stage.Wyrm, stage.Fragment, stage.Gaia, stage.Ryne);
        });
        interludes.Schedule();
        FruP4Mitigation.Schedule(stage);
        world.Events.Add(Judging.None, FruP4DarklitDragonsong.PhaseStart, () =>
        {
            darklit = new FruP4DarklitDragonsong(stage, state.Darklit);
            darklit.Schedule();
        });
        world.Events.Add(Judging.None, FruP4CrystallizeTime.PhaseStart, () =>
        {
            darklit = null;
            crystallize = new FruP4CrystallizeTime(stage, state.Crystallize, ai?.Crystallize);
            crystallize.Schedule();
        });
    }

    public void OnActionResolved(ActionResolved resolved)
    {
        darklit?.OnActionResolved(resolved);
        crystallize?.OnActionResolved(resolved);
    }

    public void OnTetherEnded(TetherEnded ended) => darklit?.OnTetherEnded(ended);
    public void OnStatusAdded(StatusAdded added) => darklit?.OnStatusAdded(added);
    public void OnStatusLost(StatusLost lost) => crystallize?.OnStatusLost(lost);

    public void Tick(float delta, float elapsed)
    {
        interludes?.Tick(elapsed);
        darklit?.Tick();
        crystallize?.Tick(delta, elapsed - FruP4CrystallizeTime.PhaseStart);
    }
}
