using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Runtime.CompilerServices;
using AnoMech.Core.EnemyActions;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Party;
using AnoMech.Core.SimObjects;
using static AnoMech.Scenarios.Fru.FruConstants;
using Actions = AnoMech.Scenarios.Fru.FruActions;

namespace AnoMech.Scenarios.Fru.P1Fatebreaker;

// What the pieces of P1 share: the clock, the Fatebreaker and his images, and the mechanics he repeats.
// In JP the off tank takes him at the first Powder Mark Trail and so gets the second; else the main tank gets both.
internal sealed class FruP1Stage(SimWorld world, float startsAt, bool tanksSwapAtTheFirstMark = false)
{
    public static readonly Placement Center = new(Vector3.Zero, MathF.PI);

    // Where a Solemn Charge ends, short of its target.
    private const float ChargeGap = 5.5f;
    private const float ChargeLandsAfter = 1f;
    // The Burnt Strikes are aimed from this far behind whoever swings them.
    private const float LineReach = 40f;
    private const float FirstSwapAt = 22.6f;
    private const float SecondSwapAt = 127.3f;

    public SimWorld World => world;
    public SimEnemy? Fatebreaker { get; private set; }
    public FruTankHold Hold { get; } = new(world, tanksSwapAtTheFirstMark && startsAt > FirstSwapAt ? PartyRole.OffTank : PartyRole.MainTank);

    private SimCharacter? marked;

    public void At(float time, Action act, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0)
        => At(Judging.Unknown, time, act, file, line);

    public void At(Judging judging, float time, Action act, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0)
        => world.Events.Add(judging, time - startsAt, act, file, line);

    public void AfterPhase(float time, Action act, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0)
        => world.Damage.AfterPhase(Judging.Unknown, time - startsAt, act, file, line);

    public void SpawnFatebreaker(bool hidden)
    {
        Fatebreaker = Hold.Attach(world.SpawnEnemy(new EnemySpawnConfig(
            BNpcBaseId: BNpcBaseId.Fatebreaker,
            NameId: BNpcNameId.Fatebreaker,
            Level: Level,
            Targetable: !hidden,
            Visibility: hidden ? SpawnVisibility.HiddenUntilShown : SpawnVisibility.Visible,
            Placement: Center,
            LayoutId: LayoutId.Fatebreaker)));
        Hold.Face();
    }

    // He waits north of the middle and runs in as he is pulled, then turns to his tank.
    public void WaitForThePull(float pullsIn)
    {
        Fatebreaker?.SetTarget(null, follow: false);
        Hold.StopFacing();
        Fatebreaker?.SetPosition(new Placement(new Vector3(0, 0, -10f), 0f));
        world.Events.Add(Judging.None, pullsIn + 0.3f, () => Fatebreaker?.MoveTo(Vector3.Zero, 7f));
        world.Events.Add(Judging.None, pullsIn + 1.8f, Hold.Face);
    }

    // UNVERIFIED: whether retail lists the images in the enemy list.
    public SimEnemy? SpawnImage(Placement placement)
        => world.SpawnEnemy(new EnemySpawnConfig(
            BNpcBaseId: BNpcBaseId.FatebreakersImage,
            NameId: BNpcNameId.FatebreakersImage,
            Level: Level,
            EnemyList: EnemyListMode.Never,
            Visibility: SpawnVisibility.HiddenUntilShown,
            Placement: placement,
            LayoutId: LayoutId.FatebreakersImage));

    public SimCharacter? Living(PartyRole role) => world.Party.Get(role) is { } member && member.IsAlive() ? member : null;

    public IEnumerable<SimCharacter> NearestTo(SimCharacter who)
        => world.Party.ActiveMembers().Where(m => m != who).OrderBy(m => Vector3.Distance(m.Position, who.Position));

    public void BattleTalk(uint line)
    {
        if (Fatebreaker is { } boss) world.Map.DirectorUpdate(0x80000027U, line, 0x2U, BNpcNameId.Fatebreaker, boss.EntityId);
    }

    // One cone at each player. Three repeats follow the first cones, not the players: along the same
    // lines, then turned 22.5° clockwise each time.
    public void BaitCyclonicBreak(SimEnemy? caster)
    {
        var cones = world.Party.ActiveMembers().Select(m => Center.Face(m.Position)).ToList();
        foreach (var cone in cones) caster?.CastFromHelper(Actions.CyclonicBreakBait, at: cone);
        world.Events.Add(2.06f, () => RepeatCyclonicBreak(caster, cones, 0f));
        world.Events.Add(4.11f, () => RepeatCyclonicBreak(caster, cones, -MathF.PI / 8f));
        world.Events.Add(6.17f, () => RepeatCyclonicBreak(caster, cones, -MathF.PI / 4f));
    }

    private static void RepeatCyclonicBreak(SimEnemy? caster, List<Placement> cones, float turn)
    {
        foreach (var cone in cones) caster?.CastFromHelper(Actions.CyclonicBreakRepeat, at: cone.AddToRotation(turn));
    }

    // Retail's pair stacks always go on the four DPS. The spread comes out of a helper on each player,
    // and its lightning shows where the helper stands.
    public void PairsOrSpread(SimEnemy? caster, bool pairs)
    {
        foreach (var role in Enum.GetValues<PartyRole>())
            if ((!pairs || role.IsDps()) && Living(role) is { } target)
                caster?.CastFromHelper(pairs ? Actions.Sinsmoke : Actions.Sinsmite, target, at: pairs ? Center : target.Placement());
    }

    // Whom the next buster is for: the marked tank until the mark explodes, whoever takes the boss off them meanwhile.
    public SimCharacter? BusterTank => marked is { } tank && tank.IsAlive() ? tank : Hold.Tank;

    // On the marked tank and on whoever stands nearest them.
    public void ExplodePowderMark()
    {
        if (marked is not { } tank || !tank.IsAlive()) return;
        Fatebreaker?.CastFromHelper(Actions.BurnMark, at: tank.Placement());
        if (NearestTo(tank).FirstOrDefault() is { } nearest) Fatebreaker?.CastFromHelper(Actions.BurnMark, at: nearest.Placement());
        marked = null;
    }

    public static void Line(SimEnemy? image, EnemyAction strike, EnemyAction followUp, Placement from)
    {
        var origin = from.MoveForward(-LineReach).Position;
        image?.Cast(strike, origin);
        image?.CastFromHelper(followUp, origin, at: from);
    }

    public void SwapTanksAfterTheFirstMark()
    {
        if (tanksSwapAtTheFirstMark) At(Judging.None, FirstSwapAt, () => Hold.SwapTo(PartyRole.OffTank));
    }

    public void SwapTanksAfterTheSecondMark()
        => At(Judging.None, SecondSwapAt, () => Hold.SwapTo(tanksSwapAtTheFirstMark ? PartyRole.MainTank : PartyRole.OffTank));

    public void PowderMarkTrail()
    {
        marked = Hold.Tank;
        marked?.AttachLockonVfx(LockonId.PowderMarkTrail);
        Fatebreaker?.Cast(Actions.PowderMarkTrail, marked);
    }

    // Retail holds them through his casts and for as long as he is away.
    public void AutoAttacks(params float[] times)
    {
        foreach (var time in times)
            At(Judging.None, time, () =>
            {
                if (Hold.Tank is { } tank) Fatebreaker?.Cast(Actions.FatebreakerAutoAttack, tank);
            });
    }

    public void BurnishedGlory() => Fatebreaker?.Cast(Actions.BurnishedGlory);

    public void FloatingFetters(SimEnemy? caster, PartyRole role)
    {
        if (Living(role) is { } target) caster?.Cast(Actions.FloatingFetters, target);
    }

    public void SolemnCharge(SimEnemy? caster, EnemyAction charge, PartyRole role)
    {
        if (caster is null || Living(role) is not { } target) return;
        caster.Cast(charge, target);
        world.Events.Add(ChargeLandsAfter, () => caster.SetPosition(new Placement(target.Position, 0f).Face(caster.Position).MoveForward(ChargeGap).Face(target.Position)));
    }

    public void OnStatusLost(StatusLost lost)
    {
        if (lost.StatusId != StatusId.FatedBurnMark || lost.Reason != StatusLossReason.Died) return;
        Fatebreaker?.CastFromHelper(Actions.FatedBurnMark, lost.Holder.Position, at: lost.Holder.Placement());
    }
}
