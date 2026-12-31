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
    public FruTankHold Hold { get; } = new(world, PartyRole.MainTank);

    public SimCharacter? Living(PartyRole role) => world.Party.Get(role) is { } member && member.IsAlive() ? member : null;

    public void SpawnPandora()
        => Pandora = Hold.Attach(world.SpawnEnemy(new EnemySpawnConfig(
            BNpcBaseId: BNpcBaseId.Pandora,
            NameId: BNpcNameId.Pandora,
            Level: Level,
            Targetable: true,
            EnemyList: EnemyListMode.Always,
            Placement: new Placement(Vector3.Zero, MathF.PI),
            LayoutId: LayoutId.PandoraP5)));

    public void SwingAtTanks() => Pandora?.Cast(ActionId.PandoraAttack, animationLock: 0.2f);

    // Retail hits the two players highest in enmity, whoever they are: the tanks, if they see to it. The hitting helpers
    // stand on Pandora, facing her way.
    public void AutoAttackTanks()
    {
        var (first, second) = (Hold.Tank, Hold.Second);
        if (first is not null) Pandora?.CastFromHelper(Actions.PandoraAutoAttack, first);
        if (second is not null && second != first) Pandora?.CastFromHelper(Actions.PandoraAutoAttack, second);
    }

    public void BattleTalk(uint line, uint speaker) => world.Map.DirectorUpdate(0x80000027U, line, 0x2U, speaker, NoActor);

    public void PandoraSays(uint line)
    {
        if (Pandora is { } boss) world.Map.DirectorUpdate(0x80000027U, line, 0x2U, BNpcNameId.Pandora, boss.EntityId);
    }
}
