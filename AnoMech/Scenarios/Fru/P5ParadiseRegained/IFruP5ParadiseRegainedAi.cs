using AnoMech.Core.Game.Ai;

namespace AnoMech.Scenarios.Fru.P5ParadiseRegained;

public interface IFruP5ParadiseRegainedAi : IScenarioAi<FruP5ParadiseRegainedState>
{
    // Without Polarizing Strikes, which the full phase times itself.
    void Towers(FruP5ParadiseRegainedState state, AiManager ai);
}
