using System.Collections.Generic;
using System.Numerics;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Ai;
using AnoMech.Core.SimObjects;
using AnoMech.Scenarios.Fru.P2LightRampant;
using AnoMech.Scenarios.Fru.P2Usurper;

namespace AnoMech.Scenarios.Fru.P2MirrorMirror;

public sealed class FruP2MirrorMirrorScenario : IScenario
{
    public string Name => "Mirror, Mirror";
    public IPhase Phase => FruZone.P2;

    public IReadOnlyList<IScenarioAi> AiStrats => [new FruP2MirrorMirrorAi(), new FruP2MirrorMirrorAi(lpdu: true), new FruP2MirrorMirrorAi(jp: true)];

    public ScenarioSettings Settings => new(FruP2MirrorMirrorSettings.Describe(overrides));
    public object SettingsOverrides => overrides;
    private readonly FruP2MirrorMirrorStateOverrides overrides = new();

    public void Run(SimWorld world, int? selectedAi)
    {
        var state = new FruP2MirrorMirrorState(world.Rng, overrides);
        if (selectedAi is { } idx && idx < AiStrats.Count)
            ((IScenarioAi<FruP2MirrorMirrorState>)AiStrats[idx]).Run(state, world);

        var stage = new FruP2Stage(world);
        world.Events.Add(0f, () => stage.SpawnLightUsurper(new Placement(Vector3.Zero, 0f)));
        world.Events.Add(0.6f, stage.TakeUpTheBattlePose);
        new FruP2MirrorMirror(stage, state).Schedule();
        FruP2Mitigation.Schedule(stage, FruP2MirrorMirror.PhaseStart, until: FruP2LightRampant.PhaseStart);
        FruP2Interludes.ScheduleAutoAttacks(stage, FruP2MirrorMirror.PhaseStart, until: FruP2MirrorMirror.PhaseStart + FruP2MirrorMirror.BanishAt);
    }
}
