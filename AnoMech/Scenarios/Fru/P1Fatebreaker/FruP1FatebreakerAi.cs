using System;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game.Ai;
using AnoMech.Core.Game.Party;
using AnoMech.Core.SimObjects;
using static AnoMech.Scenarios.Fru.P1Fatebreaker.FruP1FatebreakerState;

namespace AnoMech.Scenarios.Fru.P1Fatebreaker;

public sealed class FruP1FatebreakerAi(FruP1Parts parts, float startsAt) : IScenarioAi<FruP1FatebreakerState>
{
    public string Name => "NA · Clock Spots";
    public string Group => "NA";

    private const float DodgeOctants = 0.5f;
    private const float TightJitter = 0.15f;
    private const float LaneJitter = 0.1f;
    private const float LaneOffset = 5.4f;
    private const float CallInRadius = 8f;
    private const float StackRadius = 13.5f;
    private const float InnerSpreadRadius = 13f;
    private const float OuterSpreadRadius = 19.4f;
    private const float FlankSpreadOctants = 17.3f / 45f;

    private static readonly int[] Clocks = [0, 2, 6, 4, 5, 3, 7, 1];
    private static readonly int[] WallClocks = [0, 1, 6, 4, 5, 3, 7, 2];

    private sealed record ConeRadii(float[] Bait, float[] Resolve);

    private static readonly ConeRadii OpenerPairs = new([6.8f, 5.5f, 7f, 8.5f, 6.4f, 6.8f, 8.2f, 6.4f], [7.2f, 5.9f, 7.2f, 7.5f, 6.6f, 7.3f, 7.8f, 7.1f]);
    private static readonly ConeRadii OpenerSpread = new([6f, 5.5f, 14.5f, 13.3f, 6.3f, 6.7f, 13.6f, 11.4f], [6f, 5.9f, 17.4f, 13.5f, 6.4f, 7f, 15f, 16.3f]);

    private static readonly ConeRadii ImagePairs = new([10.2f, 10f, 7.1f, 4.5f, 7.5f, 8.8f, 10f, 10f], [10.3f, 9.6f, 7.9f, 7.8f, 7.5f, 9f, 9.7f, 9.8f]);
    private static readonly ConeRadii ImageSpread = new([6.4f, 10f, 8.3f, 5.1f, 7.4f, 8.8f, 13.1f, 12.9f], [6.3f, 7.2f, 17f, 12.1f, 6.3f, 7.1f, 15.9f, 16.5f]);

    private static readonly Vector2[] BusterSpots =
        [new(0, -6.9f), new(5.5f, 0), new(-8.9f, 0), new(0, 5.7f), new(-4.3f, 4.3f), new(4.8f, 4.6f), new(-13.2f, -13.2f), new(7.3f, -1.5f)];

    private static readonly Vector2[] WallSpots =
        [new(1f, -18.8f), new(13.2f, -13.5f), new(-16f, 0), new(0, 16.1f), new(-13.1f, 13.1f), new(13.2f, 13.1f), new(-13.5f, -13.5f), new(16.1f, 0)];

    private static readonly Vector2[] PartySpots =
        [new(0, -5.1f), new(1.2f, -6.2f), new(-1.4f, 4.8f), new(0.2f, 5.5f), new(-0.2f, 5.2f), new(0.6f, 4.8f), new(0, 5.6f), new(1.2f, 5.4f)];

    private FruP1FatebreakerState state = null!;

    public void Run(FruP1FatebreakerState stateParam, SimWorld world)
    {
        state = stateParam;
        var ai = new AiManager(world, startsAt);
        if (parts.HasFlag(FruP1Parts.Opener)) Opener(ai);
        if (parts.HasFlag(FruP1Parts.UtopianSky)) UtopianSky(ai);
        if (parts.HasFlag(FruP1Parts.ImageCyclonicBreak)) ImageCyclonicBreak(ai);
        if (parts.HasFlag(FruP1Parts.TurnOfTheHeavens)) TurnOfTheHeavens(ai);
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
        ai.Move(60.35f, () => ByRole(role => new Vector2(0, NorthForLines(role) ? -14.5f : 14.5f)));
        ai.Move(62.6f, () => ByRole(role => TowardSafeSide(3f, NorthForLines(role) ? -13.5f : 13.5f)));
        ai.Move(64.3f, () => ByRole(role => TowardSafeSide(7f, StackLane(role))), jitter: TightJitter);
        ai.Move(68.45f, () => ByRole(role => TowardSafeSide(3f, StackLane(role))), jitter: LaneJitter);
        ai.Move(72.4f, () => ByRole(role => TowardSafeSide(11f, StackLane(role))), jitter: LaneJitter);
        ai.Move(77.3f, () => ByRole(role => PartySpots[(int)role]));
    }

    private ConeRadii OpenerRadii => state.OpenerPairs ? OpenerPairs : OpenerSpread;

    private ConeRadii ImageRadii => state.ImagePairs ? ImagePairs : ImageSpread;

    private bool HasRaisedImage(PartyRole role) => state.RaisedImages.Contains(WallClocks[(int)role]);

    private bool IsOppositeRaisedImage(PartyRole role) => state.RaisedImages.Contains((WallClocks[(int)role] + 4) % 8);

    private static Vector2? CallInSpot(PartyRole role) => Spot(WallClocks[(int)role], CallInRadius);

    private static bool GroupOne(PartyRole role) => ((int)role & 1) == 0;

    private int GroupOneSafeOctant => state.SafeLine == 0 ? 0 : state.SafeLine + 4;

    private int SafeOctant(PartyRole role) => (GroupOneSafeOctant + (GroupOne(role) ? 0 : 4)) % 8;

    private Vector2? StackSpot(PartyRole role) => Spot(SafeOctant(role), StackRadius);

    private Vector2? SpreadSpot(PartyRole role) => role switch
    {
        PartyRole.MainTank or PartyRole.OffTank => Spot(SafeOctant(role), InnerSpreadRadius),
        PartyRole.RegenHealer or PartyRole.ShieldHealer => Spot(SafeOctant(role), OuterSpreadRadius),
        PartyRole.MeleeDpsA or PartyRole.CasterDps => Spot(SafeOctant(role) + FlankSpreadOctants, OuterSpreadRadius),
        _ => Spot(SafeOctant(role) - FlankSpreadOctants, OuterSpreadRadius),
    };

    private static bool NorthForLines(PartyRole role)
        => role is PartyRole.MainTank or PartyRole.OffTank or PartyRole.PhysRangedDps or PartyRole.CasterDps;

    private Vector2 TowardSafeSide(float distance, float z) => new(state.LargeCirclesEast ? -distance : distance, z);

    private float StackLane(PartyRole role) => StacksNorth(role) ? -LaneOffset : LaneOffset;

    private bool StacksNorth(PartyRole role)
    {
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

    private static Vector2 PairOrSpreadSpot(PartyRole role, bool pairs, ConeRadii radii)
        => Spot(Clocks[(int)role] + (DodgesClockwise(role, pairs) ? DodgeOctants : -DodgeOctants), radii.Resolve[(int)role]);

    private static bool DodgesClockwise(PartyRole role, bool pairs) => role.IsDps() || role == PartyRole.ShieldHealer && !pairs;

    private static Vector2 Spot(float octant, float radius)
    {
        var point = Point(octant, radius);
        return new Vector2(point.X, point.Z);
    }

    private static IAiMove ByRole(Func<PartyRole, Vector2?> at)
        => AiMove.Create(Enum.GetValues<PartyRole>().Select(at).ToArray()).NaturalOrder();
}
