using System;
using System.Numerics;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Party;
using AnoMech.Core.SimObjects;
using static AnoMech.Scenarios.Fru.FruConstants;
using Actions = AnoMech.Scenarios.Fru.FruActions;

namespace AnoMech.Scenarios.Fru.P2Usurper;

// What P2 does between its mechanics: her entrance, the slaps, Hallowed Ray and the auto-attacks.
internal sealed class FruP2Interludes(FruP2Stage stage, FruP2State state)
{
    public const float HallowedRayAt = 78.56f;

    private static readonly float[] AutoAttacksAt =
        [17.18f, 20.22f, 72.95f, 81f, 84.04f, 90.11f, 93.14f, 102.2f, 105.24f, 108.27f, 111.29f, 119.35f, 122.39f, 130.43f, 159.54f, 167.58f, 170.6f];

    private readonly SimWorld world = stage.World;

    public void Schedule()
    {
        world.Events.Add(0f, () => stage.SpawnUsurper(new Placement(Vector3.Zero, MathF.PI), SpawnVisibility.HiddenUntilShown));
        world.Events.Add(Judging.Shown, 0.1f, () => stage.Usurper?.PlayActionTimeline(ActionTimelineId.WarpEnd));
        world.Events.Add(Judging.Shown, 0.1f, () => stage.Usurper?.SetTargetable(true));
        world.Events.Add(5f, () => Slap(first: true));
        world.Events.Add(Judging.Shown, 10.74f, () => stage.Usurper?.SetModelState(5));
        world.Events.Add(11.62f, () => Slap(first: false));
        world.Events.Add(Judging.Shown, 14.95f, () => stage.Usurper?.SetModelState(0));
        world.Events.Add(Judging.Shown, 17.18f, () => stage.Usurper?.SetModelState(4));
        world.Events.Add(72.95f, MarkHallowedRay);
        world.Events.Add(Judging.Shown, 73.05f, () => stage.Usurper?.Cast(ActionId.HallowedRayCast, animationLock: 0.4f));
        world.Events.Add(Judging.Hit, HallowedRayAt, HallowedRay);
        foreach (var at in AutoAttacksAt) world.Events.Add(Judging.None, at, AutoAttack);
    }

    // Both on the tank who took her at the pull.
    private void Slap(bool first)
    {
        if (stage.Living(PartyRole.OffTank) is { } tank) stage.Usurper?.Cast(first ? Actions.QuadrupleSlapFirst : Actions.QuadrupleSlapSecond, tank);
    }

    private void MarkHallowedRay() => stage.Usurper?.AttachLockonVfx(LockonId.HallowedRay, stage.Living(state.HallowedRayTarget));

    private void HallowedRay()
    {
        if (stage.Living(state.HallowedRayTarget) is { } target) stage.Usurper?.Cast(Actions.HallowedRay, target);
    }

    private void AutoAttack()
    {
        if ((stage.Living(PartyRole.MainTank) ?? stage.Living(PartyRole.OffTank)) is { } tank) stage.Usurper?.Cast(Actions.UsurperAutoAttack, tank);
    }
}
