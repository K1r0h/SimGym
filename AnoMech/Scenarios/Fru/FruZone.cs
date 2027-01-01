using AnoMech.Core.EnemyActions;
using System.Collections.Generic;
using System.Numerics;
using AnoMech.Core.Game;
using AnoMech.Core.Map;
using AnoMech.Core.SimObjects;
using static AnoMech.Scenarios.Fru.FruConstants;

namespace AnoMech.Scenarios.Fru;

public sealed class FruZone : IZone
{
    public static readonly FruZone Instance = new();
    public static readonly Phase FullPull = new(Instance, "", WeatherId.Fatebreaker, BgmId.Fatebreaker);
    public static readonly Phase P1 = new(Instance, "P1", WeatherId.Fatebreaker, BgmId.Fatebreaker);
    public static readonly Phase P2 = new(Instance, "P2", WeatherId.Usurper, BgmId.Usurper,
        arenaMapEffectOverrides: new Dictionary<byte, ushort> { [MapEffect.P2Platform] = 0x1 },
        arrive: world => world.Map.AddEffect(MapEffect.ShowPlatform, MapEffect.P2Platform));
    public static readonly Phase P3 = new(Instance, "P3", WeatherId.Oracle, BgmId.Oracle,
        arenaMapEffectOverrides: new Dictionary<byte, ushort>
        {
            [MapEffect.OracleStage] = 0x1,
            [MapEffect.OracleFloor] = 0x1,
        },
        arrive: world =>
        {
            world.Map.AddEffect(MapEffect.HidePlatform, MapEffect.P2Platform);
            world.Map.AddEffect(MapEffect.ShowPlatform, MapEffect.OracleStage);
            world.Map.AddEffect(MapEffect.ShowPlatform, MapEffect.OracleFloor);
        });
    public static readonly Phase P4 = new(Instance, "P4", WeatherId.Oracle, BgmId.OracleAndUsurper,
        arenaMapEffectOverrides: new Dictionary<byte, ushort>
        {
            [MapEffect.OracleStage] = 0x1,
            [MapEffect.OracleFloor] = 0x1,
            [MapEffect.FragmentOfFate] = 0x1,
        });
    public static readonly Phase P5 = new(Instance, "P5", WeatherId.Pandora, BgmId.Pandora,
        arenaMapEffectOverrides: new Dictionary<byte, ushort> { [MapEffect.PandoraArena] = 0x1 },
        arrive: world =>
        {
            world.Map.AddEffect(MapEffect.HidePlatform, MapEffect.OracleStage);
            world.Map.AddEffect(MapEffect.OracleFloorHide, MapEffect.OracleFloor);
            world.Map.AddEffect(MapEffect.ShowPlatform, MapEffect.PandoraArena);
            // Phase 4 ends with everyone knocked down for the whole of the cutscene the sim leaves out.
            foreach (var role in PerRole.All) world.Party.Get(role)?.RemoveStatus(StatusId.DownForTheCount);
        });

    public string Name => "Futures Rewritten";
    public Expansion Expansion => Expansion.Dawntrail;
    public uint TerritoryId => 1238;
    public Vector3 Origin => new(100f, 0f, 100f);

    public IReadOnlyList<WaymarkLayout> WaymarkPresets { get; } =
        [new WaymarkLayout("Inner Circle", InnerCircleWaymarks), FruJpWaymarks.Layout];

    public DutyInitData DutyInitData => FruReplayData.DutyInitData;

    public void Run(SimWorld world)
    {
        world.EnforceArenaBoundary(new CircleArena(Geometry.ArenaRadius));
        world.BotHabits.FaceBoss = true;
        world.BotAttacks.Enabled = true;
        world.Health.Profile = DamageProfile.Join(FruP1Damage.Profile, FruP2Damage.Profile, FruP3Damage.Profile, FruP4Damage.Profile, FruP5Damage.Profile);
        world.HealerBot.Enabled = world.Health.Enabled;
    }
}
