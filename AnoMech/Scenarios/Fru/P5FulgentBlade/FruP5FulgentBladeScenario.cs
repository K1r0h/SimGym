using System.Collections.Generic;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Ai;
using AnoMech.Core.SimObjects;
using AnoMech.Scenarios.Fru.P5Pandora;

namespace AnoMech.Scenarios.Fru.P5FulgentBlade;

public sealed class FruP5FulgentBladeScenario : IScenario
{
    public string Name => "Fulgent Blade";
    public IPhase Phase => FruZone.P5;
    public bool SupportsSolo => true;

    public IReadOnlyList<IScenarioAi> AiStrats => [new FruP5FulgentBladeAi(), new FruP5FulgentBladeJpAi(), new FruP5FulgentBladeAi(lpdu: true)];

    public ScenarioSettings Settings => new(FruP5FulgentBladeSettings.Describe(overrides));
    public object SettingsOverrides => overrides;
    private readonly FruP5FulgentBladeStateOverrides overrides = new();

    public void Run(SimWorld world, int? selectedAi)
    {
        var state = new FruP5FulgentBladeState(world.Rng, overrides);
        if (selectedAi is { } idx && idx < AiStrats.Count)
            ((IScenarioAi<FruP5FulgentBladeState>)AiStrats[idx]).Run(state, world);

        var stage = new FruP5Stage(world);
        world.Events.Add(0f, stage.SpawnPandora);
        new FruP5FulgentBlade(stage, state).Schedule(solo: selectedAi is null);
        FruP5Mitigation.Schedule(stage, FruP5Interludes.FulgentBladeAt[0] - FruP5FulgentBlade.CastAt, until: 43f);
    }
}
