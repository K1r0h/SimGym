using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game.Ai;
using AnoMech.Core.Game.Party;
using AnoMech.Core.SimObjects;
using static AnoMech.Core.Game.Party.PartyRole;
using static AnoMech.Scenarios.Fru.FruConstants;
using static AnoMech.Scenarios.Fru.P2MirrorMirror.FruP2MirrorMirror;
using static AnoMech.Scenarios.Fru.P2MirrorMirror.FruP2MirrorMirrorState;

namespace AnoMech.Scenarios.Fru.P2MirrorMirror;

public sealed class FruP2MirrorMirrorAi(bool lpdu = false, bool jp = false) : IScenarioAi<FruP2MirrorMirrorState>
{
    public string Name => lpdu ? "EU" : jp ? "JP · Mana" : "NA · Melee Far, Ranged Near";
    public string Group => lpdu ? "EU" : jp ? "JP" : "NA";

    private const float TightJitter = 0.15f;
    private const float BaitDistance = 2.6f;
    private const float OuterAngle = 74f;
    private const float InnerAngle = 37f;

    private static readonly Vector2 PullSpot = new(0, 15f);

    private static readonly Vector2 BossSpot = new(0, 8.4f);

    private static readonly Dictionary<PartyRole, Vector2> AroundBoss = new()
    {
        [MainTank] = new(1.4f, 2.6f),
        [OffTank] = new(-1.2f, 2.7f),
        [MeleeDpsA] = new(2.2f, 0.3f),
        [MeleeDpsB] = new(-1.9f, -0.3f),
    };

    private static readonly Dictionary<PartyRole, Vector2> JpAroundBoss = new()
    {
        [MainTank] = new(2.6f, 0),
        [OffTank] = new(-2.6f, 0),
        [MeleeDpsA] = new(1.3f, 2.2f),
        [MeleeDpsB] = new(-1.3f, 2.2f),
    };

    private static readonly Dictionary<PartyRole, Vector2> AtBlueMirror = new()
    {
        [RegenHealer] = FromMirror(-OuterAngle),
        [ShieldHealer] = FromMirror(OuterAngle),
        [PhysRangedDps] = FromMirror(-31f),
        [CasterDps] = FromMirror(36f),
    };

    private static readonly Dictionary<PartyRole, Vector2> PairSpots = new()
    {
        [MainTank] = new(-5.7f, -14.7f),
        [MeleeDpsA] = new(-5.2f, -14.6f),
        [OffTank] = new(6.2f, -14.3f),
        [MeleeDpsB] = new(6.5f, -14.6f),
        [RegenHealer] = new(-2.5f, -10.1f),
        [PhysRangedDps] = new(-2.4f, -9.5f),
        [ShieldHealer] = new(1.4f, -17.8f),
        [CasterDps] = new(0.4f, -17.9f),
    };

    private static readonly Dictionary<PartyRole, Vector2> SpreadSpots = new()
    {
        [MainTank] = new(-7f, -15.3f),
        [OffTank] = new(1.2f, -18.5f),
        [MeleeDpsA] = new(-3f, -5.8f),
        [MeleeDpsB] = new(6.6f, -11f),
        [RegenHealer] = new(-8f, -14f),
        [ShieldHealer] = new(8.4f, -10f),
        [CasterDps] = new(1.3f, -18f),
    };

    private static readonly Dictionary<PartyRole, Vector2> LpduAtBlueMirror = new()
    {
        [RegenHealer] = FromMirror(InnerAngle),
        [ShieldHealer] = FromMirror(-InnerAngle),
        [PhysRangedDps] = FromMirror(OuterAngle),
        [CasterDps] = FromMirror(-OuterAngle),
    };

    private static readonly Dictionary<PartyRole, Vector2> JpAtBlueMirror = new()
    {
        [RegenHealer] = FromMirror(OuterAngle),
        [ShieldHealer] = FromMirror(-OuterAngle),
        [PhysRangedDps] = FromMirror(InnerAngle),
        [CasterDps] = FromMirror(-InnerAngle),
    };

    // All given as (out between the two red mirrors, toward the melee's).
    private static readonly Dictionary<PartyRole, Vector2> LpduPairs = new()
    {
        [MainTank] = new(9.1f, 6.3f),
        [MeleeDpsB] = new(9.1f, 6.3f),
        [OffTank] = new(4.8f, 13.7f),
        [MeleeDpsA] = new(4.8f, 13.7f),
        [RegenHealer] = new(1.9f, -6.6f),
        [PhysRangedDps] = new(1.9f, -6.6f),
        [ShieldHealer] = new(14.8f, -2.8f),
        [CasterDps] = new(14.8f, -2.8f),
    };

    private static readonly Dictionary<PartyRole, Vector2> LpduSpreads = new()
    {
        [MainTank] = new(12.7f, 9.1f),
        [OffTank] = new(7.7f, 15.8f),
        [MeleeDpsA] = new(6.3f, 5.1f),
        [MeleeDpsB] = new(2f, 11.6f),
        [RegenHealer] = new(0.8f, -11f),
        [ShieldHealer] = new(4f, -2.7f),
        [PhysRangedDps] = new(7.2f, -17.8f),
        [CasterDps] = new(16.1f, -4.6f),
    };

    private static readonly Dictionary<PartyRole, Vector2> JpPairs = new()
    {
        [MainTank] = new(3.8f, 15.5f),
        [MeleeDpsA] = new(3.8f, 15.5f),
        [OffTank] = new(12.7f, 9.6f),
        [MeleeDpsB] = new(12.7f, 9.6f),
        [RegenHealer] = new(3.5f, -5.4f),
        [PhysRangedDps] = new(3.5f, -5.4f),
        [ShieldHealer] = new(13.7f, -4.6f),
        [CasterDps] = new(13.7f, -4.6f),
    };

    private static readonly Dictionary<PartyRole, Vector2> JpSpreads = new()
    {
        [MainTank] = new(6.3f, 16.2f),
        [OffTank] = new(14.2f, 11f),
        [MeleeDpsA] = new(1.4f, 9.2f),
        [MeleeDpsB] = new(8.9f, 3.8f),
        [RegenHealer] = new(3.7f, -5.2f),
        [ShieldHealer] = new(13.5f, -4.5f),
        [PhysRangedDps] = new(4.1f, -15.6f),
        [CasterDps] = new(13.4f, -12.1f),
    };

    private FruP2MirrorMirrorState state = null!;
    private SimWorld world = null!;

    public void Run(FruP2MirrorMirrorState stateParam, SimWorld worldParam)
    {
        state = stateParam;
        world = worldParam;
        var ai = new AiManager(world);
        ai.Move(11f, () => ByRole(role => role == MainTank ? TurnedTo(state.BlueOctant, PullSpot) : null), jitter: 0f);
        ai.Move(12f, () => ByRole(role => InMeleeGroup(role) ? null : InFrontOfBlue(role)), jitter: TightJitter, arrivalTime: 20.5f);
        ai.Move(12f, () => ByRole(role => InMeleeGroup(role) && role != MainTank ? TurnedTo(state.BlueOctant, BossSpot + AtTheBoss[role]) : null));
        ai.Move(16.3f, () => ByRole(role => InMeleeGroup(role) ? UnderTheBoss(role) : null), jitter: TightJitter);
        ai.Move(FirstBaitsAt + 0.1f, () => ByRole(SecondBaitSpot), jitter: TightJitter, arrivalTime: 31f);
        ai.Move(SecondBaitsAt + 1f, () => ByRole(role => lpdu || jp ? BanishSpotBetweenTheReds(role) : state.Pairs ? InFrontOfOwnMirror(role, PairSpots[role]) : SpreadSpot(role)), arrivalTime: 37.8f);
    }

    private static bool InMeleeGroup(PartyRole role) => role is MainTank or OffTank or MeleeDpsA or MeleeDpsB;

    private int MirrorAcrossFromBlue => state.RedOffsets.OrderBy(offset => Math.Abs(offset - 4)).ThenByDescending(offset => offset).First();

    private int OffsetOf(bool meleeGroup) => state.RedOffsets.Single(offset => offset == MirrorAcrossFromBlue == meleeGroup);

    private bool OtherGroupIsClockwise(PartyRole role)
        => (OffsetOf(!InMeleeGroup(role)) - OffsetOf(InMeleeGroup(role)) + 8) % 8 == 2;

    private Vector3 InFrontOfOwnMirror(PartyRole role, Vector2 spot) => TurnedTo((state.BlueOctant + OffsetOf(InMeleeGroup(role))) % 8, spot);

    private Vector3? InFrontOfBlue(PartyRole role) => TurnedTo(state.BlueOctant, (lpdu ? LpduAtBlueMirror : jp ? JpAtBlueMirror : AtBlueMirror)[role]);

    private Dictionary<PartyRole, Vector2> AtTheBoss => jp ? JpAroundBoss : AroundBoss;

    private Vector3? UnderTheBoss(PartyRole role) => BossPosition + TurnedTo(state.BlueOctant, AtTheBoss[role]);

    private Vector3 BossPosition
        => world.Children.OfType<SimEnemy>().FirstOrDefault(e => e.BNpcBaseId == BNpcBaseId.UsurperP2)?.Position ?? TurnedTo(state.BlueOctant, BossSpot);

    private float LpduSecondBaitAngle(PartyRole role)
    {
        var towardTheOthers = OtherGroupIsClockwise(role) ? 1 : -1;
        return role switch
        {
            MainTank => towardTheOthers * OuterAngle,
            OffTank => -towardTheOthers * OuterAngle,
            MeleeDpsA => 0f,
            MeleeDpsB => -towardTheOthers * InnerAngle,
            PhysRangedDps => OuterAngle,
            CasterDps => -OuterAngle,
            RegenHealer => OtherGroupIsClockwise(role) ? 0f : InnerAngle,
            _ => OtherGroupIsClockwise(role) ? -InnerAngle : 0f,
        };
    }

    private Vector3 BanishSpotBetweenTheReds(PartyRole role)
    {
        var melee = RedDirection(meleeGroup: true);
        var ranged = RedDirection(meleeGroup: false);
        var rangedClockwise = OtherGroupIsClockwise(MainTank);
        var seat = !rangedClockwise && (jp || !InMeleeGroup(role)) ? OtherSideOf(role) : role;
        var spot = (state.Pairs ? jp ? JpPairs : LpduPairs : jp ? JpSpreads : LpduSpreads)[seat];
        return spot.X * Vector3.Normalize(melee + ranged) + spot.Y * Vector3.Normalize(melee - ranged);
    }

    // UNVERIFIED: the guides only show the ranged red mirror clockwise of the melee's; the other way
    // round each side is taken to stay where it baited.
    private static PartyRole OtherSideOf(PartyRole role) => role switch
    {
        RegenHealer => ShieldHealer,
        ShieldHealer => RegenHealer,
        PhysRangedDps => CasterDps,
        CasterDps => PhysRangedDps,
        MainTank => OffTank,
        OffTank => MainTank,
        MeleeDpsA => MeleeDpsB,
        _ => MeleeDpsA,
    };

    private Vector3 RedDirection(bool meleeGroup) => TurnedTo((state.BlueOctant + OffsetOf(meleeGroup)) % 8, new(0, -1));

    private Vector3? SecondBaitSpot(PartyRole role)
    {
        if (lpdu) return InFrontOfOwnMirror(role, FromMirror(LpduSecondBaitAngle(role)));
        var clockwiseSide = InMeleeGroup(role) ? role is OffTank or MeleeDpsB : role is ShieldHealer or CasterDps != jp;
        var side = clockwiseSide ? 1 : -1;
        if (role is MainTank or OffTank or RegenHealer or ShieldHealer) return InFrontOfOwnMirror(role, FromMirror(side * OuterAngle));
        return InFrontOfOwnMirror(role, FromMirror(clockwiseSide == OtherGroupIsClockwise(role) ? 0f : side * InnerAngle));
    }

    private Vector3? SpreadSpot(PartyRole role) => InFrontOfOwnMirror(role, role == PhysRangedDps
        ? OtherGroupIsClockwise(role) ? new(-6.8f, 2.8f) : new(8.7f, 3.3f)
        : SpreadSpots[role]);

    private static Vector2 FromMirror(float degrees)
    {
        var (sin, cos) = MathF.SinCos(degrees * MathF.PI / 180f);
        return new(BaitDistance * sin, BaitDistance * cos - MirrorRadius);
    }

    private static IAiMove ByRole(Func<PartyRole, Vector3?> at)
        => AiMove.Create(Enum.GetValues<PartyRole>().Select(role => at(role) is { } p ? new Vector2(p.X, p.Z) : (Vector2?)null).ToArray()).NaturalOrder();
}
