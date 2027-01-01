using System;
using System.Collections.Generic;
using System.Numerics;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Ai;
using AnoMech.Core.SimObjects;
using AnoMech.Scenarios.Fru.P3Oracle;

namespace AnoMech.Scenarios.Fru.P3Apocalypse;

public sealed class FruP3ApocalypseScenario : IScenario
{
    public string Name => "Apocalypse";
    public IPhase Phase => FruZone.P3;

    public IReadOnlyList<IScenarioAi> AiStrats => [new FruP3ApocalypseAi(), new FruP3ApocalypseJpAi(), new FruP3ApocalypseJpAi(lpdu: true)];

    public ScenarioSettings Settings => new(FruP3ApocalypseSettings.Describe(overrides));
    public object SettingsOverrides => overrides;
    private readonly FruP3ApocalypseStateOverrides overrides = new();

    public void Run(SimWorld world, int? selectedAi)
    {
        var state = new FruP3ApocalypseState(world.Rng, overrides);
        if (selectedAi is { } idx && idx < AiStrats.Count)
            ((IScenarioAi<FruP3ApocalypseState>)AiStrats[idx]).Run(state, world);

        var stage = new FruP3Stage(world);
        world.Events.Add(0f, () => stage.SpawnOracle(new Placement(Vector3.Zero, MathF.PI)));
        new FruP3Apocalypse(stage, state).Schedule();
        FruP3Mitigation.Schedule(stage, FruP3Mitigation.Dancer(selectedAi), FruP3Apocalypse.PhaseStart, until: FruP3Apocalypse.PhaseStart + FruP3Apocalypse.PulsarAt + 5f);
        FruP3Interludes.ScheduleAutoAttacks(stage, FruP3Apocalypse.PhaseStart, until: FruP3Apocalypse.PhaseStart + FruP3Apocalypse.PulsarAt);
    }
}
