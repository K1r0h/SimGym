using System.Collections.Generic;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Ai;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.SimObjects;
using AnoMech.Scenarios.Fru.P5FulgentBlade;
using AnoMech.Scenarios.Fru.P5ParadiseRegained;

namespace AnoMech.Scenarios.Fru.P5Pandora;

// All of P5 on its real timeline, to the end of the enrage. The clock's zero is 10s before the first
// Fulgent Blade.
// The spots between the mechanics are one for every region: main tank north, party south of her. UNVERIFIED for JP: the distances.
public sealed class FruP5FullScenario : IScenario
{
    public string Name => "Full phase";
    public IPhase Phase => FruZone.P5;
    public ScenarioScope Scope => ScenarioScope.FullPhase;
    public float BgmSecondsAtStart => -FruP5Interludes.MusicAt;

    public IReadOnlyList<IScenarioAi> AiStrats => strats;
    private readonly IReadOnlyList<IScenarioAi> strats = [FruP5Ai.Na(), FruP5Ai.Jp(), FruP5Ai.Lpdu()];

    public ScenarioSettings Settings => new(FruP5Settings.Describe(overrides));
    public object SettingsOverrides => overrides;
    private readonly FruP5StateOverrides overrides = new();

    // Retail plays a cutscene for this long before the phase, and cooldowns run on through it; the sim skips it.
    public const float CutsceneSeconds = 47.2f;

    private FruP5ParadiseRegained? paradise;

    public void Run(SimWorld world, int? selectedAi)
    {
        var state = new FruP5State(world.Rng, overrides);
        if (selectedAi is { } idx && idx < AiStrats.Count) ((FruP5Ai)AiStrats[idx]).Run(state, world);

        paradise = null;
        world.Events.Add(Judging.None, 0f, () =>
        {
            // A party always has it back by Pandora's Box.
            world.Party.LimitBreak.Set(3f);
            Natives.UserActions.AdvanceCooldowns(CutsceneSeconds);
        });
        var stage = new FruP5Stage(world);
        new FruP5Interludes(stage).Schedule();
        FruP5Mitigation.Schedule(stage);
        for (var i = 0; i < FruP5State.FulgentBlades; i++)
        {
            var time = i;
            world.Events.Add(Judging.None, FruP5Interludes.FulgentBladeAt[time] - FruP5FulgentBlade.CastAt,
                () => new FruP5FulgentBlade(stage, state.FulgentBlade[time]).Schedule());
        }
        for (var i = 0; i < FruP5State.ParadisesRegained; i++)
        {
            var time = i;
            var startsAt = FruP5Interludes.ParadiseRegainedAt[time] - FruP5ParadiseRegained.CastAt;
            world.Events.Add(Judging.None, startsAt, () =>
            {
                paradise = new FruP5ParadiseRegained(stage, state.ParadiseRegained[time]);
                paradise.Schedule(speaks: time == 0);
                new FruP5PolarizingStrikes(stage).Schedule(FruP5Interludes.PolarizingStrikesAt[time] - startsAt, speaks: time == 0);
            });
        }
    }

    public void Tick(float delta, float elapsed) => paradise?.Tick();
    public void OnActionResolved(ActionResolved resolved) => paradise?.OnActionResolved(resolved);
}
