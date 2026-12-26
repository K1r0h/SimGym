using System.Numerics;
using AnoMech.Core.Game;
using AnoMech.Core.SimObjects;
using static AnoMech.Scenarios.Fru.FruConstants;
using Actions = AnoMech.Scenarios.Fru.FruActions;

namespace AnoMech.Scenarios.Fru.P2Usurper;

// The enrage, as it goes off once she is low enough: a raidwide the party lives through, then a push
// that freezes everyone where they land. A run without damage checks always goes this way.
internal sealed class FruP2AbsoluteZero(FruP2Stage stage)
{
    // Where Absolute Zero sits on the clock of a full P2.
    public const float PhaseStart = 168.93f;

    private readonly SimWorld world = stage.World;
    private SimEnemy? usurper => stage.Usurper;

    public void Schedule()
    {
        world.Events.Add(Judging.Shown, 5f, () => usurper?.Cast(ActionId.AbsoluteZeroCast, animationLock: 2.1f));
        world.Events.Add(Judging.None, 14.97f, stage.Hold.StopFacing);
        world.Events.Add(Judging.Shown, 14.97f, () => usurper?.SetTargetable(false));
        world.Events.Add(Judging.None, 14.97f, () => world.Damage.Decide());
        world.Events.Add(15.86f, AbsoluteZero);
        world.Events.Add(Judging.Shown, 17.54f, () => world.Damage.AfterCheck(() => usurper?.SetModelState(7)));
        world.Events.Add(18.19f, () => world.Damage.AfterCheck(() => usurper?.CastFromHelper(Actions.SwellingFrost, at: new Placement(Vector3.Zero, 0f))));
    }

    private void AbsoluteZero()
    {
        if (world.Damage.Missed) usurper?.CastFromHelper(ActionId.AbsoluteZeroEnrage, at: new Placement(Vector3.Zero, 0f));
        else usurper?.CastFromHelper(Actions.AbsoluteZero, at: new Placement(Vector3.Zero, 0f));
    }
}
