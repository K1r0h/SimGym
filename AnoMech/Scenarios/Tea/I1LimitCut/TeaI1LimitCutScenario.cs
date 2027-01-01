using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Ai;
using AnoMech.Core.Game.Party;
using AnoMech.Core.SimObjects;
using AnoMech.Multiplayer;
using static AnoMech.Scenarios.Tea.TeaConstants;

namespace AnoMech.Scenarios.Tea.I1LimitCut;

// The intermission after Living Liquid's death, to Brute Justice and Cruise Chaser turning
// targetable. Scenario time 0 is the death.
public sealed class TeaI1LimitCutScenario : IMultiplayerReplayable
{
    // In a full pull phase 2 brings its own bosses, from J Kick on.
    public bool HandsOver { get; init; }

    public string Name => "Limit Cut";
    public IPhase Phase => TeaZone.I1;
    public bool SupportsMultiplayer => true;
    public IReadOnlyList<IScenarioAi> AiStrats => [new TeaI1LimitCutAi(), new TeaI1LimitCutPathAi(tuufless1211: true), new TeaI1LimitCutPathAi(tuufless1211: false)];
    public ScenarioSettings Settings => TeaSettings.Of(settingsWindow.Overrides);
    public bool HasPerPlayerSettings => true;
    public void DrawPerPlayerSettings() => settingsWindow.DrawPerPlayer();
    public object SettingsOverrides => settingsWindow.Overrides;
    public IReadOnlyList<string> SettingsConflicts => settingsWindow.Overrides.Validate().Problems;

    // The P1 track as far in as a typical Living Liquid kill.
    public float BgmSecondsAtStart => 111.8f;

    private readonly TeaI1LimitCutSettingsWindow settingsWindow = new();
    private SimWorld world = null!;
    private SimParty party = null!;
    private TeaI1LimitCutState state = null!;
    private SimEnemy? bruteJustice;

    public TeaI1LimitCutState? LastState { get; private set; }

    public void Run(SimWorld worldParam, int? selectedAi)
    {
        world = worldParam;
        party = world.Party;
        state = new TeaI1LimitCutState(world.Rng, party, settingsWindow.Overrides);
        LastState = state;
        var limitCut = new LimitCut(world, () => state.Objects.CruiseChaser, state.Numbers, TeaActions.SuperBlasstyCharge, DeadNumbersHitGoesTo);
        DiagnosticLog.Info($"[TeaI1LimitCut] Roll: first Hawk Blasters on axis {state.FirstBlasterAxis}, numbers "
                           + string.Join(" ", state.Numbers.Select((r, k) => $"{k + 1}={r}")) + ".");

        if (selectedAi is { } idx && idx < AiStrats.Count)
            ((IScenarioAi<TeaI1LimitCutState>)AiStrats[idx]).Run(state, world);

        world.Events.Add(0f, SpawnActors);
        world.Events.Add(1.11f, () => state.Objects.CruiseChaser?.BattleTalk(BattleTalkId.DesignationBlassty, 4000));

        limitCut.MarkNumbersAt(4.19f);

        HawkBlasterAt(BlastersAt[0], wave: 0);
        HawkBlasterAt(BlastersAt[1], wave: 1);
        HawkBlasterAt(BlastersAt[2], wave: 2);
        limitCut.WarpBehindAt(Pairs[0].Warp, number: 1);
        HawkBlasterAt(BlastersAt[3], wave: 3);
        limitCut.HitAt(Pairs[0].Slash, number: 1);
        HawkBlasterAt(BlastersAt[4], wave: 4);
        limitCut.HitAt(Pairs[0].Charge, number: 2);
        limitCut.WarpBehindAt(Pairs[1].Warp, number: 3);
        HawkBlasterAt(BlastersAt[5], wave: 5);
        limitCut.HitAt(Pairs[1].Slash, number: 3);
        HawkBlasterAt(BlastersAt[6], wave: 6);
        limitCut.HitAt(Pairs[1].Charge, number: 4);
        HawkBlasterAt(BlastersAt[7], wave: 7);
        limitCut.WarpBehindAt(Pairs[2].Warp, number: 5);
        limitCut.HitAt(Pairs[2].Slash, number: 5);
        HawkBlasterAt(BlastersAt[8], wave: 8);
        limitCut.HitAt(Pairs[2].Charge, number: 6);
        HawkBlasterAt(BlastersAt[9], wave: 9);
        limitCut.WarpBehindAt(Pairs[3].Warp, number: 7);
        limitCut.HitAt(Pairs[3].Slash, number: 7);
        limitCut.HitAt(Pairs[3].Charge, number: 8);

        limitCut.EndAt(31.09f);
        TeaI1Mitigation.Schedule(world, () => state.Objects.CruiseChaser, until: HandsOver ? 30.2f : float.PositiveInfinity);
        if (HandsOver)
        {
            world.Events.Add(32.2f, () =>
            {
                state.Objects.CruiseChaser?.Despawn();
                bruteJustice?.Despawn();
            });
            return;
        }
        world.Events.Add(32.14f, () =>
        {
            bruteJustice?.BattleTalk(BattleTalkId.BruteJusticeArrives, 4000);
            bruteJustice?.SetPosition(new Placement(new Vector3(-6f, 0f, 0f), 0f));
            state.Objects.CruiseChaser?.SetPosition(new Placement(new Vector3(4f, 0f, 0f), 0f));
        });
        world.Events.Add(32.26f, () =>
        {
            bruteJustice?.Cast(TeaActions.JKick);
            state.Objects.CruiseChaser?.PlayActionTimeline(ActionTimelineId.WarpEnd);
            world.Map.SetWeather(Weather.FairSkiesP2, transition: 1f);
            world.Map.AddEffect(0x00020004, 7);
        });
        world.Events.Add(35.29f, () =>
        {
            foreach (var boss in new[] { bruteJustice, state.Objects.CruiseChaser })
            {
                boss?.SetTargetable(true);
                boss?.SetVisibleInEnemyList(true);
            }
        });
    }

    // P2's music starts with J Kick.
    public void RunInstanceEvents(SimWorld instanceWorld)
    {
        if (!HandsOver) instanceWorld.Events.Add(32.26f, () => instanceWorld.SwitchBgm(Bgm.P2));
    }

    public MpMessage? BuildReplayStateMessage()
        => LastState is { } s ? new TeaI1LimitCutAiReplayStateMessage(s.Numbers.ToArray(), s.FirstBlasterAxis) : null;

    public object? StartReplay(MpMessage message, int aiIndex, PartyRole myRole, SimWorld replayWorld)
    {
        if (message is not TeaI1LimitCutAiReplayStateMessage msg || aiIndex < 0 || aiIndex >= AiStrats.Count) return null;
        if (TeaI1LimitCutState.FromNetworkReplay(msg.Numbers, msg.FirstBlasterAxis) is not { } shadowState) return null;
        ((IScenarioAi<TeaI1LimitCutState>)AiStrats[aiIndex]).Run(shadowState, replayWorld);
        return shadowState;
    }

    // Cruise Chaser may not be replicated yet when StartReplay runs.
    public void RefreshLiveHandles(object shadowStateObj, IReadOnlyDictionary<int, SimEnemy> peerEnemies)
    {
        if (shadowStateObj is not TeaI1LimitCutState shadow) return;
        shadow.Objects.CruiseChaser ??= peerEnemies.Values.FirstOrDefault(e => e.BNpcBaseId == BNpcBaseId.CruiseChaser);
    }

    // Both exist unseen from the pull on: Cruise Chaser shows itself with its first warp, Brute
    // Justice with J Kick.
    private void SpawnActors()
    {
        state.Objects.CruiseChaser = world.SpawnEnemy(new EnemySpawnConfig(
            BNpcBaseId: BNpcBaseId.CruiseChaser, NameId: BNpcNameId.CruiseChaser, Level: Level,
            Targetable: false, EnemyList: EnemyListMode.Manual, Visibility: SpawnVisibility.HiddenUntilShown,
            Placement: new Placement(new Vector3(3f, 0f, 0f), 0f), LayoutId: BNpcLayoutId.CruiseChaser));
        bruteJustice = world.SpawnEnemy(new EnemySpawnConfig(
            BNpcBaseId: BNpcBaseId.BruteJustice, NameId: BNpcNameId.BruteJustice, Level: Level,
            Targetable: false, EnemyList: EnemyListMode.Manual, Visibility: SpawnVisibility.HiddenUntilShown,
            Placement: new Placement(new Vector3(-3f, 0f, 0f), 0f), LayoutId: BNpcLayoutId.BruteJustice));
    }

    private void HawkBlasterAt(float at, int wave) => world.Events.Add(at, () => HawkBlaster(wave));

    private static readonly LimitCutRoom.Pair[] Pairs =
        [new(12.55f, 13.64f, 15.14f), new(17.16f, 18.31f, 19.80f), new(21.80f, 22.95f, 24.42f), new(26.50f, 27.58f, 29.05f)];

    private static readonly float[] BlastersAt = [6.27f, 8.49f, 10.69f, 12.90f, 15.05f, 17.25f, 19.49f, 21.68f, 23.83f, 26.07f];

    // What the bots make room by when a human's number goes off somewhere else than the strat has it.
    internal static LimitCutRoom MakeRoom(SimWorld world, TeaI1LimitCutState state, Func<int, (Vector2 Spot, Vector2 Facing)> odd,
        Func<int, Vector2> even, Func<int, float, Vector2>? path = null, bool evenFollows = false)
        => new(world, () => state.Objects.CruiseChaser, state.Numbers, new LimitCutRoom.Plan(Pairs,
            BlastersAt.SelectMany((at, wave) => BlastSpots(state.FirstBlasterAxis, wave).Select(b => LimitCutRoom.Other.Circle(at, new Vector2(b.X, b.Z), Geometry.BlasterReach))).ToList())
            { Odd = odd, Even = even, Path = path, EvenFollows = evenFollows });

    // Waves 1-4 and 6-9 are a pair 14y out, each 45° clockwise of the last, the second run starting
    // over from wave 1's axis; waves 5 and 10 the centre.
    private static Vector3[] BlastSpots(int firstAxis, int wave)
    {
        if (wave is 4 or 9) return [Vector3.Zero];
        var heading = (firstAxis + wave % 5) * 45f;
        return [Geometry.OnCompass(heading, Geometry.BlasterRadius), Geometry.OnCompass(heading + 180f, Geometry.BlasterRadius)];
    }

    // The helpers stay in the centre; each blast's spot is the action's ground target.
    private void HawkBlaster(int wave)
    {
        if (state.Objects.CruiseChaser is not { } cruiseChaser) return;
        foreach (var spot in BlastSpots(state.FirstBlasterAxis, wave))
            cruiseChaser.CastFromHelper(TeaActions.HawkBlaster, spot, at: new Placement(Vector3.Zero, 0f));
    }

    // Another living player, at random.
    private SimCharacter DeadNumbersHitGoesTo(IReadOnlyList<SimCharacter> alive)
        => settingsWindow.Overrides.DeadNumbersHitGoesTo is { } role && party.Get(role) is { } forced && forced.IsAlive()
            ? forced
            : state.PickRandom(alive.ToArray());
}
