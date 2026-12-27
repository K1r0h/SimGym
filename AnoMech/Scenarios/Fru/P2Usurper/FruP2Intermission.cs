using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game;
using AnoMech.Core.SimObjects;
using static AnoMech.Scenarios.Fru.FruConstants;
using static AnoMech.Scenarios.Fru.P2Usurper.FruP2IntermissionState;
using Actions = AnoMech.Scenarios.Fru.FruActions;

namespace AnoMech.Scenarios.Fru.P2Usurper;

// The crystals between P2 and P3, on the clock of the Absolute Zero that freezes the party. Each
// crystal of darkness aims a cone at whoever is nearest, each crystal of light drops a storm on
// whoever is nearest and tethers them for its ray. The Ice Veil can be hurt once the four crystals of
// light are gone. The crystals fall when the state says, or before as their HP runs out, and what damage they still had to take is asked
// of the party on the veil (FruDamageChecks). Junction ends it,
// and the Usurper is gone as the Oracle of Darkness appears.
// Not shown: Gaia, who breaks the veil in retail; her spawn packet's look was never captured.
internal sealed class FruP2Intermission(FruP2Stage stage, FruP2IntermissionState state)
{
    private const float UsurperGoneAt = 107.6f;
    private const float EndlessIceAgeAt = 41.77f;
    private const float EndlessIceAgeLandsAfter = 39.97f;
    private const float VeilBreaksAt = 79.98f;
    private const float RayPuddleShowsAfterRay = 0.58f;
    // UNVERIFIED: players are still in one 0.8s after it shows, unhurt, and nobody stays longer.
    private const float RayPuddleArmsAfterShowing = 1.5f;
    private const float RayPuddleFadesAfterShowing = 8.83f;
    private const float RayPuddleLastsAfterShowing = 12.03f;

    private readonly SimWorld world = stage.World;
    private readonly float startedAt = stage.World.Events.Elapsed;
    private readonly FruHolyPuddles puddles = new(radius: 4f, eObjId: EObjId.HiemalRayPuddle);
    private readonly SimEnemy?[] lights = new SimEnemy?[4];
    private readonly SimCharacter?[] rayTargets = new SimCharacter?[4];
    private readonly List<SimEnemy?> darks = [];
    private SimEnemy? veil;
    private double damageOwed;

    public void Schedule()
    {
        world.Events.Add(Judging.Shown, 31.09f, () => world.Map.AddEffect(MapEffect.IntermissionStageShow, MapEffect.IntermissionStage));
        world.Events.Add(31.09f, () => stage.Usurper?.AddStatus(StatusId.UsurperFrozen, statusParam: 0xAB));
        world.Events.Add(36.94f, SpawnCrystals);
        world.Events.Add(40.76f, SealTheVeil);
        world.Events.Add(Judging.Shown, EndlessIceAgeAt, CastEndlessIceAge);
        for (var round = 0; round < BlizzardRounds; round++) world.Events.Add(BlizzardAt(round), SinboundBlizzard);
        for (var round = 0; round < StormRounds; round++)
        {
            world.Events.Add(StormAt(round), HiemalStorm);
            world.Events.Add(StormAt(round) + 3.38f, StormVisual);
        }
        world.Events.Add(52.83f, TetherTheNearest);
        for (var round = 0; round < RayRounds; round++)
        {
            var r = round;
            world.Events.Add(RayAt(r) - FruHolyPuddles.SnapshotBeforeHit, SnapshotRayTargets);
            world.Events.Add(RayAt(r), () => HiemalRay(r));
        }
        for (var crystal = 0; crystal < lights.Length; crystal++)
        {
            var c = crystal;
            world.Events.Add(state.LightFallsAt[c], () => Shatter(c));
        }
        world.Events.Add(Judging.None, VeilBreaksAt, () => world.Damage.Decide(within: EndlessIceAgeAt + EndlessIceAgeLandsAfter - VeilBreaksAt, lastFloor: 0f));
        world.Events.Add(Judging.None, VeilBreaksAt, () => world.Damage.AfterCheck(() => veil?.CancelCast(CastCancelReason.Cancelled)));
        world.Events.Add(Judging.None, VeilBreaksAt, () => world.Damage.AfterCheck(() => darks.ForEach(dark => dark?.FadeOut())));
        world.Events.Add(Judging.Shown, 80f, () => world.Damage.AfterCheck(ReleaseTheUsurper));
        world.Events.Add(82.01f, () => world.Damage.AfterCheck(() => veil?.Defeat(corpseFadeDelay: 6.07f)));
        world.Events.Add(Judging.Shown, 80f, () => world.Damage.AfterCheck(() => world.Map.AddEffect(MapEffect.IntermissionStageHide, MapEffect.IntermissionStage)));
        world.Events.Add(Judging.Shown, 80f, () => world.Damage.AfterCheck(() => world.Map.AddEffect(MapEffect.IntermissionStageShow, MapEffect.IntermissionEnd)));
        world.Events.Add(Judging.Shown, 86f, () => world.Map.AddEffect(MapEffect.IntermissionStageHide, MapEffect.IntermissionEnd));
        world.Events.Add(Judging.Shown, 93.2f, () => stage.Usurper?.SetModelState(0));
        world.Events.Add(Judging.Hit, 93.29f, () => stage.Usurper?.CastFromHelper(Actions.Junction, at: new Placement(Vector3.Zero, 0f)));
        world.Events.Add(Judging.Shown, 105.32f, () => stage.Usurper?.PlayActionTimeline(TimelineId.UsurperHide));
        world.Events.Add(Judging.None, UsurperGoneAt, () => stage.Usurper?.Despawn());
    }

    public void Tick(float elapsed) => puddles.BleedWhoeverStandsIn(world, elapsed - startedAt, "stepped in a Hiemal Ray puddle");

    private SimEnemy? SpawnCrystal(uint baseId, uint nameId, uint layoutId, Placement placement, bool targetable)
        => world.SpawnEnemy(new EnemySpawnConfig(
            BNpcBaseId: baseId,
            NameId: nameId,
            Level: Level,
            Targetable: targetable,
            Placement: placement,
            LayoutId: layoutId));

    private void SpawnCrystals()
    {
        for (var i = 0; i < 4; i++)
        {
            lights[i] = SpawnCrystal(BNpcBaseId.CrystalOfLight, BNpcNameId.CrystalOfLight, LayoutId.CrystalOfLight, new Placement(Light(i), 0f).Face(Vector3.Zero), targetable: true);
            darks.Add(SpawnCrystal(BNpcBaseId.CrystalOfDarkness, BNpcNameId.CrystalOfDarkness, LayoutId.CrystalOfDarkness, new Placement(Dark(i), 0f).Face(2 * Dark(i)), targetable: true));
        }
        veil = SpawnCrystal(BNpcBaseId.IceVeil, BNpcNameId.IceVeil, LayoutId.IceVeil, new Placement(Vector3.Zero, 0f), targetable: false);
        if (!world.Damage.Racing) return;
        world.Damage.Begin(FruDamageChecks.Intermission);
        foreach (var light in lights) world.Damage.Track(light, FruDamageChecks.CrystalOfLightHealth);
        for (var crystal = 0; crystal < lights.Length; crystal++)
        {
            var c = crystal;
            world.Damage.WhenBeaten(lights[c], () => Shatter(c));
        }
    }

    // The damage check does the killing, and says why.
    private void CastEndlessIceAge()
    {
        if (world.Damage.Racing) veil?.Cast(ActionId.EndlessIceAge);
        else veil?.Cast(Actions.EndlessIceAge);
    }

    private void SealTheVeil()
    {
        veil?.SetTargetable(true);
        veil?.AddStatus(StatusId.Invincibility);
        foreach (var crystal in lights.Concat(darks))
            if (crystal is { Dead: false }) world.Tether(crystal, veil, TetherId.IceVeilSeal);
    }

    private SimCharacter? NearestTo(Vector3 spot) => world.Party.ActiveMembers().MinBy(m => Vector3.Distance(m.Position, spot));

    private void SinboundBlizzard()
    {
        foreach (var dark in darks)
        {
            if (dark is null || NearestTo(dark.Position) is not { } target) continue;
            dark.Cast(ActionId.SinboundBlizzardCast, animationLock: 2.1f);
            dark.CastFromHelper(Actions.SinboundBlizzard, at: new Placement(dark.Position, 0f).Face(target.Position));
        }
    }

    private IEnumerable<SimEnemy> LivingLights => lights.OfType<SimEnemy>().Where(light => !light.Dead);

    private void HiemalStorm()
    {
        foreach (var light in LivingLights)
            if (NearestTo(light.Position) is { } target)
                light.CastFromHelper(Actions.HiemalStorm, target.Position, at: new Placement(light.Position, 0f));
    }

    private void StormVisual()
    {
        foreach (var light in LivingLights) light.Cast(ActionId.HiemalStormCast, animationLock: 1.1f);
    }

    private void TetherTheNearest()
    {
        for (var i = 0; i < lights.Length; i++)
        {
            if (lights[i] is not { Dead: false } light || NearestTo(light.Position) is not { } target) continue;
            rayTargets[i] = target;
            world.Tether(light, target, TetherId.HiemalRay);
        }
    }

    private IEnumerable<(SimEnemy Light, SimCharacter Target)> RayPairs()
    {
        for (var i = 0; i < lights.Length; i++)
            if (lights[i] is { Dead: false } light && rayTargets[i] is { } target && target.IsAlive()) yield return (light, target);
    }

    private void SnapshotRayTargets()
    {
        foreach (var (_, target) in RayPairs()) puddles.Snapshot(target);
    }

    private void HiemalRay(int round)
    {
        var hits = RayPairs().ToList();
        if (hits.Count == 0) return;
        foreach (var (light, target) in hits)
        {
            light.CastFromHelper(Actions.HiemalRay, target, at: light.Placement());
            puddles.Drop(round, target, RayAt(round) + RayPuddleShowsAfterRay + RayPuddleArmsAfterShowing);
        }
        world.Events.Add(Judging.None, RayPuddleShowsAfterRay, () => puddles.Show(world, round));
        world.Events.Add(RayPuddleShowsAfterRay + RayPuddleFadesAfterShowing, () => puddles.Fade(round));
        world.Events.Add(Judging.None, RayPuddleShowsAfterRay + RayPuddleLastsAfterShowing, () => puddles.Remove(round));
    }

    private void Shatter(int crystal)
    {
        if (lights[crystal] is { Dead: true }) return;
        damageOwed += world.Damage.Untrack(lights[crystal]);
        lights[crystal]?.Defeat(corpseFadeDelay: 3f);
        if (LivingLights.Any()) return;
        world.Damage.Track(veil, FruDamageChecks.IceVeilHealth, FruDamageChecks.VeilBreaks, damageOwed, lowest: FruDamageChecks.Holds);
        veil?.RemoveStatus(StatusId.Invincibility);
        veil?.AddStatus(StatusId.VeilWeakened);
    }

    private void ReleaseTheUsurper()
    {
        stage.Usurper?.RemoveStatus(StatusId.UsurperFrozen);
        stage.Usurper?.SetModelState(0x1F);
        stage.Usurper?.PlayActionTimeline(TimelineId.UsurperReleased);
    }
}
