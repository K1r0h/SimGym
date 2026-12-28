using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Ai;
using AnoMech.Core.Game.Party;
using AnoMech.Core.SimObjects;
using AnoMech.Scenarios.Fru.P2DiamondDust;
using AnoMech.Scenarios.Fru.P2LightRampant;
using AnoMech.Scenarios.Fru.P2MirrorMirror;
using static AnoMech.Core.Game.Party.PartyRole;

namespace AnoMech.Scenarios.Fru.P2Usurper;

public sealed class FruP2Ai(string name, string group, IScenarioAi<FruP2DiamondDustState> diamondDust, IScenarioAi<FruP2MirrorMirrorState> mirrorMirror,
    IScenarioAi<FruP2LightRampantState> lightRampant, IScenarioAi<FruP2IntermissionState> intermission, bool mainTankPulls = false)
    : IScenarioAi<FruP2State>
{
    public static FruP2Ai Na() => new("NA · Partner Swap, Conga", "NA", new FruP2DiamondDustAi(), new FruP2MirrorMirrorAi(), new FruP2LightRampantAi(), new FruP2IntermissionAi());
    public static FruP2Ai Jp() => new("JP · Mana", "JP", new FruP2DiamondDustJpAi(), new FruP2MirrorMirrorAi(jp: true), new FruP2LightRampantJpAi(), new FruP2IntermissionAi(jp: true), mainTankPulls: true);
    public static FruP2Ai Lpdu() => new("EU", "EU", new FruP2DiamondDustJpAi(lpdu: true), new FruP2MirrorMirrorAi(lpdu: true), new FruP2LightRampantAi(lpdu: true), new FruP2IntermissionAi(lpdu: true));

    public string Name => name;
    public string Group => group;
    public IReadOnlyList<IScenarioAi> Parts => [diamondDust, mirrorMirror, lightRampant, intermission];
    public PartyRole Puller => mainTankPulls ? MainTank : OffTank;
    public IReadOnlyList<PartyRole>? ChainRing => (lightRampant as IFruP2LightRampantChainRing)?.ClockwiseRing;

    private const float TightJitter = 0.15f;

    private static readonly Dictionary<PartyRole, Vector2> PullSpots = new()
    {
        [MainTank] = new(0, -5.3f),
        [OffTank] = new(0.1f, -4.9f),
        [RegenHealer] = new(-7.3f, 0.1f),
        [ShieldHealer] = new(0, 6f),
        [MeleeDpsA] = new(-4.3f, 4.2f),
        [MeleeDpsB] = new(5.4f, 3.4f),
        [PhysRangedDps] = new(-5f, -5f),
        [CasterDps] = new(4.6f, -4.7f),
    };

    // UNVERIFIED: the JP clock spots; the guides only say which tank pulls.
    private static readonly Dictionary<PartyRole, Vector2> MainTankPullSpots = new(PullSpots)
    {
        [OffTank] = new(0, 6f),
        [ShieldHealer] = new(7.3f, 0.1f),
    };

    private static readonly Dictionary<PartyRole, Vector2> TanksAfterTheSlaps = new()
    {
        [MainTank] = new(0.1f, -1.5f),
        [OffTank] = new(3.2f, 0.1f),
    };

    private static readonly Dictionary<PartyRole, float> LineStackDistances = new()
    {
        [MainTank] = 6.5f,
        [OffTank] = 4.7f,
        [RegenHealer] = 8.1f,
        [ShieldHealer] = 7.5f,
        [MeleeDpsA] = 6.9f,
        [MeleeDpsB] = 6.6f,
        [PhysRangedDps] = 8f,
        [CasterDps] = 6.6f,
    };

    public void Run(FruP2State state, SimWorld world)
    {
        var ai = new AiManager(world);
        ai.Move(0.5f, () => ByRole(mainTankPulls ? MainTankPullSpots : PullSpots));
        ai.Move(18.6f, () => ByRole(TanksAfterTheSlaps));
        world.Events.Add(Judging.None, FruP2DiamondDust.PhaseStart, () => diamondDust.Run(state.DiamondDust, world));
        ai.Move(73f, () => LineStack(), jitter: TightJitter);
        ai.Move(FruP2Interludes.HallowedRayAt + 0.3f, () => AiMove.Single(MainTank, new(0, -5.1f)));
        world.Events.Add(Judging.None, FruP2MirrorMirror.PhaseStart, () => mirrorMirror.Run(state.MirrorMirror, world));
        world.Events.Add(Judging.None, FruP2LightRampant.PhaseStart, () => lightRampant.Run(state.LightRampant, world));
        world.Events.Add(Judging.None, FruP2AbsoluteZero.PhaseStart, () => intermission.Run(state.Intermission, world));
    }

    private static IAiMove LineStack()
        => AiMove.Create(Enum.GetValues<PartyRole>().Select(role => (Vector2?)new Vector2(0, LineStackDistances[role])).ToArray()).NaturalOrder();

    private static IAiMove ByRole(Dictionary<PartyRole, Vector2> spots)
        => AiMove.Create(Enum.GetValues<PartyRole>().Select(role => spots.TryGetValue(role, out var spot) ? spot : (Vector2?)null).ToArray()).NaturalOrder();
}
