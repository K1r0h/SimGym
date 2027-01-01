using System;
using System.Collections.Generic;
using System.Numerics;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Ai;
using AnoMech.Core.SimObjects;
using AnoMech.Scenarios.Fru.P4UsurperAndOracle;

namespace AnoMech.Scenarios.Fru.P4DarklitDragonsong;

public sealed class FruP4DarklitDragonsongScenario : IScenario
{
    public string Name => "Darklit Dragonsong";
    public IPhase Phase => FruZone.P4;

    public IReadOnlyList<IScenarioAi> AiStrats => [new FruP4DarklitDragonsongAi(playerBaitsSomberDance: false), new FruP4DarklitDragonsongAi(playerBaitsSomberDance: true), new FruP4DarklitDragonsongJpAi(),
        new FruP4DarklitDragonsongAi(playerBaitsSomberDance: false, lpdu: true), new FruP4DarklitDragonsongAi(playerBaitsSomberDance: true, lpdu: true)];

    public ScenarioSettings Settings => new([.. FruP4DarklitDragonsongSettings.Describe(overrides), FruP4AkhMorn.Setting(() => overrides.SixTwoAkhMorn, v => overrides.SixTwoAkhMorn = v)]);
    public object SettingsOverrides => overrides;
    private readonly FruP4DarklitDragonsongStateOverrides overrides = new();

    private FruP4DarklitDragonsong? darklit;

    public void Run(SimWorld world, int? selectedAi)
    {
        var ai = selectedAi is { } idx && idx < AiStrats.Count ? (IScenarioAi<FruP4DarklitDragonsongState>)AiStrats[idx] : null;
        var state = new FruP4DarklitDragonsongState(world.Rng, overrides, FruP4AkhMorn.WayOf(ai));
        ai?.Run(state, world);

        var stage = new FruP4Stage(world);
        world.Events.Add(0f, () =>
        {
            stage.SpawnUsurper(new Placement(Vector3.Zero, MathF.PI));
            stage.SpawnOracle(new Placement(new Vector3(3.54f, 0, 0), MathF.PI / 4), SpawnVisibility.HiddenUntilShown);
            stage.SpawnFragment();
            stage.SpawnVisions(FruP4Stage.VisionsPose.Waiting);
        });
        darklit = new FruP4DarklitDragonsong(stage, state);
        darklit.Schedule();
        FruP4Mitigation.Schedule(stage, FruP4DarklitDragonsong.PhaseStart, until: 80f);
        FruP4Interludes.ScheduleAutoAttacks(stage, FruP4DarklitDragonsong.PhaseStart);
    }

    public void OnActionResolved(ActionResolved resolved) => darklit?.OnActionResolved(resolved);
    public void OnTetherEnded(TetherEnded ended) => darklit?.OnTetherEnded(ended);
    public void OnStatusAdded(StatusAdded added) => darklit?.OnStatusAdded(added);
    public void Tick(float delta, float elapsed) => darklit?.Tick();
}
