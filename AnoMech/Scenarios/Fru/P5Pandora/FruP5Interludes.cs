using System.Linq;
using AnoMech.Core.Game;
using AnoMech.Core.SimObjects;
using AnoMech.Scenarios.Fru.P5FulgentBlade;
using AnoMech.Scenarios.Fru.P5ParadiseRegained;
using static AnoMech.Scenarios.Fru.FruConstants;
using Actions = AnoMech.Scenarios.Fru.FruActions;

namespace AnoMech.Scenarios.Fru.P5Pandora;

// What P5 does outside its mechanics: Pandora's arrival, Pandora's Box, the enrage, and the
// auto-attacks in between.
internal sealed class FruP5Interludes(FruP5Stage stage)
{
    // When her music starts, on this clock: a chain changes the arena then.
    public const float MusicAt = -7f;
    public const float PandoraAppearsAt = 4.51f;
    public static readonly float[] FulgentBladeAt = [10f, 122.88f, 213.42f];
    public static readonly float[] ParadiseRegainedAt = [47.13f, 164.07f];
    // She skips the two auto-attacks before the second one.
    public static readonly float[] PolarizingStrikesAt = [75.98f, 187.79f];
    public const float PandorasBoxAt = 104.69f;
    public const float ParadiseLostAt = 254.81f;

    // Her swing, which the hits on both tanks follow.
    private static readonly float[] AutoAttacksAt = [7.86f, 45.95f, 70.69f, 73.82f, 98.42f, 101.56f, 158.85f, 161.92f, 210.27f, 249.46f, 252.62f];
    private const float AutoAttackLandsAfter = 0.72f;

    private readonly SimWorld world = stage.World;
    private SimEnemy? pandora => stage.Pandora;

    public void Schedule()
    {
        // Retail's cutscene leaves her standing there.
        world.Events.Add(Judging.Shown, PandoraAppearsAt, () =>
        {
            stage.SpawnPandora();
            world.Damage.Begin(FruDamageChecks.P5);
            world.Damage.Track(pandora, FruDamageChecks.PandoraHealth);
            world.Damage.FinishWhenBeaten(ParadiseLostAt + FruDamageChecks.ParadiseLostLandsAfter - PandoraAppearsAt, Defeat);
        });
        world.Events.Add(Judging.Shown, 5.76f, () => stage.PandoraSays(0x24));
        world.Events.Add(Judging.None, 6.5f, stage.Hold.Face);
        foreach (var at in PolarizingStrikesAt) world.Events.Add(Judging.None, at + FruP5PolarizingStrikes.EchoAt(FruP5PolarizingStrikes.Rounds - 1) - 1f, stage.Hold.Face);
        ScheduleAutoAttacks(stage);
        SchedulePandorasBox();
        ScheduleTalk();
        ScheduleEnrage();
    }

    // For a run of one mechanic: those from `startsAt` on the phase's clock, where its own begins, to `until`.
    public static void ScheduleAutoAttacks(FruP5Stage stage, float startsAt = 0f, float until = float.PositiveInfinity)
    {
        foreach (var at in AutoAttacksAt)
        {
            if (at <= startsAt || at >= until) continue;
            stage.World.Events.Add(Judging.Shown, at - startsAt, stage.SwingAtTanks);
            stage.World.Events.Add(Judging.None, at - startsAt + AutoAttackLandsAfter, stage.AutoAttackTanks);
        }
    }

    private void SchedulePandorasBox()
    {
        world.Events.Add(Judging.Shown, PandorasBoxAt, () => pandora?.Cast(Actions.PandorasBox));
        world.Events.Add(Judging.Shown, 105.68f, () => stage.PandoraSays(0x22));
        world.Events.Add(Judging.Shown, 112.7f, () => stage.PandoraSays(0x26));
        world.Events.Add(Judging.Shown, 118.68f, () => world.Map.AddEffect(MapEffect.PandoraArenaBox, MapEffect.PandoraArena));
        world.Events.Add(Judging.Shown, 123.78f, () => world.Map.AddEffect(MapEffect.PandoraArenaAfterBox, MapEffect.PandoraArena));
    }

    // The first round's lines are said within the mechanics themselves.
    private void ScheduleTalk()
    {
        world.Events.Add(Judging.Shown, 100.17f, () => stage.BattleTalk(0x2A, RyneBattleTalk));
        world.Events.Add(Judging.Shown, 138.22f, () => stage.BattleTalk(0x2B, RyneBattleTalk));
        world.Events.Add(Judging.Shown, 143.22f, () => stage.BattleTalk(0x2C, GaiaBattleTalk));
        world.Events.Add(Judging.Shown, 150.24f, () => stage.PandoraSays(0x25));
        world.Events.Add(Judging.Shown, 238.24f, () => stage.BattleTalk(0x2D, GaiaBattleTalk));
        world.Events.Add(Judging.Shown, 243.28f, () => stage.BattleTalk(0x2E, RyneBattleTalk));
        world.Events.Add(Judging.Shown, 248.26f, () => stage.PandoraSays(0x2F));
        world.Events.Add(Judging.Shown, 254.72f, () => stage.PandoraSays(0x30));
        world.Events.Add(Judging.Shown, 260.24f, () => stage.BattleTalk(0x31, GaiaBattleTalk));
        world.Events.Add(Judging.Shown, 265.27f, () => stage.BattleTalk(0x32, RyneBattleTalk));
    }

    // In retail Paradise Lost kills everyone 21.5s after its cast starts and the arena goes with them.
    // Here it hits nobody unless the damage check is missed. She goes down as her HP runs out, or at its end in a run
    // without damage checks. UNVERIFIED how retail shows that: she dies like any other enemy.
    private void ScheduleEnrage()
    {
        world.Events.Add(Judging.Shown, ParadiseLostAt, () => pandora?.Cast(ActionId.ParadiseLostCast, animationLock: 13.8f));
        world.Events.Add(Judging.Shown, ParadiseLostAt, () => pandora?.CastFromHelper(ActionId.ParadiseLost, animationLock: 12.6f));
        world.Events.Add(Judging.None, ParadiseLostAt + FruDamageChecks.ParadiseLostLandsAfter, () =>
        {
            world.Damage.Decide();
            world.Damage.AfterCheck(Defeat);
        });
    }

    // The fight is over: nothing she still had coming happens.
    private void Defeat()
    {
        if (pandora is not { Dead: false } boss) return;
        world.Events.Cut();
        foreach (var enemy in world.Children.OfType<SimEnemy>().ToList()) enemy.CancelCast(CastCancelReason.Cancelled);
        boss.SetHealth(0, (uint)FruDamageChecks.PandoraHealth);
        boss.Defeat();
    }
}
