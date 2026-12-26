using System.Numerics;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Party;
using AnoMech.Core.SimObjects;
using static AnoMech.Scenarios.Fru.FruConstants;
using Actions = AnoMech.Scenarios.Fru.FruActions;

namespace AnoMech.Scenarios.Fru.P4UsurperAndOracle;

// What the pieces of P4 share: the two bosses, the wyrm, the Fragment of Fate and the Visions beside
// it. A piece's clock starts when it is scheduled, so a full phase plays the same code as the piece's
// own entry.
internal sealed class FruP4Stage(SimWorld world)
{
    // What the Visions do as they come in: before Darklit Dragonsong's pose or in it.
    public enum VisionsPose { Waiting, AfterDarklit }

    public static readonly Vector3 FragmentPosition = new(0, 0, -16);

    public SimWorld World => world;
    public SimEnemy? Usurper { get; private set; }
    public SimEnemy? Oracle { get; private set; }
    public SimEnemy? Wyrm { get; private set; }
    public SimEnemy? Fragment { get; private set; }
    public SimEnemy? Gaia { get; private set; }
    public SimEnemy? Ryne { get; private set; }

    public SimCharacter? Living(PartyRole role) => world.Party.Get(role) is { } member && member.IsAlive() ? member : null;

    // Real parties keep one boss per tank for the whole phase.
    public FruTankHold UsurperHold { get; } = new(world, PartyRole.MainTank);
    public FruTankHold OracleHold { get; } = new(world, PartyRole.OffTank);

    public void SpawnUsurper(Placement placement, SpawnVisibility visibility = SpawnVisibility.Visible)
        => Usurper = UsurperHold.Attach(world.SpawnEnemy(new EnemySpawnConfig(
            BNpcBaseId: BNpcBaseId.UsurperP4,
            NameId: BNpcNameId.Usurper,
            Level: Level,
            Targetable: visibility == SpawnVisibility.Visible,
            EnemyList: EnemyListMode.Always,
            Visibility: visibility,
            Placement: placement,
            InitialModeAttributeFlags: 0xFC,
            LayoutId: LayoutId.UsurperP4)));

    public void SpawnUsurperAsDragon(Placement placement)
        => Usurper = UsurperHold.Attach(world.SpawnEnemy(new EnemySpawnConfig(
            BNpcBaseId: BNpcBaseId.UsurperP4,
            NameId: BNpcNameId.Usurper,
            Level: Level,
            Targetable: true,
            EnemyList: EnemyListMode.Always,
            Placement: placement,
            InitialModeAttributeFlags: 0xFC,
            LayoutId: LayoutId.UsurperP4,
            Statuses: [new(TransfigurationStatus, UsurperDragonTransformation)],
            ModelState: 0x4)));

    public void SpawnOracle(Placement placement, SpawnVisibility visibility = SpawnVisibility.Visible)
        => Oracle = OracleHold.Attach(world.SpawnEnemy(new EnemySpawnConfig(
            BNpcBaseId: BNpcBaseId.OracleP4,
            NameId: BNpcNameId.Oracle,
            Level: Level,
            Targetable: visibility == SpawnVisibility.Visible,
            EnemyList: EnemyListMode.OnlyWhenVisible,
            Visibility: visibility,
            Placement: placement,
            LayoutId: LayoutId.OracleP4,
            Appearance: Appearance.Oracle)));

    // TODO: the Fragment's HP bar empties when it's hit; a spawned enemy's HP can't be set.
    public void SpawnFragment()
        => Fragment = world.SpawnEnemy(new EnemySpawnConfig(
            BNpcBaseId: BNpcBaseId.FragmentOfFate,
            NameId: BNpcNameId.FragmentOfFate,
            Level: Level,
            Targetable: true,
            EnemyList: EnemyListMode.Never,
            Placement: new Placement(FragmentPosition, 0f),
            DisplayFlags: 0x40003,
            LayoutId: LayoutId.FragmentOfFate,
            IsHostile: false,
            Statuses: [new(StatusId.Incurable)]));

    public void SpawnVisions(VisionsPose pose, bool hidden = false)
    {
        var after = pose == VisionsPose.AfterDarklit;
        Gaia = SpawnVision(BNpcBaseId.VisionOfGaia, BNpcNameId.Gaia, Appearance.VisionOfGaia, new Placement(new Vector3(-0.71f, 0, -16), 1.22f),
            0x4020B, LayoutId.VisionOfGaia, after ? (byte)0x1F : (byte)0x79, hidden);
        Ryne = SpawnVision(BNpcBaseId.VisionOfRyne, BNpcNameId.Ryne, Appearance.VisionOfRyne, new Placement(new Vector3(0.71f, 0, -16), -0.84f),
            0x4020A, LayoutId.VisionOfRyne, after ? (byte)0x05 : (byte)0x07, hidden);
    }

    // The mechanics' own entries spawn them as they stand once shown: retail's DisplayFlags less the
    // hidden-until-shown bit, and the ModelState their show timeline leaves them in.
    private SimEnemy? SpawnVision(uint bnpcBaseId, uint nameId, NpcAppearance appearance, Placement placement, uint displayFlags, uint layoutId,
        byte modelState, bool hidden) => world.SpawnEnemy(new EnemySpawnConfig(
        BNpcBaseId: bnpcBaseId,
        NameId: nameId,
        Level: Level,
        EnemyList: EnemyListMode.Never,
        Placement: placement,
        DisplayFlags: hidden ? displayFlags | HiddenUntilShownFlag : displayFlags,
        LayoutId: layoutId,
        IsHostile: false,
        Appearance: appearance,
        Statuses: [new(StatusId.Levitation, 200)],
        ModelState: modelState));

    private const uint HiddenUntilShownFlag = 0x20000;

    public void SpawnGreatWyrm() => Wyrm = world.SpawnEnemy(new EnemySpawnConfig(
        BNpcBaseId: BNpcBaseId.GreatWyrm,
        NameId: BNpcNameId.GreatWyrm,
        Level: Level,
        EnemyList: EnemyListMode.Never,
        Placement: new Placement(Vector3.Zero, System.MathF.PI)));

    public void BattleTalk(SimEnemy? speaker, uint line, uint nameId)
    {
        if (speaker is not null) world.Map.DirectorUpdate(0x80000027U, line, 0x2U, nameId, speaker.EntityId);
    }

    public void EdgeOfOblivion()
    {
        Fragment?.Cast(Actions.EdgeOfOblivion);
        Fragment?.CastFromHelper(Actions.EdgeOfOblivionAnimation);
    }
}
