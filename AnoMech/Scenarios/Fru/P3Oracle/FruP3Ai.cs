using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Ai;
using AnoMech.Core.Game.Party;
using AnoMech.Core.SimObjects;
using AnoMech.Scenarios.Fru.P3Apocalypse;
using AnoMech.Scenarios.Fru.P3UltimateRelativity;
using static AnoMech.Core.Game.Party.PartyRole;
using static AnoMech.Scenarios.Fru.FruConstants;

namespace AnoMech.Scenarios.Fru.P3Oracle;

public sealed class FruP3Ai(string name, string group, IScenarioAi<FruP3UltimateRelativityState> relativity, IScenarioAi<FruP3ApocalypseState> apocalypse, bool tanksShareBlackHalo = false)
    : IScenarioAi<FruP3State>
{
    public static FruP3Ai Na() => new("NA · Priority", "NA", new FruP3UltimateRelativityAi(), new FruP3ApocalypseAi());
    public static FruP3Ai Jp() => new("JP · Mana", "JP", new FruP3UltimateRelativityJpAi(), new FruP3ApocalypseJpAi(), tanksShareBlackHalo: true);
    public static FruP3Ai Lpdu() => new("EU", "EU", new FruP3UltimateRelativityAi(lpdu: true), new FruP3ApocalypseJpAi(lpdu: true), tanksShareBlackHalo: true);

    public string Name => name;
    public string Group => group;
    public IReadOnlyList<IScenarioAi> Parts => [relativity, apocalypse];

    private static readonly Dictionary<PartyRole, Vector2> ArrivalSpots = new()
    {
        [MainTank] = new(-0.1f, 10.1f),
        [OffTank] = new(-0.1f, 6.9f),
        [RegenHealer] = new(1f, 5.4f),
        [ShieldHealer] = new(0, 4.6f),
        [MeleeDpsA] = new(-2.4f, 11.2f),
        [MeleeDpsB] = new(2.6f, 8.2f),
        [PhysRangedDps] = new(-0.1f, 6.1f),
        [CasterDps] = new(0, 6.2f),
    };

    private static readonly Dictionary<PartyRole, Vector2> BlackHaloSpots = new()
    {
        [MainTank] = new(-0.3f, -8.2f),
        [OffTank] = new(-1.6f, 4.9f),
        [RegenHealer] = new(0, 4.8f),
        [ShieldHealer] = new(-0.4f, 5.6f),
        [MeleeDpsA] = new(3.9f, 5f),
        [MeleeDpsB] = new(0.5f, 6.1f),
        [PhysRangedDps] = new(0.1f, 5.7f),
        [CasterDps] = new(0.7f, 4.5f),
    };

    private static readonly Vector2 BesideTheMainTank = new(0.6f, -7.6f);

    private static readonly Dictionary<PartyRole, Vector2> TowardCenterAndSideOfTheOracle = new()
    {
        [MainTank] = new(7.2f, 1.5f),
        [OffTank] = new(6f, 0.9f),
        [RegenHealer] = new(8.2f, 1.5f),
        [ShieldHealer] = new(8.2f, 1f),
        [MeleeDpsA] = new(5.2f, -1.6f),
        [MeleeDpsB] = new(2.2f, -4f),
        [PhysRangedDps] = new(6.7f, -2.7f),
        [CasterDps] = new(6.4f, -3.6f),
    };

    private static readonly Dictionary<PartyRole, Vector2> CenterSpots = new()
    {
        [MainTank] = new(0, -2.6f),
        [OffTank] = new(0, 2f),
        [RegenHealer] = new(0, 0.1f),
        [ShieldHealer] = new(0, 0),
        [MeleeDpsA] = new(-0.4f, 1.6f),
        [MeleeDpsB] = new(0.2f, 1.6f),
        [PhysRangedDps] = new(0, 0),
        [CasterDps] = new(-0.1f, 0.8f),
    };

    public void Run(FruP3State state, SimWorld world)
    {
        var ai = new AiManager(world);
        ai.Move(0.5f, () => ByRole(role => ArrivalSpots[role]));
        world.Events.Add(Judging.None, FruP3UltimateRelativity.PhaseStart, () => relativity.Run(state.UltimateRelativity, world));
        ai.Move(75.4f, () => ByRole(role => role == MainTank ? BlackHaloSpots[role] : SharesBlackHalo(role) ? BesideTheMainTank : null));
        ai.Move(76f, () => ByRole(role => role == MainTank || SharesBlackHalo(role) ? null : BlackHaloSpots[role]));
        world.Events.Add(Judging.None, FruP3Apocalypse.PhaseStart, () => apocalypse.Run(state.Apocalypse, world));
        ai.Move(144.9f, () => ByRole(role => BesideTheOracle(world, TowardCenterAndSideOfTheOracle[role])));
        ai.Move(164.5f, () => ByRole(role => CenterSpots[role]));
    }

    private bool SharesBlackHalo(PartyRole role) => tanksShareBlackHalo && role == OffTank;

    private static Vector2 BesideTheOracle(SimWorld world, Vector2 spot)
    {
        var oracle = world.Children.OfType<SimEnemy>().FirstOrDefault(e => e.BNpcBaseId == BNpcBaseId.OracleP3)?.Position ?? Vector3.Zero;
        var at = new Vector2(oracle.X, oracle.Z);
        var inward = at.LengthSquared() > 0.01f ? Vector2.Normalize(-at) : Vector2.UnitY;
        return at + inward * spot.X + new Vector2(-inward.Y, inward.X) * spot.Y;
    }

    private static IAiMove ByRole(Func<PartyRole, Vector2?> at)
        => AiMove.Create(Enum.GetValues<PartyRole>().Select(at).ToArray()).NaturalOrder();
}
