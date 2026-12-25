using System;
using System.Collections.Generic;
using System.Numerics;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Ai;
using AnoMech.Core.SimObjects;
using AnoMech.Scenarios.Fru.P3Oracle;

namespace AnoMech.Scenarios.Fru.P3UltimateRelativity;

public sealed class FruP3UltimateRelativityScenario : IScenario
{
    public string Name => "Ultimate Relativity";
    public IPhase Phase => FruZone.P3;

    public IReadOnlyList<IScenarioAi> AiStrats => [new FruP3UltimateRelativityAi(), new FruP3UltimateRelativityJpAi()];

    public void DrawSettings() => settingsWindow.Draw();
    public object SettingsOverrides => settingsWindow.Overrides;
    private readonly FruP3UltimateRelativitySettingsWindow settingsWindow = new();

    public void Run(SimWorld world, int? selectedAi)
    {
        var state = new FruP3UltimateRelativityState(world.Rng, settingsWindow.Overrides);
        if (selectedAi is { } idx && idx < AiStrats.Count)
            ((IScenarioAi<FruP3UltimateRelativityState>)AiStrats[idx]).Run(state, world);

        var stage = new FruP3Stage(world);
        world.Events.Add(0f, () => stage.SpawnOracle(new Placement(Vector3.Zero, MathF.PI)));
        new FruP3UltimateRelativity(stage, state).Schedule();
    }
}
