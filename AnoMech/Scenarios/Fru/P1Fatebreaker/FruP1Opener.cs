using AnoMech.Core.Game;
using static AnoMech.Scenarios.Fru.FruConstants;

namespace AnoMech.Scenarios.Fru.P1Fatebreaker;

// Cyclonic Break, and the Powder Mark Trail that explodes during Utopian Sky.
internal sealed class FruP1Opener(FruP1Stage stage, FruP1FatebreakerState state)
{
    public void Schedule()
    {
        stage.At(Judging.Shown, 5f, () => stage.Fatebreaker?.Cast(state.OpenerPairs ? ActionId.CyclonicBreakFire : ActionId.CyclonicBreakLightning, animationLock: 3.44f));
        stage.At(12.11f, () => stage.BaitCyclonicBreak(stage.Fatebreaker));
        stage.At(14.19f, () => stage.PairsOrSpread(stage.Fatebreaker, state.OpenerPairs));
        stage.At(16.98f, stage.PowderMarkTrail);
        stage.SwapTanksAfterTheFirstMark();
        stage.AutoAttacks(24.37f, 27.41f);
        stage.At(38.06f, stage.ExplodePowderMark);
    }
}
