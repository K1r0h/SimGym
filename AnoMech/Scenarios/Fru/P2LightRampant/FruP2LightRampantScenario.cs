using System.Collections.Generic;
using System.Numerics;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Ai;
using AnoMech.Core.SimObjects;
using AnoMech.Scenarios.Fru.P2Usurper;

namespace AnoMech.Scenarios.Fru.P2LightRampant;

public sealed class FruP2LightRampantScenario : IScenario
{
    public string Name => "Light Rampant";
    public IPhase Phase => FruZone.P2;

    public IReadOnlyList<IScenarioAi> AiStrats => [new FruP2LightRampantAi(), new FruP2LightRampantJpAi()];

    public void DrawSettings() => settingsWindow.Draw();
    public void DrawPerPlayerSettings() => settingsWindow.DrawPerPlayer();
    public object SettingsOverrides => settingsWindow.Overrides;
    public IReadOnlyList<string> SettingsConflicts => settingsWindow.Overrides.Validate().Problems;
    private readonly FruP2LightRampantSettingsWindow settingsWindow = new();

    private FruP2LightRampant lightRampant = null!;

    public void Run(SimWorld world, int? selectedAi)
    {
        var ai = selectedAi is { } idx && idx < AiStrats.Count ? (IScenarioAi<FruP2LightRampantState>)AiStrats[idx] : null;
        var state = new FruP2LightRampantState(world.Rng, world.Party.PlayerRole, settingsWindow.Overrides, (ai as IFruP2LightRampantChainRing)?.ClockwiseRing);
        ai?.Run(state, world);

        var stage = new FruP2Stage(world);
        world.Events.Add(0f, () => stage.SpawnLightUsurper(new Placement(new Vector3(8.66f, 0, 10.06f), -2.43f)));
        world.Events.Add(0.6f, stage.TakeUpTheBattlePose);
        lightRampant = new FruP2LightRampant(stage, state);
        lightRampant.Schedule();
        FruP2Interludes.ScheduleAutoAttacks(stage, FruP2LightRampant.PhaseStart, until: FruP2LightRampant.PhaseStart + FruP2LightRampant.HouseOfLightAt);
    }

    public void OnActionResolved(ActionResolved resolved) => lightRampant.OnActionResolved(resolved);
    public void OnTetherEnded(TetherEnded ended) => lightRampant.OnTetherEnded(ended);
    public void OnStatusAdded(StatusAdded added) => lightRampant.OnStatusAdded(added);

    public void Tick(float delta, float elapsed) => lightRampant.Tick(elapsed);
}
