using System;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game.Ai;
using AnoMech.Core.Game.Party;
using AnoMech.Core.SimObjects;
using static AnoMech.Scenarios.Fru.FruConstants;
using static AnoMech.Scenarios.Fru.P4DarklitDragonsong.FruP4DarklitDragonsongState;

namespace AnoMech.Scenarios.Fru.P4DarklitDragonsong;

public sealed class FruP4DarklitDragonsongAi(bool playerBaitsSomberDance, bool lpdu = false) : IScenarioAi<FruP4DarklitDragonsongState>, IFruP4AkhMornStrat
{
    public string Name => playerBaitsSomberDance ? $"{Group} · you take Somber Dance" : Group;
    public string Group => lpdu ? "EU" : "NA";
    public FruP4AkhMornWay AkhMornWay => lpdu ? FruP4AkhMornWay.LightParties : FruP4AkhMornWay.SixTwo;

    private const float S = 1f / 2.358f;

    private static readonly PartyRole[] LpduWestToEast =
        [PartyRole.MainTank, PartyRole.OffTank, PartyRole.MeleeDpsA, PartyRole.MeleeDpsB, PartyRole.PhysRangedDps, PartyRole.CasterDps];

    private FruP4DarklitDragonsongState state = null!;
    private SimWorld world = null!;
    private PartyRole[] seats = [];
    private PartyRole[] swapped = [];
    private PartyRole somberTank;
    private bool baitEast;

    public void Run(FruP4DarklitDragonsongState stateParam, SimWorld worldParam)
    {
        state = stateParam;
        world = worldParam;
        seats = lpdu ? HealerNorthTheirChainsSouthFreeSupportsWest() : state.LineupOrder.ToArray();
        swapped = SwapFreeWaterToItsGroup();
        somberTank = ChooseSomberTank();
        var ai = new AiManager(world);
        ai.Move(2f, () => ByRole(role => lpdu ? BesideTheUsurper(role) : Middle(role)), arrivalTime: 6.6f);
        ai.Move(6.65f, () => ByRole(role => lpdu ? Middle(role) : OpeningSpread(role)), arrivalTime: 8.8f);
        ai.Move(14.5f, () => ByRole(role => lpdu ? LpduLineup(role) : Lineup(role)), arrivalTime: 24.2f);
        ai.Move(24.2f, () => ByRole(role => Bowtie(role, seats)), arrivalTime: 28.2f);
        ai.Move(28.2f, () => ByRole(role => Bowtie(role, swapped)), arrivalTime: TowersAt);
        ai.Move(33.1f, () => ByRole(SpiritTakerSpread), arrivalTime: 35.6f);
        ai.Move(35.65f, () => ByRole(WaterStack), arrivalTime: 40f);
        world.Events.Add(40.5f, BaitSomberDanceAwayFromOracle);
        ai.Move(40.6f, () => ByRole(role => role == somberTank ? FromSim(0, baitEast ? 43 : -43) : null), arrivalTime: 43.8f);
        ai.Move(42.4f, () => ByRole(role => role == somberTank ? null : DanceParty(role)), arrivalTime: 43.8f);
        ai.Move(45f, () => ByRole(role => role == somberTank ? JustPastOracleFromCenter() : null), jitter: 0f, arrivalTime: 47f);
        ai.Move(50.15f, () => ByRole(role => state.LightPartyAkhMorn ? FruP4AkhMorn.LightPartySpot(role) : state.SixTwoAkhMorn ? FruP4AkhMorn.SixTwoSpot(role) : AkhMorn(role)), arrivalTime: 57.7f);
    }

    private PartyRole[] SwapFreeWaterToItsGroup()
    {
        var after = seats.ToArray();
        var free = Array.IndexOf(after, state.FreeWater) - 4;
        if ((Array.IndexOf(after, state.TetherWater) < 2) == (free < 2))
            (after[4 + free], after[7 - free]) = (after[7 - free], after[4 + free]);
        return after;
    }

    private PartyRole[] HealerNorthTheirChainsSouthFreeSupportsWest()
    {
        var chained = state.LineupOrder.Take(4).ToArray();
        var free = state.LineupOrder.Skip(4).ToArray();
        var south = LpduWestToEast.Where(r => r == chained[2] || r == chained[3]).ToArray();
        var freeHealer = free.First(r => !r.IsTank() && !r.IsDps());
        var freeTank = free.First(r => r.IsTank());
        var freeDps = LpduWestToEast.Where(r => r.IsDps() && free.Contains(r)).ToArray();
        return [chained[0], chained[1], south[1], south[0], freeHealer, freeDps[1], freeDps[0], freeTank];
    }

    private PartyRole ChooseSomberTank()
    {
        var player = world.Party.PlayerRole;
        if (playerBaitsSomberDance && player.IsTank()) return player;
        return world.Party.Get(PartyRole.MainTank) is { } mainTank && world.Party.IsBotDriven(mainTank) ? PartyRole.MainTank : PartyRole.OffTank;
    }

    private Vector3 OraclePosition()
        => world.Children.OfType<SimEnemy>().FirstOrDefault(e => e.BNpcBaseId == BNpcBaseId.OracleP4)?.Position ?? Vector3.Zero;

    private Vector3 JustPastOracleFromCenter()
    {
        var oracle = OraclePosition();
        return oracle.LengthSquared() > 0.01f ? oracle + Vector3.Normalize(oracle) * 2f : oracle;
    }

    private void BaitSomberDanceAwayFromOracle()
    {
        var x = OraclePosition().X;
        baitEast = x < -4f * S || MathF.Abs(x) < 4f * S && state.EastWing;
    }

    private static Vector3 FromSim(float north, float east) => new(east * S, 0, -north * S);

    private static Vector3 Quadrant(int index, float north, float east)
        => FromSim(index % 4 < 2 ? north : -north, index % 4 is 1 or 2 ? east : -east);

    private int Index(PartyRole role) => Array.IndexOf(swapped, role);
    private bool North(PartyRole role) => Index(role) % 4 < 2;

    private static Vector3? Middle(PartyRole role) => FromSim((int)role % 2 * 0.3f, (int)role * 0.08f);

    // UNVERIFIED: the guide starts after Akh Rhai.
    private Vector3? BesideTheUsurper(PartyRole role) => (state.UsurperFromNorth ? -1f : 1f) * new Vector3(6.9f, 0, 6.9f) + Middle(role);

    private static Vector3? OpeningSpread(PartyRole role) => role switch
    {
        PartyRole.MainTank => FromSim(16.4f, 10.1f),
        PartyRole.OffTank => FromSim(10.1f, 16.4f),
        PartyRole.RegenHealer => FromSim(10.1f, -16.4f),
        PartyRole.ShieldHealer => FromSim(16.4f, -10.1f),
        PartyRole.MeleeDpsA => FromSim(-16.4f, 10.1f),
        PartyRole.MeleeDpsB => FromSim(-10.1f, 16.4f),
        PartyRole.PhysRangedDps => FromSim(-10.1f, -16.4f),
        _ => FromSim(-16.4f, -10.1f),
    };

    private static Vector3? Lineup(PartyRole role) => role switch
    {
        PartyRole.MainTank => FromSim(4.5f, 5),
        PartyRole.OffTank => FromSim(0.2f, 11.3f),
        PartyRole.RegenHealer => FromSim(0.2f, -11.3f),
        PartyRole.ShieldHealer => FromSim(4.5f, -5),
        PartyRole.MeleeDpsA => FromSim(-25.5f, 5),
        PartyRole.MeleeDpsB => FromSim(-21.2f, 11.3f),
        PartyRole.PhysRangedDps => FromSim(-21.2f, -11.3f),
        _ => FromSim(-25.5f, -5),
    };

    private static Vector3? LpduLineup(PartyRole role) => role switch
    {
        PartyRole.RegenHealer => new(-2f, 0, -3f),
        PartyRole.ShieldHealer => new(2f, 0, -3f),
        PartyRole.MainTank => new(-9f, 0, 2f),
        PartyRole.OffTank => new(-9f, 0, 5f),
        PartyRole.MeleeDpsA => new(-2.5f, 0, 14f),
        PartyRole.MeleeDpsB => new(5f, 0, 13f),
        PartyRole.PhysRangedDps => new(9f, 0, 9.5f),
        _ => new(10.5f, 0, 4f),
    };

    private static Vector3? Bowtie(PartyRole role, PartyRole[] order)
    {
        var index = Array.IndexOf(order, role);
        return index < 4 ? Quadrant(index, 19, 5.2f) : Quadrant(index, 6.7f, 14.6f);
    }

    private Vector3? SpiritTakerSpread(PartyRole role)
    {
        var index = Index(role);
        if (index < 4) return Quadrant(index, 19, 17.2f);
        if (lpdu) return FromSim(0, LpduSpiritTakerEast(role));
        var west = index is 4 or 7;
        return FromSim(0, west ? ((int)role < 4 ? -38 : -19) : ((int)role < 4 ? 19 : 0));
    }

    private float LpduSpiritTakerEast(PartyRole role)
    {
        if (role.IsTank()) return -19;
        if (!role.IsDps()) return -38;
        return role == LpduWestToEast.First(r => r.IsDps() && Index(r) >= 4) ? 0 : 19;
    }

    private Vector3 LpduWaterStack(PartyRole role)
    {
        var stack = North(role) ? new Vector3(7f, 0, -6f) : new Vector3(3f, 0, 10.5f);
        return state.EastWing ? stack with { X = -stack.X } : stack;
    }

    private Vector3? WaterStack(PartyRole role)
        => (lpdu ? LpduWaterStack(role) : FromSim(North(role) ? 17.3f : -17.3f, state.EastWing ? -15.5f : 15.5f)) + Middle(role)!.Value * 0.3f;

    private Vector3? DanceParty(PartyRole role) => FromSim(North(role) ? 15 : -15, 0) + Middle(role)!.Value * 0.3f;

    private static Vector3? AkhMorn(PartyRole role) => role == PartyRole.MainTank ? new Vector3(-9.3f, 0, 0) : Vector3.Zero;

    private static IAiMove ByRole(Func<PartyRole, Vector3?> at)
        => AiMove.Create(Enum.GetValues<PartyRole>().Select(role => at(role) is { } p ? new Vector2(p.X, p.Z) : (Vector2?)null).ToArray()).NaturalOrder();
}
