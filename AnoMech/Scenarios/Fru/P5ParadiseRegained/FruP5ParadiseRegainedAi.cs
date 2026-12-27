using System;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game.Ai;
using AnoMech.Core.Game.Party;
using AnoMech.Core.SimObjects;
using static AnoMech.Scenarios.Fru.P5ParadiseRegained.FruP5ParadiseRegainedState;

namespace AnoMech.Scenarios.Fru.P5ParadiseRegained;

public sealed class FruP5ParadiseRegainedAi(bool lpdu = false) : IFruP5ParadiseRegainedAi
{
    public string Name => lpdu ? "EU" : "H first / M1-R1 NW / M2-R2 NE; lines T-M-R-H";
    public string Group => lpdu ? "EU" : "NA";

    private FruP5ParadiseRegainedState state = null!;

    public void Run(FruP5ParadiseRegainedState stateParam, SimWorld world)
    {
        var ai = new AiManager(world);
        Towers(stateParam, ai);
        FruP5PolarizingStrikesAi.Run(ai, castAt: 30.35f, prepositionAt: 25.5f);
    }

    public void Towers(FruP5ParadiseRegainedState stateParam, AiManager ai)
    {
        state = stateParam;
        ai.Move(2f, () => ByRole(StackUnderFirstTower), jitter: 0f, arrivalTime: 8.3f);
        ai.Move(10f, () => ByRole(role => state.Rotate(lpdu ? LpduFirstWingSpot(role) : FirstWingSpot(role))), jitter: 0f, arrivalTime: TowerHitAt(0));
        ai.Move(16.5f, () => ByRole(role => state.Rotate(lpdu ? LpduSecondWingSpot(role) : SecondWingSpot(role))), jitter: 0f, arrivalTime: TowerHitAt(1));
    }

    private Vector3? StackUnderFirstTower(PartyRole role) => state.Rotate(new Vector3(((int)role - 3.5f) * 0.35f, 0f, 7f));

    private Vector3 FirstWingSpot(PartyRole role) => role switch
    {
        PartyRole.MainTank => new(state.DarkFirst ? -6.0622f : 6.0622f, 0f, -3.5f),
        PartyRole.OffTank => state.DarkFirst ? new(0f, 0f, 1f) : new(10f, 0f, 10f),
        PartyRole.RegenHealer => new(-0.65f, 0f, 7f),
        PartyRole.ShieldHealer => new(0.65f, 0f, 7f),
        PartyRole.MeleeDpsA => new(-3.5f, 0f, 9.5f),
        PartyRole.PhysRangedDps => new(-3.8f, 0f, 9.7f),
        PartyRole.MeleeDpsB => new(3.5f, 0f, 9.5f),
        _ => new(3.8f, 0f, 9.7f),
    };

    private Vector3 SecondWingSpot(PartyRole role) => role switch
    {
        PartyRole.MainTank => new(0f, 0f, state.DarkFirst ? -14f : -1f),
        PartyRole.OffTank => new(state.DarkFirst ? -6.0622f : 6.0622f, 0f, 3.5f),
        PartyRole.RegenHealer => new(-0.65f, 0f, -7.5f),
        PartyRole.ShieldHealer => new(0.65f, 0f, -7.5f),
        PartyRole.MeleeDpsA => new(-5f, 0f, -4.5f),
        PartyRole.PhysRangedDps => new(-5.2f, 0f, -4.7f),
        PartyRole.MeleeDpsB => new(5f, 0f, -4.5f),
        _ => new(5.2f, 0f, -4.7f),
    };

    private Vector3 LpduFirstWingSpot(PartyRole role) => role switch
    {
        PartyRole.OffTank => state.DarkFirst ? new(0f, 0f, 1.5f) : new(8f, 0f, 8f),
        _ when role.IsDps() => (state.DarkFirst ? new Vector3(4.2f, 0f, 6.2f) : new Vector3(0f, 0f, 2.6f)) + new Vector3(((int)role - 5.5f) * 0.3f, 0f, 0f),
        _ => FirstWingSpot(role),
    };

    private Vector3 LpduSecondWingSpot(PartyRole role) => role switch
    {
        PartyRole.MainTank => new(0f, 0f, state.DarkFirst ? -10.5f : -1.5f),
        PartyRole.RegenHealer => new(-1f, 0f, state.DarkFirst ? -3.5f : -7.8f),
        PartyRole.ShieldHealer => new(1f, 0f, state.DarkFirst ? -3.5f : -7.8f),
        PartyRole.MeleeDpsA => new(-4.7f, 0f, -5.2f),
        PartyRole.PhysRangedDps => new(-5.7f, 0f, -5.2f),
        PartyRole.MeleeDpsB => new(4.7f, 0f, -5.2f),
        PartyRole.CasterDps => new(5.7f, 0f, -5.2f),
        _ => SecondWingSpot(role),
    };

    private static IAiMove ByRole(Func<PartyRole, Vector3?> at)
        => AiMove.Create(Enum.GetValues<PartyRole>().Select(role => at(role) is { } p ? new Vector2(p.X, p.Z) : (Vector2?)null).ToArray()).NaturalOrder();
}
