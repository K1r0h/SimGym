using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.EnemyActions;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Party;
using AnoMech.Core.SimObjects;
using static AnoMech.Scenarios.Fru.FruConstants;
using static AnoMech.Scenarios.Fru.P1Fatebreaker.FruP1FatebreakerState;
using Actions = AnoMech.Scenarios.Fru.FruActions;

namespace AnoMech.Scenarios.Fru.P1Fatebreaker;

// A widening line west to east, a line north to south that knocks away from itself, four small and
// four large circles, and a stack on each of two tethered players.
internal sealed class FruP1TurnOfTheHeavens(FruP1Stage stage, FruP1FatebreakerState state)
{
    private const float HaloRadius = 15f;
    // The lines are aimed from this far behind the image that swings them.
    private const float LineReach = 40f;

    private static readonly Placement West = new(new Vector3(-Geometry.ArenaRadius, 0, 0), MathF.PI / 2f);
    private static readonly Placement North = new(new Vector3(0, 0, -Geometry.ArenaRadius), 0f);

    private readonly List<(SimEnemy Halo, bool Large)> halos = [];
    private SimEnemy? caller, westImage, northImage, eastFaith, westFaith;

    public void Schedule()
    {
        stage.At(50f, SpawnImages);
        stage.At(53.51f, () => Show(caller, westImage));
        stage.At(54.54f, () => caller?.Cast(state.TurnFire ? ActionId.TurnOfTheHeavensFire : ActionId.TurnOfTheHeavensLightning, animationLock: 2.44f));
        stage.At(54.52f, () => Line(westImage, Actions.TurnBurntStrikeLightning, Actions.TurnBurnout, West));
        stage.At(59.43f, () => Show(northImage));
        stage.At(60.55f, () => Line(northImage, Actions.TurnBurntStrikeFire, Actions.TurnBlastburn, North));
        stage.At(61.44f, () => Show(eastFaith, westFaith));
        stage.At(61.76f, SpawnHalos);
        stage.At(62.5f, TetherFaith);
        stage.At(62.56f, () => OnFaith((image, _) => image.Cast(ActionId.BoundOfFaith)));
        stage.At(63.96f, () => Hide(caller));
        stage.At(64.6f, CastBrightfire);
        stage.At(66.59f, () => Hide(westImage));
        stage.At(72.6f, () => Hide(northImage));
        stage.At(73.17f, () => OnFaith(stage.FloatingFetters));
        stage.At(75.21f, () => OnFaith((image, role) => stage.SolemnCharge(image, Actions.BoundSolemnCharge, role)));
        stage.At(75.88f, DespawnHalos);
        stage.At(76.53f, () => OnFaith(Sinsmoke));
        stage.At(77.95f, () => stage.Fatebreaker?.PlayActionTimeline(ActionTimelineId.WarpEnd));
        stage.At(77.99f, () => stage.Fatebreaker?.SetTargetable(true));
        stage.At(78.28f, () => Hide(eastFaith, westFaith));
        stage.At(79.12f, stage.BurnishedGlory);
    }

    private void SpawnImages()
    {
        caller = stage.SpawnImage(new Placement(new Vector3(0, 0, -7.5f), 0f));
        westImage = stage.SpawnImage(West);
        northImage = stage.SpawnImage(North);
        eastFaith = stage.SpawnImage(new Placement(Point(3, Geometry.ArenaRadius), 0f).Face(Vector3.Zero));
        westFaith = stage.SpawnImage(new Placement(Point(5, Geometry.ArenaRadius), 0f).Face(Vector3.Zero));
    }

    private static void Show(params SimEnemy?[] images)
    {
        foreach (var image in images) image?.PlayActionTimeline(ActionTimelineId.WarpEnd);
    }

    private static void Hide(params SimEnemy?[] images)
    {
        foreach (var image in images) image?.PlayActionTimeline(ActionTimelineId.WarpStart);
    }

    private static void Line(SimEnemy? image, EnemyAction strike, EnemyAction followUp, Placement from)
    {
        var origin = from.MoveForward(-LineReach).Position;
        image?.Cast(strike, origin);
        image?.CastFromHelper(followUp, origin, at: from);
    }

    // The poles split: south goes with the east, north with the west.
    private static bool OnEastSide(int octant) => octant is >= 1 and <= 4;

    private void SpawnHalos()
    {
        for (var octant = 0; octant < 8; octant++)
        {
            var large = OnEastSide(octant) == state.LargeCirclesEast;
            var flame = large == state.TurnFire;
            var halo = stage.World.SpawnEnemy(new EnemySpawnConfig(
                BNpcBaseId: flame ? BNpcBaseId.HaloOfFlame : BNpcBaseId.HaloOfLevin,
                NameId: flame ? BNpcNameId.HaloOfFlame : BNpcNameId.HaloOfLevin,
                Level: Level,
                EnemyList: EnemyListMode.Never,
                Placement: new Placement(Point(octant, HaloRadius), 0f).Face(Vector3.Zero),
                LayoutId: flame ? LayoutId.HaloOfFlame : LayoutId.HaloOfLevin));
            if (halo is not null) halos.Add((halo, large));
        }
    }

    private void CastBrightfire()
    {
        foreach (var (halo, large) in halos) halo.Cast(large ? Actions.BrightfireLarge : Actions.BrightfireSmall);
    }

    private void DespawnHalos()
    {
        foreach (var (halo, _) in halos) halo.Despawn();
    }

    private void OnFaith(Action<SimEnemy, PartyRole> act)
    {
        if (eastFaith is not null) act(eastFaith, state.BoundFromEast);
        if (westFaith is not null) act(westFaith, state.BoundFromWest);
    }

    private void TetherFaith() => OnFaith((image, role) =>
    {
        if (stage.Living(role) is not { } target) return;
        stage.World.Tether(image, target, TetherId.FaithFire, duration: 10.6f);
        target.AddStatus(StatusId.Prey, 14.1f);
        target.AddStatus(StatusId.FatedBurnMark, 15f);
    });

    private void Sinsmoke(SimEnemy image, PartyRole role)
    {
        if (stage.Living(role) is { } target) image.CastFromHelper(Actions.BoundSinsmoke, target, at: FruP1Stage.Center);
    }
}
