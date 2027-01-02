using System;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Party;
using AnoMech.Core.SimObjects;
using static AnoMech.Scenarios.Fru.FruConstants;
using Actions = AnoMech.Scenarios.Fru.FruActions;

namespace AnoMech.Scenarios.Fru.P1Fatebreaker;

internal sealed class FruP1UtopianSky(FruP1Stage stage, FruP1FatebreakerState state)
{
    // The sword held up: what tells a raised image from the rest.
    private const byte RaisedWeaponModelState = 4;

    // By octant clockwise from north, on the wall.
    private readonly SimEnemy?[] images = new SimEnemy?[8];

    public void Schedule()
    {
        stage.At(0f, SpawnImages);
        stage.At(Judging.Shown, 28.54f, () => stage.BattleTalk(1));
        stage.At(Judging.Shown, 28.62f, () => stage.Fatebreaker?.Cast(state.UtopianStacks ? ActionId.UtopianSkyFire : ActionId.UtopianSkyLightning, animationLock: 3.1f));
        stage.At(Judging.Shown, 32.6f, () => stage.Fatebreaker?.SetTargetable(false));
        // The smoke of his stab covers the screen, and behind it the fog comes in. UNVERIFIED when it comes and when it
        // clears: no log holds the weather.
        stage.At(Judging.Shown, 34f, () => stage.World.Map.SetWeather(WeatherId.UtopianSkyFog, transition: 1f));
        stage.At(Judging.Shown, 48f, () => stage.World.Map.SetWeather(WeatherId.Fatebreaker, transition: 1f));
        stage.At(Judging.Shown, 35.61f, () => OnImages(image => image.AddStatus(StatusId.Concealed, statusParam: 1)));
        // Already there: retail sends their places again now, and cactbot reads the safe line off them.
        stage.At(35.66f, () => OnImages(image => image.SetPosition(image.Placement())));
        stage.At(Judging.Shown, 35.71f, () => OnImages(image => image.PlayActionTimeline(ActionTimelineId.WarpEnd)));
        stage.At(Judging.Shown, 37.78f, () => OnRaisedImages(image => image.SetModelState(RaisedWeaponModelState)));
        stage.At(Judging.Shown, 37.87f, () => OnRaisedImages(image => image.CastFromHelper(ActionId.BlastingZoneCast, at: FruP1Stage.Center, animationLock: 3.1f)));
        stage.At(Judging.Shown, 40.91f, HideImages);
        stage.At(Judging.Shown, 46.9f, () => OnRaisedImages(image => image.RemoveStatus(StatusId.Concealed)));
        stage.At(46.95f, () => OnRaisedImages(image => image.Cast(Actions.BlastingZone)));
        stage.At(Judging.Shown, 47.7f, () => OnRaisedImages(image => image.SetModelState(0)));
        stage.At(47.74f, SinboundFireOrThunder);
        if (RaiseDrill.Armed) WalkABotIntoThePlayer();
        stage.At(Judging.Shown, 49.33f, () => OnRaisedImages(image => image.PlayActionTimeline(ActionTimelineId.WarpStart)));
    }

    // Not a tank or healer: somebody has to do the raising.
    private void WalkABotIntoThePlayer()
    {
        SimPartyNpc? clumsy = null;
        for (var at = 44.5f; at < 47.7f; at += 0.4f)
            stage.At(Judging.None, at, () =>
            {
                if (stage.World.Party.Player is not { } player) return;
                clumsy ??= stage.World.Party.ActiveMembers().OfType<SimPartyNpc>()
                    .Where(b => b.Role is PartyRole.MeleeDpsA or PartyRole.MeleeDpsB or PartyRole.PhysRangedDps or PartyRole.CasterDps)
                    .MinBy(b => Vector3.Distance(b.Position, player.Position));
                clumsy?.MoveTo(player.Position);
            });
    }

    private void SpawnImages()
    {
        for (var octant = 0; octant < images.Length; octant++)
            images[octant] = stage.SpawnImage(new Placement(FruP1FatebreakerState.Point(octant, Geometry.ArenaRadius), 0f).Face(Vector3.Zero));
    }

    private void OnImages(Action<SimEnemy> act)
    {
        foreach (var image in images)
            if (image is not null) act(image);
    }

    private void OnRaisedImages(Action<SimEnemy> act)
    {
        foreach (var octant in state.RaisedImages)
            if (images[octant] is { } image) act(image);
    }

    private void HideImages()
    {
        for (var octant = 0; octant < images.Length; octant++)
            images[octant]?.PlayActionTimeline(state.RaisedImages.Contains(octant) ? TimelineId.RaisedImageHide : TimelineId.ImageHide);
    }

    private void SinboundFireOrThunder()
    {
        foreach (var role in Enum.GetValues<PartyRole>())
            if (state.TakesUtopianHit(role) && stage.Living(role) is { } target)
                stage.Fatebreaker?.CastFromHelper(state.UtopianStacks ? Actions.SinboundFire : Actions.SinboundThunder, target, at: FruP1Stage.Center);
    }
}
