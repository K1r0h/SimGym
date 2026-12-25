using System;
using System.Collections.Generic;
using System.Numerics;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Ai;
using AnoMech.Core.SimObjects;
using AnoMech.Scenarios.Fru.P4UsurperAndOracle;

namespace AnoMech.Scenarios.Fru.P4CrystallizeTime;

public sealed class FruP4CrystallizeTimeScenario : IScenario
{
    public string Name => "Crystallize Time";
    public IPhase Phase => FruZone.P4;

    public IReadOnlyList<IScenarioAi> AiStrats => strats;
    private readonly IReadOnlyList<IScenarioAi> strats = [new FruP4CrystallizeTimeAi(), new FruP4CrystallizeTimeJpAi()];

    public void DrawSettings() => settingsWindow.Draw();
    public object SettingsOverrides => settingsWindow.Overrides;
    private readonly FruP4CrystallizeTimeSettingsWindow settingsWindow = new();

    private FruP4CrystallizeTime? crystallize;

    public void Run(SimWorld world, int? selectedAi)
    {
        var state = new FruP4CrystallizeTimeState(world.Rng, world.Party.PlayerRole, settingsWindow.Overrides);
        var ai = selectedAi is { } idx && idx < AiStrats.Count ? (IScenarioAi<FruP4CrystallizeTimeState>)AiStrats[idx] : null;
        ai?.Run(state, world);

        var stage = new FruP4Stage(world);
        world.Events.Add(0f, () =>
        {
            stage.SpawnUsurperAsDragon(new Placement(new Vector3(0, 0, 5), 0f));
            stage.SpawnOracle(new Placement(Vector3.Zero, MathF.PI));
            stage.SpawnFragment();
            stage.SpawnVisions(FruP4Stage.VisionsPose.AfterDarklit);
        });
        crystallize = new FruP4CrystallizeTime(stage, state, ai);
        crystallize.Schedule();
    }

    public void OnActionResolved(ActionResolved resolved) => crystallize?.OnActionResolved(resolved);
    public void OnStatusLost(StatusLost lost) => crystallize?.OnStatusLost(lost);
    public void Tick(float delta, float elapsed) => crystallize?.Tick(delta, elapsed);
}
