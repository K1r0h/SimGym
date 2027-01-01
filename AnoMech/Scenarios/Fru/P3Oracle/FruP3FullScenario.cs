using System.Collections.Generic;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Ai;
using AnoMech.Core.SimObjects;
using AnoMech.Scenarios.Fru.P3Apocalypse;
using AnoMech.Scenarios.Fru.P3UltimateRelativity;

namespace AnoMech.Scenarios.Fru.P3Oracle;

// All of P3 on its real timeline, until she is gone. The clock's zero is 5s before Hell's Judgment.
public sealed class FruP3FullScenario : IScenario
{
    public string Name => "Full phase";
    public IPhase Phase => FruZone.P3;
    public ScenarioScope Scope => ScenarioScope.FullPhase;

    public IReadOnlyList<IScenarioAi> AiStrats => [FruP3Ai.Na(), FruP3Ai.Jp(), FruP3Ai.Lpdu()];

    public ScenarioSettings Settings => new(FruP3Settings.Describe(overrides));
    public object SettingsOverrides => overrides;
    private readonly FruP3StateOverrides overrides = new();

    public void Run(SimWorld world, int? selectedAi)
    {
        var state = new FruP3State(world.Rng, overrides);
        if (selectedAi is { } idx && idx < AiStrats.Count) ((FruP3Ai)AiStrats[idx]).Run(state, world);

        var stage = new FruP3Stage(world);
        new FruP3Interludes(stage).Schedule();
        FruP3Mitigation.Schedule(stage, FruP3Mitigation.Dancer(selectedAi));
        world.Events.Add(Judging.None, FruP3UltimateRelativity.PhaseStart, () =>
        {
            var relativity = new FruP3UltimateRelativity(stage, state.UltimateRelativity);
            relativity.Schedule();
            relativity.ScheduleEnd();
        });
        world.Events.Add(Judging.None, FruP3Apocalypse.PhaseStart, () => new FruP3Apocalypse(stage, state.Apocalypse).Schedule());
    }
}
