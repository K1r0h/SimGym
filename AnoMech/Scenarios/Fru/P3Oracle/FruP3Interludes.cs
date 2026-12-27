using System;
using System.Numerics;
using AnoMech.Core.Game;
using AnoMech.Core.SimObjects;
using static AnoMech.Scenarios.Fru.FruConstants;
using Actions = AnoMech.Scenarios.Fru.FruActions;

namespace AnoMech.Scenarios.Fru.P3Oracle;

// What P3 does outside its two mechanics: her arrival and Hell's Judgment, Shockwave Pulsar and Black
// Halo between them, the enrage and her leaving, and the auto-attacks.
internal sealed class FruP3Interludes(FruP3Stage stage)
{
    public const float JudgmentAt = 5f;
    public const float BlackHaloAt = 82.7f;
    public const float MemorysEndAt = 152.76f;
    // P4 overlaps with this: its Usurper, Oracle and Visions come in from 166.98 on, and it opens with
    // Materialization at 176.86.
    public const float OracleGoneAt = 178.82f;

    private static readonly Vector3 ArrivalSpot = new(0, 0, 10f);

    private static readonly float[] AutoAttacksAt = [74.49f, 82.52f, 90.58f, 93.61f, 98.66f, 106.7f, 113.75f, 142.95f, 151.02f];

    private readonly SimWorld world = stage.World;
    private SimEnemy? oracle => stage.Oracle;

    public void Schedule()
    {
        ScheduleArrival();
        ScheduleBetweenTheMechanics();
        ScheduleEnrage();
        ScheduleLeaving();
        ScheduleAutoAttacks(stage);
    }

    // For a run of one mechanic: those from `startsAt` on the phase's clock, where its own begins, to `until`.
    public static void ScheduleAutoAttacks(FruP3Stage stage, float startsAt = 0f, float until = float.PositiveInfinity)
    {
        foreach (var at in AutoAttacksAt)
            if (at > startsAt && at < until) stage.World.Events.Add(Judging.None, at - startsAt, () => AutoAttack(stage));
    }

    private void ScheduleArrival()
    {
        world.Events.Add(Judging.None, 0f, () =>
        {
            stage.SpawnOracle(new Placement(ArrivalSpot, MathF.PI), SpawnVisibility.HiddenUntilShown);
            world.Damage.Begin(FruDamageChecks.P3);
            world.Damage.Track(stage.Oracle, FruDamageChecks.OracleHealth, FruDamageChecks.OracleLeaves, lowest: FruDamageChecks.Holds);
        });
        world.Events.Add(Judging.Shown, 1.61f, () => stage.OracleBattleTalk(0x1A));
        // Retail makes her visible without a timeline; the Oracle of P4 comes in with this one.
        world.Events.Add(Judging.Shown, 4.91f, () => oracle?.PlayActionTimeline(TimelineId.OracleShow));
        world.Events.Add(Judging.Shown, 4.91f, () => oracle?.SetTargetable(true));
        world.Events.Add(Judging.None, 4.95f, stage.Hold.Face);
        world.Events.Add(Judging.Shown, JudgmentAt, () => oracle?.Cast(Actions.HellsJudgment));
        world.Events.Add(Judging.Shown, 8.62f, () => stage.OracleBattleTalk(0x1B));
        world.Events.Add(Judging.None, 12.1f, stage.Hold.StopFacing);
        world.Events.Add(Judging.Shown, 12.14f, () => oracle?.Cast(ActionId.OracleReposition, animationLock: 1.1f));
        world.Events.Add(Judging.None, 12.72f, () => oracle?.SetPosition(new Placement(Vector3.Zero, MathF.PI)));
    }

    private void ScheduleBetweenTheMechanics()
    {
        world.Events.Add(Judging.None, 72f, () => stage.Hold.Target());
        world.Events.Add(Judging.None, 74.4f, stage.Hold.Face);
        ScheduleShockwavePulsar(74.58f);
        world.Events.Add(Judging.Shown, BlackHaloAt, BlackHalo);
        world.Events.Add(Judging.None, 94f, stage.Hold.StopFacing);
    }

    private void ScheduleShockwavePulsar(float at)
    {
        world.Events.Add(Judging.Shown, at - 0.1f, () => oracle?.VoiceLine(VoiceLineId.ShockwavePulsar));
        world.Events.Add(Judging.Shown, at, () => oracle?.Cast(Actions.ShockwavePulsar));
    }

    private void BlackHalo()
    {
        if (stage.Hold.Tank is not { } tank) return;
        tank.AttachLockonVfx(LockonId.BlackHalo);
        oracle?.Cast(Actions.BlackHalo, tank);
    }

    // As it goes off once she is low enough: a raidwide the party lives through. A run
    // without damage checks always goes this way.
    private void ScheduleEnrage()
    {
        world.Events.Add(Judging.None, 142.9f, stage.Hold.Face);
        world.Events.Add(Judging.Shown, MemorysEndAt, () => oracle?.Cast(ActionId.MemorysEndCast, animationLock: 3.6f));
        world.Events.Add(Judging.None, 162.81f, () => world.Damage.Decide());
        world.Events.Add(Judging.Hit, 162.81f, MemorysEnd);
    }

    private void MemorysEnd()
    {
        if (world.Damage.Missed) oracle?.CastFromHelper(ActionId.MemorysEndEnrage, at: new Placement(Vector3.Zero, 0f));
        else oracle?.CastFromHelper(Actions.MemorysEnd, at: new Placement(Vector3.Zero, 0f));
    }

    private void ScheduleLeaving()
    {
        world.Events.Add(Judging.None, 166.3f, () => world.Damage.AfterCheck(stage.Hold.StopFacing));
        world.Events.Add(Judging.Shown, 166.3f, () => world.Damage.AfterCheck(() => oracle?.SetTargetable(false)));
        world.Events.Add(Judging.Shown, 166.39f, () => world.Damage.AfterCheck(() => oracle?.PlayActionTimeline(TimelineId.OracleBeaten)));
        world.Events.Add(Judging.Shown, 167.32f, () => world.Damage.AfterCheck(() => oracle?.SetModelState(4)));
        world.Events.Add(Judging.Shown, 172.81f, () => world.Damage.AfterCheck(() => oracle?.PlayActionTimeline(TimelineId.OracleRises)));
        world.Events.Add(Judging.Shown, 173.74f, () => world.Damage.AfterCheck(() => oracle?.SetModelState(0)));
        world.Events.Add(Judging.Shown, 174.41f, () => world.Damage.AfterCheck(() => oracle?.PlayActionTimeline(TimelineId.OracleHide)));
        world.Events.Add(Judging.None, OracleGoneAt, () => world.Damage.AfterCheck(() => oracle?.Despawn()));
    }

    private static void AutoAttack(FruP3Stage stage)
    {
        if (stage.Hold.Tank is { } tank) stage.Oracle?.Cast(Actions.OracleAutoAttack, tank);
    }
}
