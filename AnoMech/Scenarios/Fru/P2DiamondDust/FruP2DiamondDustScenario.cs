using System.Collections.Generic;
using System.Numerics;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Ai;
using AnoMech.Core.SimObjects;
using AnoMech.Scenarios.Fru.P2Usurper;

namespace AnoMech.Scenarios.Fru.P2DiamondDust;

public sealed class FruP2DiamondDustScenario : IScenario
{
    public string Name => "Diamond Dust";
    public IPhase Phase => FruZone.P2;

    public IReadOnlyList<IScenarioAi> AiStrats => [new FruP2DiamondDustAi(), new FruP2DiamondDustJpAi()];

    public void DrawSettings() => settingsWindow.Draw();
    public object SettingsOverrides => settingsWindow.Overrides;
    private readonly FruP2DiamondDustSettingsWindow settingsWindow = new();

    private FruP2DiamondDust diamondDust = null!;

    public void Run(SimWorld world, int? selectedAi)
    {
        var state = new FruP2DiamondDustState(world.Rng, settingsWindow.Overrides);
        if (selectedAi is { } idx && idx < AiStrats.Count)
            ((IScenarioAi<FruP2DiamondDustState>)AiStrats[idx]).Run(state, world);

        var stage = new FruP2Stage(world);
        world.Events.Add(0f, () => stage.SpawnUsurper(new Placement(Vector3.Zero, 0f)));
        diamondDust = new FruP2DiamondDust(stage, state);
        diamondDust.Schedule();
    }

    public void OnActionResolved(ActionResolved resolved) => diamondDust.OnActionResolved(resolved);

    public void Tick(float delta, float elapsed) => diamondDust.Tick(elapsed);
}
