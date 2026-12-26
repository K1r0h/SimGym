using System.Collections.Generic;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Ai;
using AnoMech.Core.SimObjects;
using AnoMech.Scenarios.Fru.P5Pandora;

namespace AnoMech.Scenarios.Fru.P5ParadiseRegained;

public sealed class FruP5ParadiseRegainedScenario : IScenario
{
    public string Name => "Paradise Regained";
    public IPhase Phase => FruZone.P5;

    public IReadOnlyList<IScenarioAi> AiStrats => [new FruP5ParadiseRegainedAi(), new FruP5ParadiseRegainedJpAi()];

    public void DrawSettings() => settingsWindow.Draw();
    public object SettingsOverrides => settingsWindow.Overrides;
    private readonly FruP5ParadiseRegainedSettingsWindow settingsWindow = new();

    private const float PolarizingStrikesAt = 30.35f;

    private FruP5ParadiseRegained? paradise;

    public void Run(SimWorld world, int? selectedAi)
    {
        var state = new FruP5ParadiseRegainedState(world.Rng, settingsWindow.Overrides);
        if (selectedAi is { } idx && idx < AiStrats.Count)
            ((IScenarioAi<FruP5ParadiseRegainedState>)AiStrats[idx]).Run(state, world);

        var stage = new FruP5Stage(world);
        world.Events.Add(0f, stage.SpawnPandora);
        paradise = new FruP5ParadiseRegained(stage, state);
        paradise.Schedule();
        new FruP5PolarizingStrikes(stage).Schedule(PolarizingStrikesAt);
        FruP5Interludes.ScheduleAutoAttacks(stage, FruP5Interludes.ParadiseRegainedAt[0] - FruP5ParadiseRegained.CastAt, until: FruP5Interludes.PolarizingStrikesAt[0]);
    }

    public void Tick(float delta, float elapsed) => paradise?.Tick();
    public void OnActionResolved(ActionResolved resolved) => paradise?.OnActionResolved(resolved);
}
