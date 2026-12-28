using System;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game.Ai;
using AnoMech.Core.Game.Party;
using AnoMech.Core.SimObjects;
using static AnoMech.Core.Game.Party.PartyRole;
using static AnoMech.Scenarios.Fru.P1Fatebreaker.FruP1FatebreakerAi;
using static AnoMech.Scenarios.Fru.P1Fatebreaker.FruP1FatebreakerState;

namespace AnoMech.Scenarios.Fru.P1Fatebreaker;

// The Lirido strat of JP party finder, as the xivjp guide and the Lodestone macros have it: they give the
// directions and the priority, the distances are NA's and EU's.
// UNVERIFIED: the spots between the mechanics.
public sealed class FruP1FatebreakerJpAi(FruP1Parts parts, float startsAt) : IScenarioAi<FruP1FatebreakerState>
{
    public string Name => "JP · Mana";
    public string Group => "JP";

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
    private const float LineSpacing = 2.2f;
    private const float LineSouth = 5f;

    private static readonly int[] Clocks = [0, 4, 6, 2, 5, 3, 7, 1];
    private static readonly int[] WallClocks = [0, 1, 6, 2, 5, 3, 7, 4];

    // Straight north or south of where each comes from: H2 and R2 only just get across.
    private static readonly float[] LineX = [2f, -4f, -9f, 9f, -6f, 4f, -4f, 9f];

    private static readonly ConeRadii Spread = new([6f, 7f, 10.5f, 10.5f, 6.4f, 6.8f, 12.5f, 10.5f], [6f, 12.5f, 10.5f, 10.5f, 6.4f, 7f, 12.5f, 10.5f]);

    private static readonly Vector2[] BusterSpots =
        [new(0, -6.9f), new(0, 5.7f), new(-8.9f, 0), new(8.9f, 0), new(-4.3f, 4.3f), new(4.8f, 4.6f), new(-6.4f, -6.4f), new(6.4f, -6.4f)];

    private static readonly Vector2[] WallSpots =
        [new(1f, -18.8f), new(13.2f, -13.5f), new(-16f, 0), new(16.1f, 0), new(-13.1f, 13.1f), new(13.2f, 13.1f), new(-13.5f, -13.5f), new(0, 16.1f)];

    // West to east in the line and north to south everywhere else.
    private static readonly PartyRole[] Priority =
        [RegenHealer, ShieldHealer, MainTank, OffTank, MeleeDpsA, MeleeDpsB, PhysRangedDps, CasterDps];

    private static readonly PartyRole[] FixedSoakers = [RegenHealer, ShieldHealer, CasterDps];
    private static readonly PartyRole[] FillSoakers = [MeleeDpsA, MeleeDpsB, PhysRangedDps];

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
        ai.Move(41f, () => ByRole(role => state.UtopianStacks ? Spot(SafeOctant(role), StackRadius) : SpreadSpot(role)), jitter: TightJitter);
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
        ai.Move(60.35f, () => ByRole(role => new Vector2(LineX[(int)role], NorthForLines(role) ? -14.5f : 14.5f)), arrivalTime: 62.1f);
        ai.Move(62.6f, () => ByRole(role => TowardSafeSide(3f, NorthForLines(role) ? -13.5f : 13.5f)));
        ai.Move(64.3f, () => ByRole(role => TowardSafeSide(7f, StackLane(role))), jitter: TightJitter);
        ai.Move(68.45f, () => ByRole(role => TowardSafeSide(3f, StackLane(role))), jitter: LaneJitter);
        ai.Move(72.4f, () => ByRole(role => TowardSafeSide(11f, StackLane(role))), jitter: LaneJitter, strict: true);
        ai.Move(77.3f, () => ByRole(role => PartySpots[(int)role]));
    }

    private void FallOfFaith(AiManager ai)
    {
        ai.Move(84.5f, () => ByRole(role => LineSpot(role)), jitter: TightJitter);
        ai.Move(92f, () => ByRole(role => HoldsTether(role, 0) ? FaithSpot(-HolderDistance) : null), jitter: TightJitter);
        ai.Move(95.2f, () => ByRole(role => HoldsTether(role, 1) ? FaithSpot(HolderDistance) : null), jitter: TightJitter);
        ai.Move(97.7f, () => ByRole(role => HoldsTether(role, 2) ? FaithSpot(-BehindDistance) : null), jitter: TightJitter);
        ai.Move(100.2f, () => ByRole(role => HoldsTether(role, 3) ? FaithSpot(BehindDistance) : BaitSpot(role, west: true, round: 0) ?? BaitSpot(role, west: false, round: 1)), jitter: TightJitter);
        ai.Move(104.6f, () => ByRole(role => SwapHolders(role, first: 0, second: 2) ?? BaitSpot(role, west: true, round: 2)), jitter: TightJitter);
        ai.Move(107.6f, () => ByRole(role => SwapHolders(role, first: 1, second: 3) ?? BaitSpot(role, west: false, round: 3)), jitter: TightJitter);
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

    private ConeRadii OpenerRadii => state.OpenerPairs ? OpenerPairs : Spread;

    private ConeRadii ImageRadii => state.ImagePairs ? ImagePairs : Spread;

    private static Vector2 ConeBaitSpot(PartyRole role, ConeRadii radii) => Spot(Clocks[(int)role], radii.Bait[(int)role]);

    private static Vector2 PairOrSpreadSpot(PartyRole role, bool pairs, ConeRadii radii)
        => Spot(Clocks[(int)role] + (pairs && !role.IsDps() ? -DodgeOctants : DodgeOctants), radii.Resolve[(int)role]);

    private bool HasRaisedImage(PartyRole role) => state.RaisedImages.Contains(WallClocks[(int)role]);

    private bool IsOppositeRaisedImage(PartyRole role) => state.RaisedImages.Contains((WallClocks[(int)role] + 4) % 8);

    private static Vector2? CallInSpot(PartyRole role) => Spot(WallClocks[(int)role], CallInRadius);

    private static bool MainTankGroup(PartyRole role) => role is MainTank or RegenHealer or MeleeDpsA or PhysRangedDps;

    private int SafeOctantFromSouthwestToNorth => state.SafeLine == 0 ? 0 : state.SafeLine + 4;

    private int SafeOctant(PartyRole role) => (SafeOctantFromSouthwestToNorth + (MainTankGroup(role) ? 0 : 4)) % 8;

    private Vector2? SpreadSpot(PartyRole role) => role switch
    {
        RegenHealer or ShieldHealer => Spot(SafeOctant(role), InnerSpreadRadius),
        MainTank or OffTank => Spot(SafeOctant(role), OuterSpreadRadius),
        MeleeDpsA or MeleeDpsB => Spot(SafeOctant(role) + FlankSpreadOctants, OuterSpreadRadius),
        _ => Spot(SafeOctant(role) - FlankSpreadOctants, OuterSpreadRadius),
    };

    private Vector2 TowardSafeSide(float distance, float z) => new(state.LargeCirclesEast ? -distance : distance, z);

    // Tanks and healers north, DPS south, but the off tank and R1 come from the far side of the arena and
    // only get across once the line is gone.
    private static bool NorthForLines(PartyRole role) => role == PhysRangedDps || role != OffTank && !role.IsDps();

    private float StackLane(PartyRole role) => role.IsDps() == TradesSides(role) ? -LaneOffset : LaneOffset;

    // Both tethers in one half: the one nearer the other half by priority goes there, and the main tank or M1 comes back.
    private bool TradesSides(PartyRole role)
    {
        var dps = state.LongTether.IsDps();
        if (dps != state.ShortTether.IsDps()) return false;
        var tethered = Priority.Where(state.IsBound);
        return role == (dps ? MainTank : MeleeDpsA) || role == (dps ? tethered.First() : tethered.Last());
    }

    private static Vector2 LineSpot(PartyRole role) => new((Array.IndexOf(Priority, role) - 3.5f) * LineSpacing, LineSouth);

    private static Vector2 FaithSpot(float east, float south = 0f) => new(east, south);

    private bool HoldsTether(PartyRole role, int round) => state.FaithTethers[round].Role == role;

    private Vector2? SwapHolders(PartyRole role, int first, int second)
    {
        var side = first == 0 ? -1f : 1f;
        if (HoldsTether(role, first)) return FaithSpot(side * BehindDistance);
        return HoldsTether(role, second) ? FaithSpot(side * HolderDistance) : null;
    }

    private Vector2? BaitSpot(PartyRole role, bool west, int round)
    {
        var place = Array.IndexOf(Priority.Where(r => state.FaithTethers.All(t => t.Role != r)).ToArray(), role) - (west ? 0 : 2);
        if (place is not (0 or 1)) return null;
        var side = west ? -1f : 1f;
        return state.FaithTethers[round].Fire
            ? FaithSpot(side * BehindDistance)
            : FaithSpot(side * HolderDistance, place == 0 ? -BowShockSpread : BowShockSpread);
    }

    private float TowerSide => state.TowersEast ? 1f : -1f;

    private Vector2 BesideTheLine(PartyRole role, float distance) => role switch
    {
        MainTank => new(-TowerSide * distance, -TankLane),
        OffTank => new(-TowerSide * distance, TankLane),
        _ => new(TowerSide * distance, TowerSpot(role).Y),
    };

    private Vector2 BusterSpot(PartyRole role) => new(-TowerSide * BusterSpread, role == MainTank ? -BusterSpread : BusterSpread);

    private Vector2 TowerSpot(PartyRole role)
    {
        var spot = FruP1Towers.TowerSpot(TowerOf(role), state.TowersEast);
        return new(spot.X, spot.Z);
    }

    private int TowerOf(PartyRole role)
    {
        var place = Array.IndexOf(FixedSoakers, role);
        if (place >= 0) return place;
        return Enumerable.Range(0, FixedSoakers.Length).SelectMany(tower => Enumerable.Repeat(tower, state.TowerSoakers[tower] - 1))
            .ElementAt(Array.IndexOf(FillSoakers, role));
    }

    private static IAiMove ByRole(Func<PartyRole, Vector2?> at)
        => AiMove.Create(Enum.GetValues<PartyRole>().Select(at).ToArray()).NaturalOrder();
}
