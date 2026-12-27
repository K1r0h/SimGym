using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.EnemyActions;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Ai;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.Map;
using AnoMech.Core.SimObjects;
using AnoMech.Scenarios.Fru.P4UsurperAndOracle;
using static AnoMech.Scenarios.Fru.FruConstants;
using static AnoMech.Scenarios.Fru.P4DarklitDragonsong.FruP4DarklitDragonsongState;
using Actions = AnoMech.Scenarios.Fru.FruActions;

namespace AnoMech.Scenarios.Fru.P4DarklitDragonsong;

internal sealed class FruP4DarklitDragonsong(FruP4Stage stage, FruP4DarklitDragonsongState state)
{
    // Where Darklit Dragonsong sits on the clock of a full P4.
    public const float PhaseStart = 17.6f;

    // Curse chains stretched shorter than this snap. UNVERIFIED: retail's limit lies between 9.4 and 9.8.
    private const float CurseMinLength = 9.5f;
    // The Oracle's jumps land this short of their target, and don't move her when it's closer.
    private const float JumpLandingShort = 7.5f;
    // It takes every one of these and breaks on any other hit.
    private static readonly uint[] FragmentSurvives = [ActionId.DarklitDragonsong, ActionId.HallowedWingsLeft, ActionId.HallowedWingsRight, ActionId.EdgeOfOblivion];

    private static readonly Vector3 OracleCenterSpot = new(0, 0, 5);
    private static readonly Vector3 UsurperAkhMornSpot = new(-3.55f, 0, 0);
    private static readonly Vector3 OracleAkhMornSpot = new(3.53f, 0, 0);

    private readonly SimWorld world = stage.World;
    private SimEnemy? usurper => stage.Usurper;
    private SimEnemy? oracle => stage.Oracle;
    private SimEnemy? wyrm => stage.Wyrm;
    private SimEnemy? fragment => stage.Fragment;
    private SimEnemy? gaia => stage.Gaia;
    private SimEnemy? ryne => stage.Ryne;
    private readonly List<Vector3> akhRhaiPuddles = [];
    private readonly List<SimTether> links = [];
    private bool fragmentBroken;
    private readonly List<MapEffectTower> towers = [];

    public void Schedule()
    {
        world.Events.Add(1f, stage.UsurperHold.Face);
        world.Events.Add(1f, () => stage.OracleHold.Target());
        world.Events.Add(Judging.Shown, 1.47f, () => stage.BattleTalk(usurper, 0x5, UsurperBattleTalk));
        world.Events.Add(1.5f, () => usurper?.ActorControl.Transform(UsurperDragonBNpcState));
        world.Events.Add(1.5f, () => usurper?.AddStatus(TransfigurationStatus, statusParam: UsurperDragonTransformation));
        world.Events.Add(Judging.Shown, 1.5f, () => usurper?.SetModelState(4));
        world.Events.Add(1.8f, stage.SpawnGreatWyrm);
        world.Events.Add(2.4f, () => wyrm?.TrackTarget(() => stage.UsurperHold.Second));
        world.Events.Add(6.6f, AkhRhai);
        world.Events.Add(6.6f, DrachenArmor);
        world.Events.Add(6.6f, stage.EdgeOfOblivion);
        for (var hit = 0; hit < 10; hit++)
            world.Events.Add(9.15f + hit * 0.59f, RepeatAkhRhai);
        world.Events.Add(Judging.Shown, 12.6f, () => oracle?.PlayActionTimeline(TimelineId.OracleShow));
        world.Events.Add(Judging.Shown, 12.6f, () => oracle?.SetTargetable(true));
        world.Events.Add(Judging.Shown, 14.8f, () => usurper?.Cast(ActionId.Unnamed, animationLock: 1.1f));
        world.Events.Add(14.8f, () => oracle?.Face(OracleCenterSpot));
        world.Events.Add(Judging.Shown, 14.8f, () => oracle?.Cast(ActionId.OracleReposition, animationLock: 1.1f));
        world.Events.Add(15.4f, () => oracle?.SetPosition(OracleCenterSpot));
        world.Events.Add(16f, () => oracle?.SetRotation(0f));
        world.Events.Add(Judging.Shown, 16f, () => stage.BattleTalk(usurper, 0x6, UsurperBattleTalk));
        world.Events.Add(Judging.Shown, 16f, () => MarkWaters(LockonId.Stack));
        // The wings go by her heading: from here on she faces north.
        world.Events.Add(Judging.None, 16f, () =>
        {
            stage.UsurperHold.StopFacing();
            usurper?.TurnTo(MathF.PI);
        });
        world.Events.Add(Judging.Shown, 16.1f, () => usurper?.Cast(Actions.DarklitDragonsong));
        world.Events.Add(Judging.Shown, 16.1f, () => oracle?.Cast(ActionId.DarklitDragonsongOracle, animationLock: 3.1f));
        world.Events.Add(Judging.Shown, 18f, () => gaia?.PlayActionTimeline(TimelineId.GaiaDarklit));
        world.Events.Add(Judging.Shown, 18f, () => ryne?.PlayActionTimeline(TimelineId.RyneDarklit));
        world.Events.Add(Judging.Shown, 19.2f, () => gaia?.SetModelState(0x1F));
        world.Events.Add(Judging.Shown, 19.2f, () => ryne?.SetModelState(0x05));
        world.Events.Add(21.1f, () => Waters().ForEach(m => m.AddStatus(StatusId.DarkWaterWaiting, DarkWaterAt - 21.1f)));
        world.Events.Add(21.1f, () => Waters().ForEach(m => m.AddStatus(StatusId.DarkWaterMarkerDelay, 35.1f - 21.1f)));
        world.Events.Add(ChainsAt, () => world.Party.ActiveMembers().ToList().ForEach(m => m.AddStatus(StatusId.Lightsteeped, 12f, statusParam: 3)));
        world.Events.Add(ChainsAt, () => Chain(StatusId.RefulgentChain, TetherId.ChainsOfEverlastingLight, CursesAt - ChainsAt));
        world.Events.Add(24.1f, ShowTowers);
        world.Events.Add(Judging.Shown, 24.1f, () => stage.BattleTalk(gaia, 0x7, BNpcNameId.Gaia));
        world.Events.Add(Judging.Shown, 24.2f, () => usurper?.Cast(ActionId.PathOfLightCast, animationLock: 2.1f));
        world.Events.Add(CursesAt, () => Chain(StatusId.RefulgentFate, TetherId.CurseOfEverlastingLight, CursesEndAt - CursesAt)
            .ForEach(curse => curse.BreaksWhen(t => t.StretchLt(CurseMinLength))));
        world.Events.Add(Judging.Shown, 29.1f, () => stage.BattleTalk(ryne, 0x8, BNpcNameId.Ryne));
        world.Events.Add(TowersAt, BrightHunger);
        world.Events.Add(Judging.Shown, 32.2f, () => oracle?.Cast(ActionId.SpiritTakerCast, animationLock: 0.2f));
        world.Events.Add(33.05f, PathOfLight);
        world.Events.Add(Judging.Shown, 35f, () => stage.BattleTalk(gaia, 0x9, BNpcNameId.Gaia));
        world.Events.Add(Judging.Shown, 35.1f, () => MarkWaters(LockonId.WaterCountdown));
        world.Events.Add(35.3f, HallowedWings);
        world.Events.Add(35.6f, SpiritTaker);
        world.Events.Add(Judging.Shown, 38.4f, () => oracle?.Cast(ActionId.SomberDanceCast, animationLock: 0.2f));
        world.Events.Add(DarkWaterAt, DarkWater);
        world.Events.Add(43.8f, () => SomberDance(Actions.SomberDanceFar, farthest: true));
        world.Events.Add(45.4f, stage.EdgeOfOblivion);
        world.Events.Add(47f, () => SomberDance(Actions.SomberDanceNear, farthest: false));
        world.Events.Add(51.55f, () => usurper?.Face(UsurperAkhMornSpot));
        world.Events.Add(51.55f, () => oracle?.Face(OracleAkhMornSpot));
        world.Events.Add(Judging.Shown, 51.55f, () => usurper?.Cast(ActionId.Unnamed, animationLock: 1.1f));
        world.Events.Add(Judging.Shown, 51.55f, () => oracle?.Cast(ActionId.OracleReposition, animationLock: 1.1f));
        world.Events.Add(52.2f, () => usurper?.SetPosition(UsurperAkhMornSpot));
        world.Events.Add(52.2f, () => oracle?.SetPosition(OracleAkhMornSpot));
        world.Events.Add(52.4f, () => wyrm?.SetPosition(new Placement(UsurperAkhMornSpot, -0.6f)));
        world.Events.Add(52.65f, () => oracle?.SetRotation(MathF.PI / 4));
        world.Events.Add(52.8f, () => usurper?.SetRotation(-MathF.PI / 4));
        world.Events.Add(Judging.Shown, 52.8f, () => stage.BattleTalk(usurper, 0x35, BNpcNameId.UsurperAndOracle));
        world.Events.Add(Judging.Shown, 52.9f, () => usurper?.Cast(ActionId.AkhMornUsurper, animationLock: 4.1f));
        world.Events.Add(Judging.Shown, 52.9f, () => usurper?.VoiceLine(VoiceLineId.AkhMorn));
        world.Events.Add(Judging.Shown, 52.9f, () => oracle?.Cast(ActionId.AkhMornOracle, animationLock: 4.1f));
        for (var hit = 0; hit < 4; hit++)
            world.Events.Add(57.75f + 1.05f * hit, AkhMorn);
    }

    private void DrachenArmor() => usurper?.CastFromHelper(ActionId.DrachenArmor, animationLock: 2.1f);

    private void BreakFragmentOnAvoidableHit(ActionResolved resolved)
    {
        if (fragmentBroken || fragment is null || !resolved.NpcHits.Contains(fragment) || FragmentSurvives.Contains(resolved.Action.ActionId)) return;
        fragmentBroken = true;
        world.Fail($"{Natives.Data.ActionName(resolved.Action.ActionId)} hit the Fragment of Fate");
    }

    private List<SimCharacter> Waters()
        => state.Waters.Select(world.Party.Get).OfType<SimCharacter>().Where(m => m.IsAlive()).ToList();

    private void MarkWaters(uint lockonId) => Waters().ForEach(m => m.AttachLockonVfx(lockonId));

    private void AkhRhai()
    {
        foreach (var member in world.Party.ActiveMembers().ToList())
        {
            var position = member.Position;
            akhRhaiPuddles.Add(position);
            usurper?.CastFromHelper(ActionId.AkhRhaiCast, position, at: new Placement(position, 0f), animationLock: 3.1f);
        }
    }

    private void RepeatAkhRhai()
    {
        foreach (var position in akhRhaiPuddles)
            usurper?.CastFromHelper(Actions.AkhRhai, position, at: new Placement(position, 0f));
    }

    private List<SimTether> Chain(ushort statusId, ushort tetherId, float duration)
    {
        var chain = new List<SimTether>();
        for (var i = 0; i < 4; i++)
        {
            var (from, to) = state.ChainLink(i);
            world.Party.Get(from)?.AddStatus(statusId, duration);
            chain.Add(world.Tether(world.Party.Get(from), world.Party.Get(to), tetherId, duration));
        }
        links.AddRange(chain);
        return chain;
    }

    private void BreakChainsOnSnappedLink(TetherEnded ended)
    {
        if (ended.Reason != TetherEndReason.Expired && links.Contains(ended.Tether)) BreakChains();
    }

    // Clearing every link and debuff first keeps Refulgent Fate's own deaths from breaking them again.
    private void BreakChains()
    {
        foreach (var link in links) link.Despawn();
        links.Clear();
        foreach (var member in world.Party.AllMembers())
        {
            member.RemoveStatus(StatusId.RefulgentChain);
            member.RemoveStatus(StatusId.RefulgentFate);
        }
        usurper?.CastFromHelper(Actions.RefulgentFate);
    }

    private static Vector3 Tower(int index) => new(0, 0, index == 0 ? -8f : 8f);

    private void ShowTowers()
    {
        for (var i = 0; i < 2; i++)
        {
            var slot = (byte)(MapEffect.DarklitFirstTower + i);
            world.Map.AddEffect(MapEffect.TowerShow, slot);
            world.Map.AddEffect(MapEffect.TowerBase, (byte)(MapEffect.DarklitFirstTowerBase + i));
            towers.Add(new MapEffectTower(world.Map, slot, Tower(i), TowerRadius, MapEffect.TowerOccupied[..2], MapEffect.DarklitTowerEmpty));
        }
    }

    private void HideTowers()
    {
        for (var i = 0; i < towers.Count; i++) world.Map.AddEffect(MapEffect.TowerHide, (byte)(MapEffect.DarklitFirstTower + i));
        towers.Clear();
    }

    // The bosses fall in the middle of it.
    public void CallOff()
    {
        links.Clear();
        HideTowers();
    }

    private void BrightHunger()
    {
        HideTowers();
        for (var i = 0; i < 2; i++)
        {
            usurper?.CastFromHelper(Actions.BrightHungerDarklit, Tower(i), at: new Placement(Tower(i), 0f));
        }
    }

    // Path of Light's four cones go to whoever stands nearest the center.
    private void PathOfLight()
    {
        foreach (var bait in world.Party.ActiveMembers().OrderBy(m => m.Position.LengthSquared()).Take(4).ToList())
            usurper?.CastFromHelper(Actions.PathOfLight, at: new Placement(Vector3.Zero, 0f).Face(bait.Position));
    }

    // Aimed at a point behind the north-facing Usurper on the wing's side: the sheet's 80y rect runs
    // north from there over that half of the arena.
    private void HallowedWings()
    {
        if (state.EastWing) usurper?.Cast(Actions.HallowedWingsRight, new Vector3(20, 0, 40));
        else usurper?.Cast(Actions.HallowedWingsLeft, new Vector3(-20, 0, 40));
    }

    private void SpiritTaker()
    {
        if (oracle is not { } boss || world.Party.Get(state.SpiritTakerTarget) is not { } target || !target.IsAlive()) return;
        boss.Cast(Actions.SpiritTaker, target);
        JumpTowards(target.Position, 0.67f);
    }

    private void JumpTowards(Vector3 position, float delay)
    {
        if (oracle is not { } boss) return;
        var offset = position - boss.Position;
        var landing = offset.Length() <= JumpLandingShort ? boss.Position : position - Vector3.Normalize(offset) * JumpLandingShort;
        world.Events.Add(delay, () => boss.SetPosition(landing));
    }

    private void DarkWater()
    {
        foreach (var holder in Waters())
            oracle?.CastFromHelper(Actions.DarkWater, holder, at: new Placement(holder.Position, 0f));
    }

    private void SomberDance(EnemyAction action, bool farthest)
    {
        if (oracle is not { } boss) return;
        var byDistance = world.Party.ActiveMembers().OrderBy(m => Vector3.DistanceSquared(m.Position, boss.Position)).ToList();
        if (byDistance.Count == 0) return;
        var target = farthest ? byDistance[^1] : byDistance[0];
        boss.Cast(action, target);
        JumpTowards(target.Position, 1.1f);
    }

    private void AkhMorn()
    {
        CastAkhMorn(usurper, Actions.AkhMornUsurperHit, stage.UsurperHold.Tank);
        CastAkhMorn(oracle, Actions.AkhMornOracleHit, FruP4AkhMorn.OracleTarget(stage, state.SixTwoAkhMorn, state.OracleAkhMornTarget));
    }

    private void CastAkhMorn(SimEnemy? caster, EnemyAction action, SimCharacter? target)
    {
        if (target is null || !target.IsAlive()) return;
        caster?.CastFromHelper(action, target, at: new Placement(target.Position, 0f));
    }

    public void OnActionResolved(ActionResolved resolved)
    {
        BreakFragmentOnAvoidableHit(resolved);
        // UNVERIFIED: no pull leaves a Darklit tower unsoaked; Light Rampant's punishment.
        Towers.ResolveTower(world, resolved, ActionId.BrightHunger, Actions.InescapableIllumination, minSoakers: 2);
    }
    public void OnTetherEnded(TetherEnded ended) => BreakChainsOnSnappedLink(ended);
    public void OnStatusAdded(StatusAdded added) => Lightsteeped.ExplodeFifthStack(world, added);

    public void Tick()
    {
        foreach (var tower in towers) tower.Tick(world.Party);
    }
}
