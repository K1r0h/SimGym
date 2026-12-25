using AnoMech.Core.Game;
using AnoMech.Core.Game.Party;
using AnoMech.Core.SimObjects;
using static AnoMech.Scenarios.Fru.FruConstants;

namespace AnoMech.Scenarios.Fru.P3Oracle;

// What the pieces of P3 share: the Oracle of Darkness and what she says. A piece's clock starts when
// it is scheduled, so a full phase plays the same code as the piece's own entry.
internal sealed class FruP3Stage(SimWorld world)
{
    public SimWorld World => world;
    public SimEnemy? Oracle { get; private set; }

    public SimCharacter? Living(PartyRole role) => world.Party.Get(role) is { } member && member.IsAlive() ? member : null;

    // Real parties don't swap in P3: the main tank has her from her first swing to her last.
    public SimCharacter? HerTank => Living(PartyRole.MainTank) ?? Living(PartyRole.OffTank);

    public void SpawnOracle(Placement placement, SpawnVisibility visibility = SpawnVisibility.Visible)
        => Oracle = world.SpawnEnemy(new EnemySpawnConfig(
            BNpcBaseId: BNpcBaseId.OracleP3,
            NameId: BNpcNameId.Oracle,
            Level: Level,
            Targetable: visibility == SpawnVisibility.Visible,
            EnemyList: visibility == SpawnVisibility.Visible ? EnemyListMode.Always : EnemyListMode.OnlyWhenVisible,
            Visibility: visibility,
            Placement: placement,
            LayoutId: LayoutId.OracleP3,
            Appearance: Appearance.Oracle));

    public void OracleBattleTalk(uint line)
    {
        if (Oracle is { } boss) world.Map.DirectorUpdate(0x80000027U, line, 0x2U, BNpcNameId.Oracle, boss.EntityId);
    }
}
