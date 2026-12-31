using System.Collections.Generic;
using System.Numerics;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Ai;
using AnoMech.Core.SimObjects;

namespace AnoMech.Scenarios.Fru.P2Usurper;

// From Absolute Zero on.
public sealed class FruP2IntermissionScenario : IScenario
{
    public string Name => "Intermission";
    public IPhase Phase => FruZone.P2;

    public IReadOnlyList<IScenarioAi> AiStrats => [new FruP2IntermissionAi(), new FruP2IntermissionAi(lpdu: true), new FruP2IntermissionAi(jp: true)];

    public ScenarioSettings Settings => new(FruP2IntermissionSettings.Describe(overrides));
    public object SettingsOverrides => overrides;
    private readonly FruP2IntermissionStateOverrides overrides = new();

    private FruP2Intermission intermission = null!;

    public void Run(SimWorld world, int? selectedAi)
    {
        var state = new FruP2IntermissionState(world.Rng, overrides);
        if (selectedAi is { } idx && idx < AiStrats.Count)
            ((IScenarioAi<FruP2IntermissionState>)AiStrats[idx]).Run(state, world);

        var stage = new FruP2Stage(world);
        world.Events.Add(0f, () => stage.SpawnLightUsurper(new Placement(Vector3.Zero, 0f)));
        world.Events.Add(0.6f, stage.TakeUpTheBattlePose);
        new FruP2AbsoluteZero(stage).Schedule();
        FruP2Mitigation.Schedule(stage, FruP2AbsoluteZero.PhaseStart);
        FruP2Interludes.ScheduleAutoAttacks(stage, FruP2AbsoluteZero.PhaseStart);
        intermission = new FruP2Intermission(stage, state);
        intermission.Schedule();
    }

    public void Tick(float delta, float elapsed) => intermission.Tick(elapsed);
}
