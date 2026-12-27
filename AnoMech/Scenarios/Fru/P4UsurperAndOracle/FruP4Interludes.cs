using System;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game;
using AnoMech.Core.SimObjects;
using AnoMech.Scenarios.Fru.P4CrystallizeTime;
using static AnoMech.Scenarios.Fru.FruConstants;
using Actions = AnoMech.Scenarios.Fru.FruActions;

namespace AnoMech.Scenarios.Fru.P4UsurperAndOracle;

// What P4 does outside its two mechanics: the bosses' arrival and Materialization, both Morn Afahs,
// the last Edge of Oblivion, the enrage, the bosses leaving, and the auto-attacks.
internal sealed class FruP4Interludes(FruP4Stage stage, FruP4State state, Action callOff)
{
    public const float MaterializationAt = 10f;
    public const float FirstMornAfahAt = 78.76f;
    public const float SecondMornAfahAt = 161.41f;
    public const float EnrageAt = 170.79f;
    // Retail cuts the enrage as each boss runs out of HP, anywhere from its first moment to 4.3s in, and
    // everything after counts from the second one. Here it's always at these times, or with damage checks on as it is
    // there: both play on through the second Morn Afah, whatever their HP.
    public const float UsurperBeatenAt = 173.24f;
    public const float OracleBeatenAt = 173.87f;
    public const float BossesGoneAt = 187.03f;

    private static readonly Vector3 UsurperBeatenSpot = new(-5.5f, 0, 0);
    private static readonly Vector3 OracleBeatenSpot = new(5.5f, 0, 0);
    private static readonly Vector3 UsurperBeforeCrystallize = new(0, 0, 5);

    private const float ArrivalDistance = 10f;
    private const float ArrivalWalkSpeed = 9f;

    private static readonly Vector3 KnockedDownSpot = new(0, 0, 14f);
    private const float KnockedDownDragSeconds = 0.5f;
    private static readonly float[] AutoAttacksAt = [27.16f, 30.19f, 33.23f, 68.16f];

    private readonly SimWorld world = stage.World;
    private SimEnemy? usurper => stage.Usurper;
    private SimEnemy? oracle => stage.Oracle;

    public void Schedule()
    {
        ScheduleArrival();
        ScheduleMornAfah(FirstMornAfahAt, first: true);
        ScheduleCrystallizeSpots();
        world.Events.Add(160.26f, stage.EdgeOfOblivion);
        ScheduleMornAfah(SecondMornAfahAt, first: false);
        ScheduleEnrage();
        ScheduleLeaving();
        ScheduleAutoAttacks(stage);
    }

    // For a run of one mechanic: those from `startsAt` on the phase's clock, where its own begins.
    public static void ScheduleAutoAttacks(FruP4Stage stage, float startsAt = 0f)
    {
        foreach (var at in AutoAttacksAt)
            if (at > startsAt) stage.World.Events.Add(Judging.None, at - startsAt, () => AutoAttack(stage));
    }

    private void ScheduleArrival()
    {
        var north = state.UsurperArrivesNorth;
        // A run that starts here has the Fragment's scenery up already; retail shows it at 16.07.
        world.Events.Add(Judging.Shown, 0f, () => world.Map.AddEffect(MapEffect.HidePlatform, MapEffect.FragmentOfFate));
        world.Events.Add(Judging.None, 0.08f, () =>
        {
            stage.SpawnUsurper(new Placement(new Vector3(0, 0, north ? -ArrivalDistance : ArrivalDistance), north ? 0f : MathF.PI), SpawnVisibility.HiddenUntilShown);
            stage.SpawnOracle(new Placement(new Vector3(3.54f, 0, 0), MathF.PI / 4), SpawnVisibility.HiddenUntilShown);
            stage.SpawnVisions(FruP4Stage.VisionsPose.Waiting, hidden: true);
            world.Damage.Begin(FruDamageChecks.P4);
            world.Damage.Track(usurper, FruDamageChecks.P4BossHealth);
            world.Damage.Track(oracle, FruDamageChecks.P4BossHealth);
        });
        world.Events.Add(Judging.Shown, 1.74f, () => stage.BattleTalk(usurper, 0x1C, UsurperBattleTalk));
        world.Events.Add(Judging.Shown, 4.77f, () => usurper?.SetTargetable(true));
        world.Events.Add(Judging.Shown, 4.9f, () => usurper?.PlayActionTimeline(ActionTimelineId.WarpEnd));
        world.Events.Add(Judging.None, 5f, stage.UsurperHold.Face);
        world.Events.Add(Judging.Shown, 9.87f, () => stage.BattleTalk(usurper, 0x1D, UsurperBattleTalk));
        world.Events.Add(Judging.Shown, MaterializationAt, () => usurper?.Cast(ActionId.Materialization, animationLock: 3.1f));
        world.Events.Add(Judging.Shown, 16.07f, () => world.Map.AddEffect(MapEffect.ShowPlatform, MapEffect.FragmentOfFate));
        world.Events.Add(Judging.None, 16.2f, () => usurper?.MoveTo(Vector3.Zero, ArrivalWalkSpeed));
        world.Events.Add(Judging.None, 16.35f, stage.SpawnFragment);
        world.Events.Add(Judging.Shown, 17.19f, () => stage.Gaia?.PlayActionTimeline(TimelineId.VisionShow));
        world.Events.Add(Judging.Shown, 17.19f, () => stage.Ryne?.PlayActionTimeline(TimelineId.VisionShow));
    }

    // Casts by both bosses, one hit: a stack on a single player the whole party shares.
    private void ScheduleMornAfah(float at, bool first)
    {
        world.Events.Add(Judging.Shown, at, () => usurper?.Cast(ActionId.MornAfahUsurper, animationLock: 3.1f));
        world.Events.Add(Judging.Shown, at, () => oracle?.Cast(ActionId.MornAfahOracle, animationLock: 3.1f));
        world.Events.Add(Judging.Hit, at + 6.87f, () =>
        {
            if (stage.Living(state.MornAfahTarget(first)) is { } target)
                usurper?.CastFromHelper(Actions.MornAfah, target, at: new Placement(new Vector3(0, 0, -8f), 0f));
        });
    }

    // Crystallize Time's own entry starts with both bosses in these spots.
    private void ScheduleCrystallizeSpots()
    {
        world.Events.Add(Judging.None, 89.07f, () => usurper?.Face(UsurperBeforeCrystallize));
        world.Events.Add(Judging.None, 89.07f, () => oracle?.Face(Vector3.Zero));
        world.Events.Add(Judging.Shown, 89.07f, () => usurper?.Cast(ActionId.Unnamed, animationLock: 0.6f));
        world.Events.Add(Judging.Shown, 89.07f, () => oracle?.Cast(ActionId.OracleReposition, animationLock: 0.6f));
        world.Events.Add(Judging.None, 89.65f, () => oracle?.SetPosition(new Placement(Vector3.Zero, MathF.PI)));
        world.Events.Add(Judging.None, 89.78f, () => usurper?.SetPosition(new Placement(UsurperBeforeCrystallize, 0f)));
    }

    private void ScheduleEnrage()
    {
        world.Events.Add(Judging.Shown, EnrageAt, () => usurper?.Cast(ActionId.AbsoluteZeroP4, animationLock: 2.1f));
        world.Events.Add(Judging.Shown, EnrageAt, () => oracle?.Cast(ActionId.MemorysEndP4, animationLock: 2.1f));
        // Out of HP sooner, they still play on until here.
        world.Events.Add(Judging.None, EnrageAt, () =>
        {
            world.Damage.EndsWhenBeaten(UsurperBeatenAt - EnrageAt, FruDamageChecks.EnrageLandsAfter, callOff);
            if (!world.Damage.Racing) return;
            world.Damage.WhenBeaten(usurper, () => Beat(usurper, TimelineId.UsurperBeaten));
            world.Damage.WhenBeaten(oracle, () => Beat(oracle, TimelineId.OracleHide));
        });
    }

    private void ScheduleLeaving()
    {
        world.Damage.AfterPhase(Judging.Shown, UsurperBeatenAt, () => Beat(usurper, TimelineId.UsurperBeaten));
        world.Damage.AfterPhase(Judging.Shown, OracleBeatenAt, () => Beat(oracle, TimelineId.OracleHide));
        world.Damage.AfterPhase(Judging.None, 177.17f, () => usurper?.SetPosition(new Placement(UsurperBeatenSpot, 0f)));
        world.Damage.AfterPhase(Judging.None, 177.17f, () => oracle?.SetPosition(new Placement(OracleBeatenSpot, 0f)));
        world.Damage.AfterPhase(Judging.Shown, 177.39f, () => usurper?.PlayActionTimeline(ActionTimelineId.WarpEnd));
        world.Damage.AfterPhase(Judging.Shown, 177.39f, () => oracle?.PlayActionTimeline(TimelineId.OracleShow));
        world.Damage.AfterPhase(Judging.Shown, 179.5f, () => stage.BattleTalk(usurper, 0x36, UsurperBattleTalk));
        world.Damage.AfterPhase(Judging.Shown, 182.62f, () => usurper?.Cast(ActionId.KnockdownPose, animationLock: 2.1f));
        world.Damage.AfterPhase(Judging.Shown, 183.52f, () => usurper?.CastFromHelper(Actions.Knockdown, at: new Placement(new Vector3(0, 0, 15f), MathF.PI)));
        world.Damage.AfterPhase(Judging.None, 184.05f, GatherTheKnockedDown);
        world.Damage.AfterPhase(Judging.Shown, 186.65f, () => world.Map.AddEffect(MapEffect.HidePlatform, MapEffect.FragmentOfFate));
        world.Damage.AfterPhase(Judging.None, BossesGoneAt, RemoveEveryone);
    }

    // The knockdown drags everybody to one spot, where Phase 5 finds them.
    private void GatherTheKnockedDown()
    {
        foreach (var member in world.Party.ActiveMembers().ToList())
        {
            var way = KnockedDownSpot - member.Position;
            if (way.Length() > 0.1f) member.Push(MathF.Atan2(way.X, way.Z), way.Length(), KnockedDownDragSeconds);
        }
    }

    private static void Beat(SimEnemy? boss, ushort timeline)
    {
        if (boss is not { Targetable: true }) return;
        boss.CancelCast(CastCancelReason.Cancelled);
        boss.SetTargetable(false);
        boss.PlayActionTimeline(timeline);
    }

    // Retail removes the Visions here. The bosses and the wyrm go 64s later, UNVERIFIED but likely
    // unseen behind the cutscene, which the sim doesn't play.
    private void RemoveEveryone()
    {
        foreach (var enemy in new[] { stage.Gaia, stage.Ryne, stage.Fragment, usurper, oracle, stage.Wyrm }) enemy?.Despawn();
    }

    // Retail's wyrm stays on the Usurper all phase. Darklit places it itself.
    public void Tick(float elapsed)
    {
        if (elapsed < FruP4CrystallizeTime.PhaseStart || stage.Wyrm is not { } wyrm || usurper is not { } boss) return;
        if (Vector3.DistanceSquared(wyrm.Position, boss.Position) > 0.01f) wyrm.SetPosition(boss.Placement());
    }

    private static void AutoAttack(FruP4Stage stage)
    {
        if (stage.UsurperHold.Tank is { } first) stage.Usurper?.Cast(Actions.UsurperAutoAttackP4, first);
        // The wyrm's go to the second in enmity on the Usurper.
        if (stage.UsurperHold.Second is { } second) stage.Wyrm?.Cast(Actions.GreatWyrmAutoAttack, second);
    }
}
