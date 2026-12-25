using System;
using System.Numerics;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Party;
using AnoMech.Core.SimObjects;
using static AnoMech.Scenarios.Fru.FruConstants;
using Actions = AnoMech.Scenarios.Fru.FruActions;

namespace AnoMech.Scenarios.Fru.P5Pandora;

// What the pieces of P5 share: Pandora, her auto-attacks and what is said. A piece's clock starts when
// it is scheduled, so a full phase plays the same code as the piece's own entry.
internal sealed class FruP5Stage(SimWorld world)
{
    private const uint NoActor = 0xE0000000;

    public SimWorld World => world;
    public SimEnemy? Pandora { get; private set; }

    public SimCharacter? Living(PartyRole role) => world.Party.Get(role) is { } member && member.IsAlive() ? member : null;

    public SimCharacter? HerTank => Living(PartyRole.MainTank) ?? Living(PartyRole.OffTank);

    public void SpawnPandora()
        => Pandora = world.SpawnEnemy(new EnemySpawnConfig(
            BNpcBaseId: BNpcBaseId.Pandora,
            NameId: BNpcNameId.Pandora,
            Level: Level,
            Targetable: true,
            EnemyList: EnemyListMode.Always,
            Placement: new Placement(Vector3.Zero, MathF.PI),
            LayoutId: LayoutId.PandoraP5));

    public void SwingAtTanks() => Pandora?.Cast(ActionId.PandoraAttack, animationLock: 0.2f);

    // Retail hits the two players highest in enmity, whoever they are: the tanks. The hitting helpers
    // stand on Pandora, facing her way.
    public void AutoAttackTanks()
    {
        if (world.Party.Get(PartyRole.MainTank) is { } mainTank) Pandora?.CastFromHelper(Actions.PandoraAutoAttack, mainTank);
        if (world.Party.Get(PartyRole.OffTank) is { } offTank) Pandora?.CastFromHelper(Actions.PandoraAutoAttack, offTank);
    }

    public void BattleTalk(uint line, uint speaker) => world.Map.DirectorUpdate(0x80000027U, line, 0x2U, speaker, NoActor);

    public void PandoraSays(uint line)
    {
        if (Pandora is { } boss) world.Map.DirectorUpdate(0x80000027U, line, 0x2U, BNpcNameId.Pandora, boss.EntityId);
    }
}
