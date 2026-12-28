using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game.Ai;
using AnoMech.Core.Game.Party;
using AnoMech.Core.SimObjects;
using static AnoMech.Core.Game.Party.PartyRole;
using static AnoMech.Scenarios.Fru.P2Usurper.FruP2IntermissionState;

namespace AnoMech.Scenarios.Fru.P2Usurper;

public sealed class FruP2IntermissionAi(bool lpdu = false, bool jp = false) : IScenarioAi<FruP2IntermissionState>
{
    public string Name => lpdu ? "EU" : jp ? "JP · Mana" : "NA · Tanks and Melee on Light";
    public string Group => lpdu ? "EU" : jp ? "JP" : "NA";

    private const float TightJitter = 0.15f;
    private const float StormSide = 4.2f;
    private const float StormDistance = 16f;
    private const float BaitDistance = 1.7f;
    private const float BaitDegrees = 20f;
    private const float VeilDistance = 7.1f;

    private static readonly PartyRole[] LightCrystals = [MainTank, OffTank, MeleeDpsB, MeleeDpsA];
    private static readonly PartyRole[] DarkCrystals = [CasterDps, ShieldHealer, RegenHealer, PhysRangedDps];
    private static readonly PartyRole[] JpLightCrystals = [MainTank, MeleeDpsB, OffTank, MeleeDpsA];
    private static readonly PartyRole[] JpDarkCrystals = [ShieldHealer, CasterDps, RegenHealer, PhysRangedDps];

    private static readonly Dictionary<PartyRole, Vector2> PushSpots = new()
    {
        [MainTank] = new(0.2f, -2.2f),
        [OffTank] = new(3.3f, 0),
        [RegenHealer] = new(-1.1f, 1.2f),
        [ShieldHealer] = new(0.7f, 0.7f),
        [MeleeDpsA] = new(-2.5f, 0),
        [MeleeDpsB] = new(0, 1.7f),
        [PhysRangedDps] = new(-1.5f, -1.4f),
        [CasterDps] = new(1.7f, -1.7f),
    };

    private static readonly Dictionary<PartyRole, Vector2> JpPushSpots = new()
    {
        [MainTank] = new(0.2f, -2.2f),
        [OffTank] = new(0, 1.7f),
        [RegenHealer] = new(-1.1f, 1.2f),
        [ShieldHealer] = new(1.7f, -1.7f),
        [MeleeDpsA] = new(-2.5f, 0),
        [MeleeDpsB] = new(3.3f, 0),
        [PhysRangedDps] = new(-1.5f, -1.4f),
        [CasterDps] = new(1.4f, 1.4f),
    };

    public void Run(FruP2IntermissionState state, SimWorld world)
    {
        var ai = new AiManager(world);
        ai.Move(1f, () => ByRole(role => (jp ? JpPushSpots : PushSpots)[role]), jitter: TightJitter);
        ai.Move(35.5f, () => ByRole(role => AtLight(role, clockwise: true) ?? AtDark(role, clockwise: jp)), jitter: TightJitter, arrivalTime: 45f);
        for (var round = 0; round < StormRounds - 1; round++)
        {
            var clockwise = round % 2 == 1;
            ai.Move(StormAt(round) + 0.12f, () => ByRole(role => AtLight(role, clockwise)), jitter: TightJitter, arrivalTime: StormAt(round) + 2.6f);
        }
        ai.Move(StormAt(StormRounds - 1) + 0.1f, () => ByRole(AtVeil));
        for (var round = 0; round < BlizzardRounds; round++)
        {
            var clockwise = round % 2 == 0 != jp;
            ai.Move(BlizzardAt(round) + 0.1f, () => ByRole(role => AtDark(role, clockwise)), jitter: TightJitter, arrivalTime: BlizzardAt(round) + 2.8f);
        }
        ai.Move(80.5f, () => ByRole(_ => new(0, 10f)));
    }

    private Vector2? AtLight(PartyRole role, bool clockwise)
        => Array.IndexOf(jp ? JpLightCrystals : LightCrystals, role) is >= 0 and var crystal ? Turned(crystal * 2, new(clockwise ? StormSide : -StormSide, -StormDistance)) : null;

    private Vector2? AtDark(PartyRole role, bool clockwise)
    {
        if (Array.IndexOf(jp ? JpDarkCrystals : DarkCrystals, role) is not (>= 0 and var crystal)) return null;
        var (sin, cos) = MathF.SinCos((clockwise ? BaitDegrees : -BaitDegrees) * MathF.PI / 180f);
        return Turned(crystal * 2 + 1, new(BaitDistance * sin, -DarkRadius - BaitDistance * cos));
    }

    private Vector2? AtVeil(PartyRole role)
        => Array.IndexOf(jp ? JpLightCrystals : LightCrystals, role) is >= 0 and var crystal ? Turned(crystal * 2, new(0, -VeilDistance)) : null;

    private static Vector2 Turned(int octant, Vector2 spot)
    {
        var (sin, cos) = MathF.SinCos(octant * MathF.PI / 4f);
        return new(spot.X * cos - spot.Y * sin, spot.X * sin + spot.Y * cos);
    }

    private static IAiMove ByRole(Func<PartyRole, Vector2?> at)
        => AiMove.Create(Enum.GetValues<PartyRole>().Select(at).ToArray()).NaturalOrder();
}
