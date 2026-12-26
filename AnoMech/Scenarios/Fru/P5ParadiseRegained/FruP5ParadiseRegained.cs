using System;
using System.Numerics;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Map;
using AnoMech.Core.SimObjects;
using AnoMech.Scenarios.Fru.P5Pandora;
using static AnoMech.Scenarios.Fru.FruConstants;
using static AnoMech.Scenarios.Fru.P5ParadiseRegained.FruP5ParadiseRegainedState;
using Actions = AnoMech.Scenarios.Fru.FruActions;

namespace AnoMech.Scenarios.Fru.P5ParadiseRegained;

// Three towers in turn, and Wings Dark and Light over the first two.
internal sealed class FruP5ParadiseRegained(FruP5Stage stage, FruP5ParadiseRegainedState state)
{
    // When Pandora casts it, on the piece's clock.
    public const float CastAt = 1.3f;

    private readonly SimWorld world = stage.World;
    private SimEnemy? pandora => stage.Pandora;
    private readonly MapEffectTower?[] towers = new MapEffectTower?[3];
    private SimTether? wingTether;
    // Who the first wing goes to: settled as the cast starts, whoever provokes during it.
    private SimCharacter? firstWingTank;

    // speaks: in retail the battle talk comes with the phase's first one only.
    public void Schedule(bool speaks = true)
    {
        world.Events.Add(Judging.None, 0f, stage.Hold.StopFacing);
        world.Events.Add(1f, () => stage.Hold.Target());
        if (speaks) world.Events.Add(1.16f, () => stage.PandoraSays(0x23));
        world.Events.Add(Judging.Shown, 1.3f, () => pandora?.Cast(ActionId.ParadiseRegained, animationLock: 3.1f));
        world.Events.Add(TowerShowAt(0), () => ShowTower(0));
        if (speaks) world.Events.Add(Judging.Shown, 7.27f, () => stage.BattleTalk(0x27, RyneBattleTalk));
        world.Events.Add(8.3f, () =>
        {
            firstWingTank = stage.Hold.Tank;
            pandora?.SetModelState(4);
            TetherWingBait(0);
            pandora?.Cast(state.DarkFirst ? ActionId.WingsDarkThenLight : ActionId.WingsLightThenDark, animationLock: 0.2f);
        });
        world.Events.Add(TowerShowAt(1), () => ShowTower(1));
        world.Events.Add(12.4f, TargetWingBait);
        if (speaks) world.Events.Add(Judging.Shown, 12.4f, () => stage.BattleTalk(0x28, GaiaBattleTalk));
        world.Events.Add(TowerShowAt(2), () => ShowTower(2));
        world.Events.Add(15.5f, () => FaceTank(firstWingTank));
        world.Events.Add(TowerHitAt(0), () => { ResolveTower(0); WingCleave(0); });
        world.Events.Add(16.5f, () => WingBuster(0));
        world.Events.Add(17f, () => TetherWingBait(1));
        world.Events.Add(TowerHitAt(1), () => ResolveTower(1));
        world.Events.Add(Judging.None, 18.8f, () => stage.Hold.SwapTo(PartyRole.OffTank));
        world.Events.Add(19.4f, () => { FaceTank(stage.Hold.Tank); WingCleave(1); });
        world.Events.Add(20.2f, () => { WingBuster(1); pandora?.SetModelState(0); });
        world.Events.Add(20.7f, () => wingTether?.Despawn());
        world.Events.Add(TowerHitAt(2), () => ResolveTower(2));
        world.Events.Add(23.1f, () =>
        {
            pandora?.SetRotation(MathF.PI);
            stage.Hold.SwapTo(PartyRole.MainTank);
            stage.Hold.Target();
        });
    }

    public void Tick()
    {
        foreach (var tower in towers) tower?.Tick(world.Party);
    }

    private void ShowTower(int tower)
    {
        var slot = state.TowerSlot(tower);
        world.Map.AddEffect(MapEffect.TowerShow, slot);
        world.Map.AddEffect(MapEffect.TowerBase, (byte)(slot - MapEffect.ParadiseFirstTower + MapEffect.ParadiseFirstTowerBase));
        towers[tower] = new MapEffectTower(world.Map, slot, state.TowerPosition(tower), TowerRadius, MapEffect.TowerOccupied[..2], MapEffect.DarklitTowerEmpty);
    }

    private void FaceTank(SimCharacter? tank)
    {
        if ((tank.IsAlive() ? tank : stage.Hold.Tank) is { } facing) pandora?.Face(facing);
    }

    private void ResolveTower(int tower)
    {
        towers[tower] = null;
        world.Map.AddEffect(MapEffect.TowerHide, state.TowerSlot(tower));
        pandora?.CastFromHelper(Actions.ParadiseTowerExplosion, at: new Placement(state.TowerPosition(tower), 0f).Face(Vector3.Zero));
    }

    public void OnActionResolved(ActionResolved resolved)
        => Towers.ResolveTower(world, resolved, ActionId.ParadiseTowerExplosion, Actions.ParadiseTowerFailure, minSoakers: 2);

    // The buster goes to whoever the tether holds: the nearest player for dark, the farthest for light.
    private void TetherWingBait(int wing)
    {
        wingTether?.Despawn();
        wingTether = state.IsDark(wing)
            ? world.Tether(pandora, End.ClosestPlayer(), TetherId.WingsDark)
            : world.Tether(pandora, End.FarthestPlayer(), TetherId.WingsLight);
    }

    private void TargetWingBait()
    {
        if (wingTether?.B is { } bait) pandora?.SetTarget(bait, follow: false);
    }

    private void WingCleave(int wing) => pandora?.Cast(state.IsDark(wing) ? Actions.WingsCleaveDark : Actions.WingsCleaveLight);

    private void WingBuster(int wing)
    {
        if (wingTether?.B is not { } bait) return;
        pandora?.CastFromHelper(state.IsDark(wing) ? Actions.WingsBusterDark : Actions.WingsBusterLight, bait,
            at: new Placement(Vector3.Zero, MathF.PI));
    }
}
