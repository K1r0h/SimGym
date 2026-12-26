using System.Collections.Generic;
using System.Numerics;
using AnoMech.Core.EnemyActions;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Party;
using AnoMech.Core.SimObjects;
using static AnoMech.Scenarios.Fru.FruConstants;
using static AnoMech.Scenarios.Fru.P1Fatebreaker.FruP1FatebreakerState;
using Actions = AnoMech.Scenarios.Fru.FruActions;

namespace AnoMech.Scenarios.Fru.P1Fatebreaker;

// Three towers on one side that need six between them, behind a line that either widens or knocks
// away from itself, while the Powder Mark explodes on the tanks. Then the enrage.
internal sealed class FruP1Towers(FruP1Stage stage, FruP1FatebreakerState state)
{
    private const float TowerRadius = 16f;
    private const float TowerOctants = 35f / 45f;
    private const float EnrageAt = 148.78f;
    // Retail kills him anywhere from here to the end of his enrage.
    private const float DefeatedAt = 157.3f;
    // After he stops, before Phase 2 begins.
    private const float DiesAt = 159.3f;

    private readonly Dictionary<uint, int> soakersByAction = [];

    // North to south.
    public static Vector3 TowerSpot(int tower, bool east)
        => Point((east ? 2f : 6f) + (tower - 1) * (east ? TowerOctants : -TowerOctants), TowerRadius);

    public void Schedule()
    {
        stage.At(123.05f, stage.PowderMarkTrail);
        stage.At(Judging.None, 127.3f, () => stage.Hold.SwapTo(PartyRole.OffTank));
        // The line goes by his facing.
        stage.At(Judging.None, 131.02f, stage.Hold.StopFacing);
        stage.At(131.02f, () => stage.Fatebreaker?.SetPosition(FruP1Stage.Center));
        stage.At(Judging.Shown, 133.12f, CastLine);
        stage.At(Judging.Shown, 133.12f, CastTowers);
        stage.At(Judging.None, 143.6f, stage.Hold.Face);
        stage.AutoAttacks(121.49f, 130.44f, 143.67f, 146.71f);
        stage.At(144.14f, stage.ExplodePowderMark);
        stage.At(Judging.Shown, 148.7f, () => stage.BattleTalk(2));
        stage.At(Judging.Shown, EnrageAt, () => stage.Fatebreaker?.Cast(ActionId.BurnishedGloryEnrage));
        stage.At(Judging.None, DefeatedAt, () => stage.World.Damage.Decide(within: EnrageAt + FruDamageChecks.EnrageLandsAfter - DefeatedAt));
        stage.At(DefeatedAt, () => stage.World.Damage.AfterCheck(Defeat));
        stage.At(DiesAt, () => stage.World.Damage.AfterCheck(() => stage.Fatebreaker?.Defeat(corpseFadeDelay: 1f)));
    }

    private void CastLine()
    {
        if (state.TowersKnockback) FruP1Stage.Line(stage.Fatebreaker, Actions.TowersBurntStrikeFire, Actions.TowersBlastburn, FruP1Stage.Center);
        else FruP1Stage.Line(stage.Fatebreaker, Actions.TowersBurntStrikeLightning, Actions.TowersBurnout, FruP1Stage.Center);
    }

    private void CastTowers()
    {
        for (var tower = 0; tower < state.TowerSoakers.Count; tower++)
        {
            var needed = state.TowerSoakers[tower];
            var explosion = (state.TowersKnockback ? Actions.FireExplosions : Actions.LightningExplosions)[needed - 1];
            soakersByAction[explosion.ActionId] = needed;
            stage.Fatebreaker?.CastFromHelper(explosion, at: new Placement(TowerSpot(tower, state.TowersEast), 0f));
        }
    }

    public void OnActionResolved(ActionResolved resolved)
    {
        if (!soakersByAction.TryGetValue(resolved.Action.ActionId, out var needed)) return;
        Towers.ResolveTower(stage.World, resolved, resolved.Action.ActionId,
            state.TowersKnockback ? Actions.FireUnmitigatedExplosion : Actions.LightningUnmitigatedExplosion, needed);
    }

    private void Defeat()
    {
        stage.Fatebreaker?.CancelCast(CastCancelReason.Cancelled);
        stage.Fatebreaker?.SetTargetable(false);
    }
}
