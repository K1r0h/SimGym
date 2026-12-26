using System.Linq;
using System.Numerics;
using AnoMech.Core.Game;
using AnoMech.Core.SimObjects;
using static AnoMech.Scenarios.Fru.FruConstants;
using static AnoMech.Scenarios.Fru.P1Fatebreaker.FruP1FatebreakerState;
using Actions = AnoMech.Scenarios.Fru.FruActions;

namespace AnoMech.Scenarios.Fru.P1Fatebreaker;

// Four tethers, the first from the Fatebreaker and the rest from images, that go off in turn out of
// whoever holds them: fire is one cone at the nearest player that four must share, lightning a hit
// on the holder and a cone at each of the three nearest.
internal sealed class FruP1FallOfFaith(FruP1Stage stage, FruP1FatebreakerState state)
{
    private static readonly float[] TetheredAt = [90.56f, 93.72f, 96.23f, 98.75f];
    private static readonly int[] ImageOctants = [7, 0, 1];

    private const float FettersAfter = 9.67f;
    private const float ChargeAfter = 11.71f;
    private const float HitAfter = 13.05f;
    // The Fatebreaker's own tether runs this much behind the images'.
    private const float FirstRoundLag = 0.13f;
    private const float BowShockAfterSinsmite = 0.31f;

    private readonly SimEnemy?[] images = new SimEnemy?[ImageOctants.Length];

    public void Schedule()
    {
        stage.At(86f, SpawnImages);
        for (var round = 0; round < TetheredAt.Length; round++) ScheduleRound(round, TetheredAt[round], round == 0 ? FirstRoundLag : 0f);
        stage.AutoAttacks(87.08f, 90.11f, 113.46f);
        stage.At(114.55f, stage.BurnishedGlory);
    }

    private void SpawnImages()
    {
        for (var i = 0; i < images.Length; i++)
            images[i] = stage.SpawnImage(new Placement(Point(ImageOctants[i], Geometry.ArenaRadius), 0f).Face(Vector3.Zero));
    }

    private void ScheduleRound(int round, float start, float lag)
    {
        var tether = state.FaithTethers[round];
        if (round > 0)
        {
            stage.At(Judging.Shown, start - 1.06f, () => images[round - 1]?.PlayActionTimeline(ActionTimelineId.WarpEnd));
            stage.At(Judging.Shown, start + 14.79f, () => images[round - 1]?.PlayActionTimeline(ActionTimelineId.WarpStart));
        }
        stage.At(start, () => Tether(round, tether));
        stage.At(Judging.Shown, start + 0.06f, () => Caster(round)?.Cast(tether.Fire ? ActionId.FallOfFaithFire : ActionId.FallOfFaithLightning));
        stage.At(start + lag + FettersAfter, () => stage.FloatingFetters(Caster(round), tether.Role));
        stage.At(start + lag + ChargeAfter, () => stage.SolemnCharge(Caster(round), tether.Fire ? Actions.FaithSolemnChargeFire : Actions.FaithSolemnChargeLightning, tether.Role));
        if (tether.Fire) stage.At(start + lag + HitAfter, () => Sinblaze(round, tether));
        else
        {
            stage.At(start + lag + HitAfter, () => Sinsmite(round, tether));
            stage.At(start + lag + HitAfter + BowShockAfterSinsmite, () => BowShock(round, tether));
        }
    }

    private SimEnemy? Caster(int round) => round == 0 ? stage.Fatebreaker : images[round - 1];

    private void Tether(int round, FaithTether tether)
    {
        if (Caster(round) is not { } caster || stage.Living(tether.Role) is not { } target) return;
        stage.World.Tether(caster, target, tether.Fire ? TetherId.FaithFire : TetherId.FaithLightning, duration: 9.6f);
        target.AddStatus(StatusId.Prey, 13.14f);
    }

    private void Sinblaze(int round, FaithTether tether)
    {
        if (stage.Living(tether.Role) is not { } holder || stage.NearestTo(holder).FirstOrDefault() is not { } bait) return;
        Caster(round)?.CastFromHelper(Actions.FaithSinblaze, at: holder.Placement().Face(bait.Position), originator: holder);
    }

    private void Sinsmite(int round, FaithTether tether)
    {
        if (stage.Living(tether.Role) is { } holder) Caster(round)?.CastFromHelper(Actions.FaithSinsmite, holder, at: holder.Placement());
    }

    private void BowShock(int round, FaithTether tether)
    {
        if (stage.Living(tether.Role) is not { } holder) return;
        foreach (var bait in stage.NearestTo(holder).Take(3).ToList())
            Caster(round)?.CastFromHelper(Actions.FaithBowShock, at: holder.Placement().Face(bait.Position), originator: holder);
    }
}
