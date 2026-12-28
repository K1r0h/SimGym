using System;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game.Ai;
using AnoMech.Core.Game.Party;
using AnoMech.Core.SimObjects;
using static AnoMech.Scenarios.Fru.P1Fatebreaker.FruP1FatebreakerState;

namespace AnoMech.Scenarios.Fru.P1Fatebreaker;

public sealed class FruP1FatebreakerAi(FruP1Parts parts, float startsAt, bool lpdu = false) : IScenarioAi<FruP1FatebreakerState>
{
    public string Name => lpdu ? "EU" : "NA · Clock Spots";
    public string Group => lpdu ? "EU" : "NA";

    private const float DodgeOctants = 0.5f;
    private const float TightJitter = 0.15f;
    private const float LaneJitter = 0.1f;
    private const float LaneOffset = 5.4f;
    private const float HolderDistance = 5.4f;
    private const float BehindDistance = 7.3f;
    private const float BowShockSpread = 1.8f;
    private const float TankLane = 5f;
    private const float BusterSpread = 6f;
    private const float CallInRadius = 8f;
    private const float StackRadius = 13.5f;
    private const float InnerSpreadRadius = 13f;
    private const float OuterSpreadRadius = 19.4f;
    private const float FlankSpreadOctants = 17.3f / 45f;

    private static readonly int[] Clocks = [0, 2, 6, 4, 5, 3, 7, 1];
    private static readonly int[] WallClocks = [0, 1, 6, 4, 5, 3, 7, 2];

    internal sealed record ConeRadii(float[] Bait, float[] Resolve);

    internal static readonly ConeRadii OpenerPairs = new([6.8f, 5.5f, 7f, 8.5f, 6.4f, 6.8f, 8.2f, 6.4f], [7.2f, 5.9f, 7.2f, 7.5f, 6.6f, 7.3f, 7.8f, 7.1f]);
    private static readonly ConeRadii OpenerSpread = new([6f, 5.5f, 14.5f, 13.3f, 6.3f, 6.7f, 13.6f, 11.4f], [6f, 5.9f, 17.4f, 13.5f, 6.4f, 7f, 15f, 16.3f]);

    internal static readonly ConeRadii ImagePairs = new([10.2f, 10f, 7.1f, 4.5f, 7.5f, 8.8f, 10f, 10f], [10.3f, 9.6f, 7.9f, 7.8f, 7.5f, 9f, 9.7f, 9.8f]);
    private static readonly ConeRadii ImageSpread = new([6.4f, 10f, 8.3f, 5.1f, 7.4f, 8.8f, 13.1f, 12.9f], [6.3f, 7.2f, 17f, 12.1f, 6.3f, 7.1f, 15.9f, 16.5f]);

    private static readonly ConeRadii LpduImageSpread = new([6.4f, 10f, 8.3f, 9f, 7.4f, 7.4f, 13.1f, 12.9f], [6.3f, 6.3f, 13.5f, 14f, 6.3f, 6.3f, 13.5f, 13.5f]);

    private static readonly Vector2[] BusterSpots =
        [new(0, -6.9f), new(5.5f, 0), new(-8.9f, 0), new(0, 5.7f), new(-4.3f, 4.3f), new(4.8f, 4.6f), new(-13.2f, -13.2f), new(7.3f, -1.5f)];

    private static readonly Vector2[] WallSpots =
        [new(1f, -18.8f), new(13.2f, -13.5f), new(-16f, 0), new(0, 16.1f), new(-13.1f, 13.1f), new(13.2f, 13.1f), new(-13.5f, -13.5f), new(16.1f, 0)];

    internal static readonly Vector2[] PartySpots =
        [new(0, -5.1f), new(1.2f, -6.2f), new(-1.4f, 4.8f), new(0.2f, 5.5f), new(-0.2f, 5.2f), new(0.6f, 4.8f), new(0, 5.6f), new(1.2f, 5.4f)];

    private static readonly PartyRole[] FixedSoakers = [PartyRole.RegenHealer, PartyRole.CasterDps, PartyRole.ShieldHealer];
    private static readonly PartyRole[] FillSoakers = [PartyRole.MeleeDpsA, PartyRole.MeleeDpsB, PartyRole.PhysRangedDps];

    private static readonly PartyRole[] WestToEast =
    [
        PartyRole.PhysRangedDps, PartyRole.RegenHealer, PartyRole.MeleeDpsA, PartyRole.MainTank,
        PartyRole.OffTank, PartyRole.MeleeDpsB, PartyRole.ShieldHealer, PartyRole.CasterDps,
    ];

    // The line for Fall of Faith, in the order of WestToEast: medians of 175 pulls, everyone in place about 3s before
    // the first tether. The main tank keeps the boss north of it.
    private static readonly Vector2[] CongaLine =
        [new(-7.8f, 4.9f), new(-5f, 5.2f), new(-2f, 4.9f), new(0, -5f), new(1f, 4.8f), new(3f, 5.2f), new(5.2f, 5.4f), new(7.6f, 4.6f)];

    private static readonly PartyRole[] LpduNorthToSouth =
    [
        PartyRole.RegenHealer, PartyRole.ShieldHealer, PartyRole.MainTank, PartyRole.OffTank,
        PartyRole.MeleeDpsA, PartyRole.MeleeDpsB, PartyRole.PhysRangedDps, PartyRole.CasterDps,
    ];

    private static readonly PartyRole[] LpduFillSoakers = [PartyRole.MeleeDpsA, PartyRole.PhysRangedDps, PartyRole.MeleeDpsB];
    private static readonly float[] LpduLineX = [2f, 7f, -10f, 0f, -5f, 2f, -5f, 10f];
    private const float LpduCongaWest = -6f;
    private const float LpduCongaSpacing = 2.6f;

    public static PullFormation PullFormation { get; } =
        new(AnoMech.Scenarios.PullFormation.ScatteredSouth, Enum.GetValues<PartyRole>().Select(role => ConeBaitSpot(role, OpenerPairs)).ToList());

    private FruP1FatebreakerState state = null!;

    public void Run(FruP1FatebreakerState stateParam, SimWorld world)
    {
        state = stateParam;
        var ai = new AiManager(world, startsAt, knownAhead: true);
        if (parts.HasFlag(FruP1Parts.Opener)) Opener(ai);
        if (parts.HasFlag(FruP1Parts.UtopianSky)) UtopianSky(ai);
        if (parts.HasFlag(FruP1Parts.ImageCyclonicBreak)) ImageCyclonicBreak(ai);
        if (parts.HasFlag(FruP1Parts.TurnOfTheHeavens)) TurnOfTheHeavens(ai);
        if (parts.HasFlag(FruP1Parts.FallOfFaith)) FallOfFaith(ai);
        if (parts.HasFlag(FruP1Parts.Towers)) Towers(ai);
    }

    private void Opener(AiManager ai)
    {
        ai.Move(0.5f, () => ByRole(role => ConeBaitSpot(role, OpenerPairs)));
        ai.Move(6f, () => ByRole(role => ConeBaitSpot(role, OpenerRadii)), jitter: TightJitter, arrivalTime: 12f);
        ai.Move(12.2f, () => ByRole(role => PairOrSpreadSpot(role, state.OpenerPairs, OpenerRadii)), jitter: TightJitter, arrivalTime: 14.1f);
        ai.Move(14.3f, () => ByRole(role => ConeBaitSpot(role, OpenerRadii)), jitter: TightJitter, arrivalTime: 16.15f);
        ai.Move(16.3f, () => ByRole(role => PairOrSpreadSpot(role, state.OpenerPairs, OpenerRadii)), jitter: TightJitter, arrivalTime: 18.2f);
        ai.Move(18.4f, () => ByRole(role => BusterSpots[(int)role]));
    }

    private void UtopianSky(AiManager ai)
    {
        ai.Move(33.2f, () => ByRole(role => WallSpots[(int)role]));
        ai.Move(39.3f, () => ByRole(role => HasRaisedImage(role) ? CallInSpot(role) : null));
        ai.Move(39.7f, () => ByRole(role => IsOppositeRaisedImage(role) ? CallInSpot(role) : null));
        ai.Move(41f, () => ByRole(role => state.UtopianStacks ? StackSpot(role) : SpreadSpot(role)), jitter: TightJitter);
    }

    private void ImageCyclonicBreak(AiManager ai)
    {
        ai.Move(48f, () => ByRole(role => ConeBaitSpot(role, ImageRadii)), jitter: TightJitter);
        ai.Move(54.1f, () => ByRole(role => PairOrSpreadSpot(role, state.ImagePairs, ImageRadii)), jitter: TightJitter, arrivalTime: 56f);
        ai.Move(56.2f, () => ByRole(role => ConeBaitSpot(role, ImageRadii)), jitter: TightJitter, arrivalTime: 58.05f);
        ai.Move(58.2f, () => ByRole(role => PairOrSpreadSpot(role, state.ImagePairs, ImageRadii)), jitter: TightJitter, arrivalTime: 60.1f);
    }

    private void TurnOfTheHeavens(AiManager ai)
    {
        ai.Move(60.35f, () => ByRole(role => new Vector2(lpdu ? LpduLineX[(int)role] : 0, NorthForLines(role) ? -14.5f : 14.5f)));
        ai.Move(62.6f, () => ByRole(role => TowardSafeSide(3f, NorthForLines(role) ? -13.5f : 13.5f)));
        ai.Move(64.3f, () => ByRole(role => TowardSafeSide(7f, StackLane(role))), jitter: TightJitter);
        ai.Move(68.45f, () => ByRole(role => TowardSafeSide(3f, StackLane(role))), jitter: LaneJitter);
        ai.Move(72.4f, () => ByRole(role => TowardSafeSide(11f, StackLane(role))), jitter: LaneJitter, strict: true);
        ai.Move(77.3f, () => ByRole(role => PartySpots[(int)role]));
    }

    private void FallOfFaith(AiManager ai)
    {
        ai.Move(84.5f, () => ByRole(role => CongaSpot(role)), jitter: TightJitter);
        ai.Move(92f, () => ByRole(role => HoldsTether(role, 0) ? FaithSpot(-HolderDistance) : null), jitter: TightJitter);
        ai.Move(95.2f, () => ByRole(role => HoldsTether(role, 1) ? FaithSpot(HolderDistance) : null), jitter: TightJitter);
        ai.Move(97.7f, () => ByRole(role => HoldsTether(role, 2) ? FaithSpot(-BehindDistance) : null), jitter: TightJitter);
        ai.Move(100.2f, () => ByRole(role => HoldsTether(role, 3) ? FaithSpot(BehindDistance) : BaitSpot(role, firstSide: true, round: 0) ?? BaitSpot(role, firstSide: false, round: 1)), jitter: TightJitter);
        ai.Move(104.6f, () => ByRole(role => SwapHolders(role, first: 0, second: 2) ?? BaitSpot(role, firstSide: true, round: 2)), jitter: TightJitter);
        ai.Move(107.6f, () => ByRole(role => SwapHolders(role, first: 1, second: 3) ?? BaitSpot(role, firstSide: false, round: 3)), jitter: TightJitter);
        ai.Move(112.6f, () => ByRole(role => PartySpots[(int)role]));
    }

    private void Towers(AiManager ai)
    {
        ai.Move(120.5f, () => ByRole(role => PartySpots[(int)role]));
        ai.Move(134.4f, () => ByRole(role => state.TowersKnockback ? BesideTheLine(role, 6.7f) : role.IsTank() ? BesideTheLine(role, 12f) : TowerSpot(role)), jitter: TightJitter);
        ai.Move(139.75f, () => ByRole(role => state.TowersKnockback ? BesideTheLine(role, 1f) : null), jitter: TightJitter);
        ai.Move(142.7f, () => ByRole(role => role.IsTank() ? BusterSpot(role) : TowerSpot(role)), jitter: TightJitter);
        ai.Move(145f, () => ByRole(role => PartySpots[(int)role]));
    }

    private ConeRadii OpenerRadii => state.OpenerPairs ? OpenerPairs : OpenerSpread;

    private ConeRadii ImageRadii => state.ImagePairs ? ImagePairs : lpdu ? LpduImageSpread : ImageSpread;

    private bool HasRaisedImage(PartyRole role) => state.RaisedImages.Contains(WallClocks[(int)role]);

    private bool IsOppositeRaisedImage(PartyRole role) => state.RaisedImages.Contains((WallClocks[(int)role] + 4) % 8);

    private static Vector2? CallInSpot(PartyRole role) => Spot(WallClocks[(int)role], CallInRadius);

    private static bool GroupOne(PartyRole role) => ((int)role & 1) == 0;

    private int GroupOneSafeOctant => state.SafeLine == 0 ? 0 : state.SafeLine + 4;

    private int SafeOctant(PartyRole role) => (GroupOneSafeOctant + (GroupOne(role) ? 0 : 4)) % 8;

    private Vector2? StackSpot(PartyRole role) => Spot(SafeOctant(role), StackRadius);

    private Vector2? LpduSpreadSpot(PartyRole role) => role switch
    {
        PartyRole.RegenHealer or PartyRole.ShieldHealer => Spot(SafeOctant(role), InnerSpreadRadius),
        PartyRole.MainTank or PartyRole.OffTank => Spot(SafeOctant(role), OuterSpreadRadius),
        PartyRole.MeleeDpsA or PartyRole.MeleeDpsB => Spot(SafeOctant(role) + FlankSpreadOctants, OuterSpreadRadius),
        _ => Spot(SafeOctant(role) - FlankSpreadOctants, OuterSpreadRadius),
    };

    private Vector2? SpreadSpot(PartyRole role) => role switch
    {
        _ when lpdu => LpduSpreadSpot(role),
        PartyRole.MainTank or PartyRole.OffTank => Spot(SafeOctant(role), InnerSpreadRadius),
        PartyRole.RegenHealer or PartyRole.ShieldHealer => Spot(SafeOctant(role), OuterSpreadRadius),
        PartyRole.MeleeDpsA or PartyRole.CasterDps => Spot(SafeOctant(role) + FlankSpreadOctants, OuterSpreadRadius),
        _ => Spot(SafeOctant(role) - FlankSpreadOctants, OuterSpreadRadius),
    };

    private bool HoldsTether(PartyRole role, int round) => state.FaithTethers[round].Role == role;

    private Vector2? SwapHolders(PartyRole role, int first, int second)
    {
        var side = first == 0 ? -1f : 1f;
        if (HoldsTether(role, first)) return FaithSpot(side * BehindDistance);
        return HoldsTether(role, second) ? FaithSpot(side * HolderDistance) : null;
    }

    private Vector2? BaitSpot(PartyRole role, bool firstSide, int round)
    {
        var free = (lpdu ? LpduNorthToSouth : WestToEast).Where(r => state.FaithTethers.All(t => t.Role != r)).ToArray();
        PartyRole[] pair = firstSide ? [free[0], free[1]] : lpdu ? [free[2], free[3]] : [free[3], free[2]];
        var place = Array.IndexOf(pair, role);
        if (place < 0) return null;
        var side = firstSide ? -1f : 1f;
        if (state.FaithTethers[round].Fire) return FaithSpot(side * BehindDistance);
        var firstOfThePair = lpdu ? -side * BowShockSpread : -BowShockSpread;
        return FaithSpot(side * HolderDistance, place == 0 ? firstOfThePair : -firstOfThePair);
    }

    private Vector2 FaithSpot(float along, float across = 0f) => lpdu ? new(across, along) : new(along, across);

    private Vector2 CongaSpot(PartyRole role)
        => lpdu
            ? new(LpduCongaWest, (Array.IndexOf(LpduNorthToSouth, role) - 3.5f) * LpduCongaSpacing)
            : CongaLine[Array.IndexOf(WestToEast, role)];

    private float TowerSide => state.TowersEast ? 1f : -1f;

    private Vector2 BesideTheLine(PartyRole role, float distance) => role switch
    {
        PartyRole.MainTank => new(-TowerSide * distance, -TankLane),
        PartyRole.OffTank => new(-TowerSide * distance, TankLane),
        _ => new(TowerSide * distance, TowerSpot(role).Y),
    };

    private Vector2 BusterSpot(PartyRole role) => new(-TowerSide * BusterSpread, role == PartyRole.MainTank ? -BusterSpread : BusterSpread);

    private Vector2 TowerSpot(PartyRole role)
    {
        var spot = FruP1Towers.TowerSpot(TowerOf(role), state.TowersEast);
        return new(spot.X, spot.Z);
    }

    private int TowerOf(PartyRole role)
    {
        var place = Array.IndexOf(FixedSoakers, role);
        if (place >= 0) return place;
        if (lpdu) return LpduFillTower(Array.IndexOf(LpduFillSoakers, role));
        var fill = Enumerable.Range(0, FixedSoakers.Length).SelectMany(tower => Enumerable.Repeat(tower, state.TowerSoakers[tower] - 1));
        return fill.ElementAt(Array.IndexOf(FillSoakers, role));
    }

    private int LpduFillTower(int home)
        => state.TowerSoakers[home] > 1 ? home : state.TowerSoakers.ToList().FindIndex(soakers => soakers > 2);

    private bool NorthForLines(PartyRole role)
        => lpdu ? GroupOne(role) : role is PartyRole.MainTank or PartyRole.OffTank or PartyRole.PhysRangedDps or PartyRole.CasterDps;

    private Vector2 TowardSafeSide(float distance, float z) => new(state.LargeCirclesEast ? -distance : distance, z);

    private float StackLane(PartyRole role) => StacksNorth(role) ? -LaneOffset : LaneOffset;

    private bool LpduStacksNorth(PartyRole role)
    {
        var groupOne = GroupOne(role);
        var crowdedGroup = GroupOne(state.LongTether);
        if (crowdedGroup != GroupOne(state.ShortTether)) return groupOne;
        var adjusts = LpduAdjustOrder(state.LongTether) < LpduAdjustOrder(state.ShortTether) ? state.LongTether : state.ShortTether;
        return role == adjusts || role.IsTank() && groupOne != crowdedGroup ? !groupOne : groupOne;
    }

    private static int LpduAdjustOrder(PartyRole role) => role switch
    {
        PartyRole.MainTank or PartyRole.OffTank => 0,
        PartyRole.MeleeDpsA or PartyRole.MeleeDpsB => 1,
        PartyRole.PhysRangedDps or PartyRole.CasterDps => 2,
        _ => 3,
    };

    private bool StacksNorth(PartyRole role)
    {
        if (lpdu) return LpduStacksNorth(role);
        if (role == state.LongTether) return true;
        if (role == state.ShortTether) return false;
        var bothSupports = !state.LongTether.IsDps() && !state.ShortTether.IsDps();
        var bothDps = state.LongTether.IsDps() && state.ShortTether.IsDps();
        return role switch
        {
            PartyRole.MainTank => !bothDps,
            PartyRole.MeleeDpsA => bothSupports,
            _ => !role.IsDps(),
        };
    }

    private static Vector2 ConeBaitSpot(PartyRole role, ConeRadii radii) => Spot(Clocks[(int)role], radii.Bait[(int)role]);

    private Vector2 PairOrSpreadSpot(PartyRole role, bool pairs, ConeRadii radii)
        => Spot(Clocks[(int)role] + (DodgesClockwise(role, pairs) ? DodgeOctants : -DodgeOctants), radii.Resolve[(int)role]);

    private bool DodgesClockwise(PartyRole role, bool pairs) => role.IsDps() || role == PartyRole.ShieldHealer && !pairs && !lpdu;

    internal static Vector2 Spot(float octant, float radius)
    {
        var point = Point(octant, radius);
        return new Vector2(point.X, point.Z);
    }

    private static IAiMove ByRole(Func<PartyRole, Vector2?> at)
        => AiMove.Create(Enum.GetValues<PartyRole>().Select(at).ToArray()).NaturalOrder();
}
