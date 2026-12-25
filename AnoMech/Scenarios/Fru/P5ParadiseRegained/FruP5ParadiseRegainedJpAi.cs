using System;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game.Ai;
using AnoMech.Core.Game.Party;
using AnoMech.Core.SimObjects;
using static AnoMech.Scenarios.Fru.P5ParadiseRegained.FruP5ParadiseRegainedState;

namespace AnoMech.Scenarios.Fru.P5ParadiseRegained;

public sealed class FruP5ParadiseRegainedJpAi : IFruP5ParadiseRegainedAi
{
    public string Name => "JP · Mana";
    public string Group => "JP";

    private const float MainTankNorth = 5.8f;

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
        ai.Move(10f, () => ByRole(role => state.Rotate(FirstWingSpot(role))), jitter: 0f, arrivalTime: TowerHitAt(0));
        ai.Move(16.5f, () => ByRole(role => state.Rotate(SecondWingSpot(role))), jitter: 0f, arrivalTime: TowerHitAt(1));
    }

    private Vector3? StackUnderFirstTower(PartyRole role) => state.Rotate(new Vector3(((int)role - 3.5f) * 0.35f, 0f, 7f));

    private float FirstCleavedSide => state.DarkFirst ? 1f : -1f;

    private Vector3 FirstWingSpot(PartyRole role) => role switch
    {
        PartyRole.MainTank => new(-FirstCleavedSide * 1.55f, 0f, -MainTankNorth),
        PartyRole.OffTank => state.DarkFirst ? new(0f, 0f, 1f) : new(10f, 0f, 10f),
        PartyRole.RegenHealer => new(-0.65f, 0f, 7f),
        PartyRole.ShieldHealer => new(0.65f, 0f, 7f),
        PartyRole.MeleeDpsA => new(-FirstCleavedSide * 7.2f, 0f, 2.4f),
        PartyRole.MeleeDpsB => new(-FirstCleavedSide * 7.8f, 0f, 2.9f),
        PartyRole.PhysRangedDps => new(-FirstCleavedSide * 7.3f, 0f, 3.1f),
        _ => new(-FirstCleavedSide * 7.7f, 0f, 2.3f),
    };

    private Vector3 SecondWingSpot(PartyRole role) => role switch
    {
        PartyRole.MainTank => new(0f, 0f, state.DarkFirst ? -14f : -1f),
        PartyRole.OffTank => new(state.DarkFirst ? -6.0622f : 6.0622f, 0f, 3.5f),
        PartyRole.RegenHealer => new(-0.65f, 0f, -7.5f),
        PartyRole.ShieldHealer => new(0.65f, 0f, -7.5f),
        PartyRole.MeleeDpsA => new(FirstCleavedSide * 5f, 0f, -4.5f),
        PartyRole.MeleeDpsB => new(FirstCleavedSide * 5.2f, 0f, -4.7f),
        PartyRole.PhysRangedDps => new(-FirstCleavedSide * 5f, 0f, -4.5f),
        _ => new(-FirstCleavedSide * 5.2f, 0f, -4.7f),
    };

    private static IAiMove ByRole(Func<PartyRole, Vector3?> at)
        => AiMove.Create(Enum.GetValues<PartyRole>().Select(role => at(role) is { } p ? new Vector2(p.X, p.Z) : (Vector2?)null).ToArray()).NaturalOrder();
}
