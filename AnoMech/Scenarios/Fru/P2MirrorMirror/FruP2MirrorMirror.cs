using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Party;
using AnoMech.Core.SimObjects;
using AnoMech.Scenarios.Fru.P2Usurper;
using static AnoMech.Scenarios.Fru.FruConstants;
using static AnoMech.Scenarios.Fru.P2MirrorMirror.FruP2MirrorMirrorState;
using Actions = AnoMech.Scenarios.Fru.FruActions;

namespace AnoMech.Scenarios.Fru.P2MirrorMirror;

internal sealed class FruP2MirrorMirror(FruP2Stage stage, FruP2MirrorMirrorState state)
{
    // Where Mirror, Mirror sits on the clock of a full P2.
    public const float PhaseStart = 79.74f;

    // The tank walks her out to the far side for the first kick.
    public const float UsurperFollowsAt = 14.1f;
    public const float FirstBaitsAt = 22.89f;
    public const float SecondBaitsAt = 32.81f;
    public const float BanishAt = 38.4f;

    private readonly SimWorld world = stage.World;
    private SimEnemy? usurper => stage.Usurper;
    private SimEnemy? blue;
    private readonly List<SimEnemy?> reds = [];

    public void Schedule()
    {
        world.Events.Add(Judging.None, 0f, stage.Hold.Face);
        world.Events.Add(Judging.Shown, 5f, () => usurper?.Cast(Actions.MirrorMirror));
        world.Events.Add(10.04f, ShowMirrors);
        world.Events.Add(UsurperFollowsAt, () => stage.Hold.Target(follow: true));
        world.Events.Add(Judging.Shown, 16.15f, () => usurper?.VoiceLine(VoiceLineId.ScytheKick));
        world.Events.Add(Judging.Shown, 16.15f, () => usurper?.Cast(Actions.ScytheKick));
        world.Events.Add(22.11f, LightUpTheRedMirrors);
        world.Events.Add(22.23f, () => blue?.Cast(Actions.ReflectedScytheKickBlue));
        world.Events.Add(22.23f, () => reds.ForEach(red => red?.Cast(Actions.ReflectedScytheKickRed)));
        world.Events.Add(Judging.Hit, FirstBaitsAt, () => stage.BaitHouseOfLight(usurper));
        world.Events.Add(Judging.Hit, FirstBaitsAt, () => stage.BaitHouseOfLight(blue));
        world.Events.Add(Judging.Shown, 24.13f, () => HideMirror(state.BlueOctant));
        world.Events.Add(Judging.Hit, SecondBaitsAt, () => reds.ForEach(stage.BaitHouseOfLight));
        world.Events.Add(Judging.Shown, 33.32f, () => usurper?.Cast(state.Pairs ? ActionId.BanishPairsCast : ActionId.BanishSpreadCast, animationLock: 3.1f));
        world.Events.Add(Judging.Shown, 33.32f, () => usurper?.VoiceLine(VoiceLineId.Banish));
        world.Events.Add(Judging.Shown, 34.19f, () => state.RedOctants.ToList().ForEach(HideMirror));
        world.Events.Add(Judging.Hit, BanishAt, Banish);
    }

    private static byte MirrorSlot(int octant) => (byte)(MapEffect.NorthMirror + octant);

    private void ShowMirrors()
    {
        world.Map.AddEffect(MapEffect.BlueMirrorShow, MirrorSlot(state.BlueOctant));
        blue = SpawnMirror(state.BlueOctant);
        foreach (var octant in state.RedOctants)
        {
            world.Map.AddEffect(MapEffect.RedMirrorShow, MirrorSlot(octant));
            reds.Add(SpawnMirror(octant));
        }
    }

    // Only casts: the map effect draws the mirror.
    private SimEnemy? SpawnMirror(int octant)
        => world.SpawnEnemy(new EnemySpawnConfig(
            BNpcBaseId: BNpcBaseId.Mirror,
            NameId: BNpcNameId.Mirror,
            Level: Level,
            EnemyList: EnemyListMode.Never,
            Visibility: SpawnVisibility.InvisibleHelper,
            Placement: new Placement(Mirror(octant), 0f).Face(Vector3.Zero),
            LayoutId: LayoutId.Mirror));

    private void LightUpTheRedMirrors()
    {
        foreach (var octant in state.RedOctants) world.Map.AddEffect(MapEffect.RedMirrorLightUp, MirrorSlot(octant));
    }

    private void HideMirror(int octant) => world.Map.AddEffect(MapEffect.MirrorHide, MirrorSlot(octant));

    // The pairs go on the four DPS every time.
    private void Banish()
    {
        foreach (var target in world.Party.ActiveMembers().Where(m => !state.Pairs || m is ISimPartyMember p && p.Role.IsDps()).ToList())
            usurper?.CastFromHelper(state.Pairs ? Actions.BanishPairs : Actions.BanishSpread, target, at: new Placement(Vector3.Zero, 0f));
    }
}
