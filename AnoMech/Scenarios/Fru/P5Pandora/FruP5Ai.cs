using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Ai;
using AnoMech.Core.Game.Party;
using AnoMech.Core.SimObjects;
using AnoMech.Scenarios.Fru.P5FulgentBlade;
using AnoMech.Scenarios.Fru.P5ParadiseRegained;
using static AnoMech.Core.Game.Party.PartyRole;

namespace AnoMech.Scenarios.Fru.P5Pandora;

public sealed class FruP5Ai(string name, string group, Func<IScenarioAi<FruP5FulgentBladeState>> fulgentBlade, Func<IFruP5ParadiseRegainedAi> paradiseRegained)
    : IScenarioAi<FruP5State>
{
    public static FruP5Ai Na() => new("NA · H first / M1-R1 NW / M2-R2 NE; lines T-M-R-H", "NA", () => new FruP5FulgentBladeAi(), () => new FruP5ParadiseRegainedAi());
    public static FruP5Ai Jp() => new("JP · Mana", "JP", () => new FruP5FulgentBladeJpAi(), () => new FruP5ParadiseRegainedJpAi());
    public static FruP5Ai Lpdu() => new("EU", "EU", () => new FruP5FulgentBladeAi(lpdu: true), () => new FruP5ParadiseRegainedAi(lpdu: true));

    public string Name => name;
    public string Group => group;
    public IReadOnlyList<IScenarioAi> Parts => [fulgentBlade(), paradiseRegained()];

    private static readonly Dictionary<PartyRole, Vector2> LineUpSpots = new()
    {
        [MainTank] = new(0, 11.5f),
        [OffTank] = new(-0.8f, 11.5f),
        [RegenHealer] = new(-1f, 13.5f),
        [ShieldHealer] = new(1f, 13.7f),
        [MeleeDpsA] = new(-0.4f, 12.4f),
        [MeleeDpsB] = new(0.9f, 12f),
        [PhysRangedDps] = new(0.3f, 13.4f),
        [CasterDps] = new(-0.2f, 13.9f),
    };

    private static readonly Dictionary<PartyRole, Vector2> MainTankNorthPartySouth = new()
    {
        [MainTank] = new(-0.2f, -6f),
        [OffTank] = new(-0.2f, 5.7f),
        [RegenHealer] = new(0.2f, 5f),
        [ShieldHealer] = new(0, 6.9f),
        [MeleeDpsA] = new(-0.3f, 5.6f),
        [MeleeDpsB] = new(0.2f, 5.2f),
        [PhysRangedDps] = new(0.2f, 6.5f),
        [CasterDps] = new(0.4f, 6.2f),
    };

    private const float MistakeShareOverSixtyOrders = 0.35f;
    private const float FirstPrepositionBeforeStrikes = 4.85f;
    private const float RightAfterTheLastTowerBeforeStrikes = 2.1f;

    public void Run(FruP5State state, SimWorld world)
    {
        world.BotHabits.MistakeShare = MistakeShareOverSixtyOrders;
        var ai = new AiManager(world);
        ai.Move(0.3f, () => ByRole(LineUpSpots));
        ai.Move(5f, () => ByRole(MainTankNorthPartySouth));
        Blade(0);
        Paradise(0, FirstPrepositionBeforeStrikes);
        ai.Move(100.2f, () => ByRole(MainTankNorthPartySouth));
        TankLimitBreakForPandorasBox();
        Blade(1);
        Paradise(1, RightAfterTheLastTowerBeforeStrikes);
        ai.Move(209.6f, () => ByRole(MainTankNorthPartySouth));
        Blade(2);
        ai.Move(247.6f, () => ByRole(MainTankNorthPartySouth));

        void Blade(int time) => world.Events.Add(Judging.None, FruP5Interludes.FulgentBladeAt[time] - FruP5FulgentBlade.CastAt,
            () => fulgentBlade().Run(state.FulgentBlade[time], world));

        void Paradise(int time, float prepositionBefore)
        {
            var startsAt = FruP5Interludes.ParadiseRegainedAt[time] - FruP5ParadiseRegained.CastAt;
            world.Events.Add(Judging.None, startsAt, () =>
            {
                var castAt = FruP5Interludes.PolarizingStrikesAt[time] - startsAt;
                var orders = new AiManager(world);
                paradiseRegained().Towers(state.ParadiseRegained[time], orders);
                FruP5PolarizingStrikesAi.Run(orders, castAt, castAt - prepositionBefore);
            });
        }

        void TankLimitBreakForPandorasBox() => world.Events.Add(Judging.None, 112.6f, () =>
        {
            foreach (var role in new[] { MainTank, OffTank })
            {
                if (world.Party.Get(role) is not SimPartyNpc bot || !bot.IsAlive()) continue;
                world.Party.UseLimitBreak(role);
                return;
            }
        });
    }

    private static IAiMove ByRole(Dictionary<PartyRole, Vector2> spots)
        => AiMove.Create(Enum.GetValues<PartyRole>().Select(role => (Vector2?)spots[role]).ToArray()).NaturalOrder();
}
