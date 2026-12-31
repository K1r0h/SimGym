using System.Collections.Generic;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Ai;
using AnoMech.Core.Game.Party;
using AnoMech.Core.SimObjects;
using AnoMech.Scenarios.Fru.P2DiamondDust;
using AnoMech.Scenarios.Fru.P2LightRampant;
using AnoMech.Scenarios.Fru.P2MirrorMirror;

namespace AnoMech.Scenarios.Fru.P2Usurper;

// All of P2 on its real timeline and the crystals after it. The clock's zero is 5s before Quadruple Slap.
public sealed class FruP2FullScenario : IScenario
{
    public string Name => "Full phase";
    public IPhase Phase => FruZone.P2;
    public ScenarioScope Scope => ScenarioScope.FullPhase;

    public IReadOnlyList<IScenarioAi> AiStrats => [FruP2Ai.Na(), FruP2Ai.Jp(), FruP2Ai.Lpdu()];

    public ScenarioSettings Settings => new(FruP2Settings.Describe(overrides));
    public object SettingsOverrides => overrides;
    public IReadOnlyList<string> SettingsConflicts => overrides.LightRampant.Validate().Problems;
    private readonly FruP2StateOverrides overrides = new();

    private FruP2DiamondDust? diamondDust;
    private FruP2LightRampant? lightRampant;
    private FruP2Intermission? intermission;

    public void Run(SimWorld world, int? selectedAi)
    {
        diamondDust = null;
        lightRampant = null;
        intermission = null;
        var ai = selectedAi is { } idx && idx < AiStrats.Count ? (FruP2Ai)AiStrats[idx] : null;
        var state = new FruP2State(world.Rng, world.Party.PlayerRole, overrides, ai?.ChainRing);
        ai?.Run(state, world);

        var stage = new FruP2Stage(world, puller: ai?.Puller ?? PartyRole.OffTank);
        new FruP2Interludes(stage, state).Schedule();
        FruP2Mitigation.Schedule(stage);
        world.Events.Add(Judging.None, FruP2DiamondDust.PhaseStart, () => (diamondDust = new FruP2DiamondDust(stage, state.DiamondDust)).Schedule());
        world.Events.Add(Judging.None, FruP2MirrorMirror.PhaseStart, () => new FruP2MirrorMirror(stage, state.MirrorMirror).Schedule());
        world.Events.Add(Judging.None, FruP2LightRampant.PhaseStart, () =>
        {
            stage.Usurper?.SetTarget(null);
            stage.Usurper?.Follow();
            (lightRampant = new FruP2LightRampant(stage, state.LightRampant)).Schedule();
        });
        world.Events.Add(Judging.None, FruP2AbsoluteZero.PhaseStart, () =>
        {
            new FruP2AbsoluteZero(stage).Schedule();
            (intermission = new FruP2Intermission(stage, state.Intermission)).Schedule();
        });
    }

    public void OnActionResolved(ActionResolved resolved)
    {
        diamondDust?.OnActionResolved(resolved);
        lightRampant?.OnActionResolved(resolved);
    }

    public void OnTetherEnded(TetherEnded ended) => lightRampant?.OnTetherEnded(ended);
    public void OnStatusAdded(StatusAdded added) => lightRampant?.OnStatusAdded(added);

    public void Tick(float delta, float elapsed)
    {
        diamondDust?.Tick(elapsed);
        lightRampant?.Tick(elapsed);
        intermission?.Tick(elapsed);
    }
}
