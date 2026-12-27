using System;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game.Ai;
using AnoMech.Core.Game.Party;
using AnoMech.Core.SimObjects;
using static AnoMech.Scenarios.Fru.FruConstants;
using static AnoMech.Scenarios.Fru.P2LightRampant.FruP2LightRampantState;

namespace AnoMech.Scenarios.Fru.P2LightRampant;

public sealed class FruP2LightRampantAi(bool lpdu = false) : IScenarioAi<FruP2LightRampantState>
{
    public string Name => lpdu ? "EU" : "NA · Conga";
    public string Group => lpdu ? "EU" : "NA";

    private const float S = 1f / 2.358f;
    private const float LpduTowerDistance = 18.5f;
    private const float LpduWiderClock = 1.2f;
    private const float LpduDegreesPerPuddle = 36f;
    private static readonly float[] LpduPuddleDistances = [8f, 9f, 11f, 13f, 15f];

    private static readonly Vector3[] LpduBox =
        [new(4.4f, 0, -4.4f), new(0, 0, -4.4f), new(-4.4f, 0, -4.4f), new(-4.4f, 0, 4.4f), new(0, 0, 4.4f), new(4.4f, 0, 4.4f)];

    private FruP2LightRampantState state = null!;
    private SimWorld world = null!;

    public void Run(FruP2LightRampantState stateParam, SimWorld worldParam)
    {
        state = stateParam;
        world = worldParam;
        var ai = new AiManager(world);
        foreach (var role in Enum.GetValues<PartyRole>())
        {
            var conga = Conga(role);
            ai.Move(conga.LeavesTheMiddleAt, () => Only(role, conga.Spot));
        }
        if (lpdu) BoxUpThenTakeTowers(ai);
        else LineUpThenTakeTowers(ai);
        for (var wave = 0; wave < HammerWaves - 1; wave++)
        {
            var dropped = wave + 1;
            ai.Move(HammerSnapshotAt(wave) + 0.05f, () => ByRole(role => state.BaitsHammer(role) ? HammerSpot(role, dropped) : null), jitter: 0f,
                arrivalTime: HammerSnapshotAt(wave + 1));
        }
        ai.Move(HammerSnapshotAt(HammerWaves - 1) + 0.05f, () => ByRole(role => state.BaitsHammer(role) ? Intermediate(role) : null),
            arrivalTime: PowerfulLightAt);
        if (!lpdu) ai.Move(19.1f, () => ByRole(role => state.BaitsHammer(role) ? null : GroupSpot(role)), arrivalTime: 23.3f);
        ai.Move(lpdu ? 19.1f : 23.3f, () => ByRole(role => state.BaitsHammer(role) ? null : Intermediate(role)), arrivalTime: PowerfulLightAt);
        ai.Move(PowerfulLightAt + 0.05f, () => ByRole(role => OrbSafeSpot(role, first: true)), jitter: 0f, arrivalTime: 27.1f);
        ai.Move(27.2f, () => ByRole(role => OrbSafeSpot(role, first: false)), jitter: 0f, arrivalTime: 30.1f);
        ai.Move(30.15f, () => ByRole(role => Stacks(role) == 2 ? Vector3.Zero : MiddleWait(role)), arrivalTime: 33.8f);
        ai.Move(33.85f, () => ByRole(BanishSpot), arrivalTime: 37.1f);
        ai.Move(37.15f, () => ByRole(ClockSpot), arrivalTime: 45.9f);
    }

    private void LineUpThenTakeTowers(AiManager ai)
    {
        ai.Move(9.75f, () => ByRole(role => state.BaitsHammer(role) ? Lineup(role) : null), arrivalTime: HammerSnapshotAt(0));
        ai.Move(10.75f, () => ByRole(role => state.BaitsHammer(role) ? null : Lineup(role)), arrivalTime: 12.3f);
        ai.Move(12.3f, () => ByRole(role => state.BaitsHammer(role) ? null : Tower(state.Index(role))), jitter: 0f, arrivalTime: CursesAt);
    }

    private void BoxUpThenTakeTowers(AiManager ai)
    {
        ai.Move(9.75f, () => ByRole(role => state.BaitsHammer(role) ? LpduHammerSpot(role, 0) : null), arrivalTime: HammerSnapshotAt(0));
        ai.Move(9.75f, () => ByRole(role => state.BaitsHammer(role) ? null : LpduBox[state.Index(role)]), arrivalTime: 11.5f);
        ai.Move(11.7f, () => ByRole(role => state.BaitsHammer(role) ? null : EdgeOfTower(role)), jitter: 0f, arrivalTime: 15.8f);
    }

    private Vector3 EdgeOfTower(PartyRole role) => Vector3.Normalize(Tower(state.Index(role))) * LpduTowerDistance;

    private Vector3 LpduHammerSpot(PartyRole role, int dropped)
    {
        var (sin, cos) = MathF.SinCos(((BaitsFromTheNorth(role) ? 0 : 180) + LpduDegreesPerPuddle * dropped) * MathF.PI / 180f);
        return new Vector3(sin, 0, -cos) * LpduPuddleDistances[dropped];
    }

    private bool BaitsFromTheNorth(PartyRole role)
    {
        var other = state.HammerBaiters.First(r => r != role);
        return role.IsDps() == other.IsDps() ? LeftToRight(role) < LeftToRight(other) : !role.IsDps();
    }

    private static int LeftToRight(PartyRole role) => role switch
    {
        PartyRole.RegenHealer or PartyRole.PhysRangedDps => 0,
        PartyRole.ShieldHealer or PartyRole.CasterDps => 1,
        PartyRole.MainTank or PartyRole.MeleeDpsA => 2,
        _ => 3,
    };

    private bool NorthParty(PartyRole role) => lpdu && state.BaitsHammer(role) ? !BaitsFromTheNorth(role) : state.NorthGroup(role);

    private static float HammerSnapshotAt(int wave) => HammerAt(wave) - FruHolyPuddles.SnapshotBeforeHit;

    private int Stacks(PartyRole role) => world.Party.Get(role)?.FindStatus(StatusId.Lightsteeped)?.Stacks ?? 0;

    private static Vector3 FromSim(float north, float east) => new(east * S, 0, -north * S);

    private static (Vector3 Spot, float LeavesTheMiddleAt) Conga(PartyRole role) => role switch
    {
        PartyRole.RegenHealer => (new(-6.6f, 0, -4.2f), 1f),
        PartyRole.ShieldHealer => (new(-2.6f, 0, -7.2f), 0.8f),
        PartyRole.MainTank => (new(2.7f, 0, -7.15f), 0.6f),
        PartyRole.OffTank => (new(6.35f, 0, -4f), 0.75f),
        PartyRole.PhysRangedDps => (new(-7.1f, 0, 4.3f), 1f),
        PartyRole.CasterDps => (new(-3f, 0, 7.45f), 1.35f),
        PartyRole.MeleeDpsA => (new(2.45f, 0, 7.45f), 1.1f),
        _ => (new(6.45f, 0, 4.4f), 1.35f),
    };

    private static IAiMove Only(PartyRole role, Vector3 spot) => ByRole(r => r == role ? spot : null);

    private Vector3? Lineup(PartyRole role) => state.Index(role) switch
    {
        0 => FromSim(7, 13.7f),
        1 => FromSim(16.1f, 0),
        2 => FromSim(7, -13.7f),
        3 => FromSim(-7, -13.7f),
        4 => FromSim(-16.1f, 0),
        5 => FromSim(-7, 13.7f),
        6 => FromSim(0, -45),
        _ => FromSim(0, 45),
    };

    private Vector3? HammerSpot(PartyRole role, int dropped)
    {
        if (lpdu) return LpduHammerSpot(role, dropped);
        var spot = dropped switch
        {
            1 => FromSim(0, -30),
            2 => FromSim(0, -15),
            3 => FromSim(15, -15),
            _ => FromSim(30, -15),
        };
        return state.Index(role) == 6 ? spot : -spot;
    }

    private Vector3? GroupSpot(PartyRole role) => FromSim(state.NorthGroup(role) ? 45 : -45, 0);

    private Vector3? Intermediate(PartyRole role) => FromSim(43, 10.8f) * (NorthParty(role) ? 1 : -1);

    private Vector3? OrbSafeSpot(PartyRole role, bool first)
    {
        var wideNorth = first == state.NorthOrbsFirst;
        return NorthParty(role)
            ? FromSim(wideNorth ? 36.2f : 42, wideNorth ? 26.6f : 16.7f)
            : FromSim(wideNorth ? -42 : -36.2f, wideNorth ? -16.7f : -26.6f);
    }

    private Vector3 MiddleWait(PartyRole role) => NorthParty(role)
        ? state.NorthOrbsFirst ? FromSim(16.1f, 0) : FromSim(7, 12)
        : state.NorthOrbsFirst ? FromSim(-7, -12) : FromSim(-16.1f, 0);

    private Vector3? BanishSpot(PartyRole role) => state.Pairs && (int)role < 4
        ? ClockSpot(role switch
        {
            PartyRole.MainTank => PartyRole.PhysRangedDps,
            PartyRole.OffTank => PartyRole.CasterDps,
            PartyRole.RegenHealer => PartyRole.MeleeDpsA,
            _ => PartyRole.MeleeDpsB,
        })
        : ClockSpot(role);

    private Vector3? ClockSpot(PartyRole role) => NaClockSpot(role) * (lpdu ? LpduWiderClock : 1f);

    private static Vector3? NaClockSpot(PartyRole role) => role switch
    {
        PartyRole.MainTank => FromSim(18, 0),
        PartyRole.OffTank => FromSim(0, 18),
        PartyRole.RegenHealer => FromSim(0, -18),
        PartyRole.ShieldHealer => FromSim(-18, 0),
        PartyRole.MeleeDpsA => FromSim(-12, -12),
        PartyRole.MeleeDpsB => FromSim(-12, 12),
        PartyRole.PhysRangedDps => FromSim(12, -12),
        _ => FromSim(12, 12),
    };

    private static IAiMove ByRole(Func<PartyRole, Vector3?> at)
        => AiMove.Create(Enum.GetValues<PartyRole>().Select(role => at(role) is { } p ? new Vector2(p.X, p.Z) : (Vector2?)null).ToArray()).NaturalOrder();
}
