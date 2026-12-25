using System.Numerics;
using AnoMech.Core.Game;
using AnoMech.Core.SimObjects;
using static AnoMech.Scenarios.Fru.FruConstants;

namespace AnoMech.Scenarios.Fru.P1Fatebreaker;

internal sealed class FruP1ImageCyclonicBreak(FruP1Stage stage, FruP1FatebreakerState state)
{
    private SimEnemy? image;

    public void Schedule()
    {
        stage.At(43f, () => image = stage.SpawnImage(new Placement(Vector3.Zero, 0f)));
        stage.At(Judging.Shown, 45.28f, () => image?.PlayActionTimeline(ActionTimelineId.WarpEnd));
        stage.At(Judging.Shown, 46.42f, () => image?.Cast(state.ImagePairs ? ActionId.ImageCyclonicBreakFire : ActionId.ImageCyclonicBreakLightning, animationLock: 3.44f));
        stage.At(54.02f, () => stage.BaitCyclonicBreak(image));
        stage.At(56.11f, () => stage.PairsOrSpread(image, state.ImagePairs));
        stage.At(Judging.Shown, 56.84f, () => image?.PlayActionTimeline(ActionTimelineId.WarpStart));
    }
}
