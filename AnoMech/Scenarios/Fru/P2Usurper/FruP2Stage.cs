using System.Linq;
using System.Numerics;
using AnoMech.Core.EnemyActions;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Party;
using AnoMech.Core.SimObjects;
using static AnoMech.Scenarios.Fru.FruConstants;
using Actions = AnoMech.Scenarios.Fru.FruActions;

namespace AnoMech.Scenarios.Fru.P2Usurper;

// What the pieces of P2 share: the Usurper of Frost and the moves she repeats. A piece's clock
// starts when it is built, so a full phase plays the same code as the piece's own entry.
internal sealed class FruP2Stage(SimWorld world, PartyRole puller = PartyRole.MainTank)
{
    public SimWorld World => world;
    public SimEnemy? Usurper { get; private set; }
    public FruTankHold Hold { get; } = new(world, puller);

    public SimCharacter? Living(PartyRole role) => world.Party.Get(role) is { } member && member.IsAlive() ? member : null;

    public void SpawnUsurper(Placement placement, SpawnVisibility visibility = SpawnVisibility.Visible)
        => Usurper = Hold.Attach(world.SpawnEnemy(new EnemySpawnConfig(
            BNpcBaseId: BNpcBaseId.UsurperP2,
            NameId: BNpcNameId.Usurper,
            Level: Level,
            Targetable: visibility == SpawnVisibility.Visible,
            Visibility: visibility,
            Placement: placement,
            InitialModeAttributeFlags: 0xF0,
            LayoutId: LayoutId.UsurperP2)));

    // As Diamond Dust leaves her.
    public void SpawnLightUsurper(Placement placement)
        => Usurper = Hold.Attach(world.SpawnEnemy(new EnemySpawnConfig(
            BNpcBaseId: BNpcBaseId.UsurperP2,
            NameId: BNpcNameId.Usurper,
            Level: Level,
            Targetable: true,
            Placement: placement,
            ModelCharaId: ModelCharaId.UsurperLight,
            InitialModeAttributeFlags: 0xFC,
            LayoutId: LayoutId.UsurperP2)));

    public void TakeUpTheBattlePose()
    {
        Usurper?.SetModelState(4);
        Usurper?.AddStatus(TransfigurationStatus, statusParam: UsurperLightTransformation);
    }

    // Retail's move to a spot: the actor turns to it and plays the unnamed action aimed there, the
    // server puts it on the spot ~0.67s later still facing the way it went, and it turns after.
    public static void DashStart(SimEnemy? who, Vector3 destination)
    {
        if (who is null) return;
        who.TurnTo(who.Placement().Face(destination).Rotation);
        who.Cast(ActionId.Unnamed, destination, animationLock: 1.1f);
    }

    public static void DashArrive(SimEnemy? who, Vector3 destination)
        => who?.SetPosition(new Placement(destination, who.Rotation));

    // On the four nearest whoever casts it.
    public void BaitHouseOfLight(SimEnemy? caster)
    {
        if (caster is null) return;
        var from = caster.Position;
        foreach (var bait in world.Party.ActiveMembers().OrderBy(m => Vector3.Distance(m.Position, from)).Take(4).ToList())
            caster.CastFromHelper(Actions.HouseOfLightDiamondDust, at: new Placement(from, 0f).Face(bait.Position));
    }
}
