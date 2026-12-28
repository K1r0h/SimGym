using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Ai;
using AnoMech.Core.Game.Party;
using AnoMech.Core.SimObjects;
using AnoMech.Scenarios.Fru.P4CrystallizeTime;
using AnoMech.Scenarios.Fru.P4DarklitDragonsong;
using static AnoMech.Core.Game.Party.PartyRole;

namespace AnoMech.Scenarios.Fru.P4UsurperAndOracle;

public sealed class FruP4Ai(string name, string group, IScenarioAi<FruP4DarklitDragonsongState> darklit, IScenarioAi<FruP4CrystallizeTimeState> crystallize)
    : IScenarioAi<FruP4State>, IFruP4AkhMornStrat
{
    public static FruP4Ai Na() => new("NA", "NA", new FruP4DarklitDragonsongAi(playerBaitsSomberDance: false), new FruP4CrystallizeTimeAi());
    public static FruP4Ai NaPlayerTakesSomberDance() => new("NA · you take Somber Dance", "NA", new FruP4DarklitDragonsongAi(playerBaitsSomberDance: true), new FruP4CrystallizeTimeAi());
    public static FruP4Ai Jp() => new("JP · Mana", "JP", new FruP4DarklitDragonsongJpAi(), new FruP4CrystallizeTimeJpAi());
    public static FruP4Ai Lpdu(bool playerTakesSomberDance)
        => new(playerTakesSomberDance ? "EU · you take Somber Dance" : "EU", "EU", new FruP4DarklitDragonsongAi(playerTakesSomberDance, lpdu: true), new FruP4CrystallizeTimeAi(lpdu: true));

    public string Name => name;
    public string Group => group;

    public IReadOnlyList<IScenarioAi> Parts => [darklit, crystallize];
    public FruP4AkhMornWay AkhMornWay => FruP4AkhMorn.WayOf(crystallize);

    internal IScenarioAi<FruP4CrystallizeTimeState> Crystallize => crystallize;

    private static readonly Dictionary<PartyRole, Vector2> SpotsWhenTheUsurperArrivesNorth = new()
    {
        [MainTank] = new(0, -3.7f),
        [OffTank] = new(-0.2f, -4.5f),
        [RegenHealer] = new(0, -0.2f),
        [ShieldHealer] = new(0, -0.1f),
        [MeleeDpsA] = new(3.9f, -9.8f),
        [MeleeDpsB] = new(-6f, -12f),
        [PhysRangedDps] = new(0, -0.2f),
        [CasterDps] = new(0.5f, -2.7f),
    };

    private static readonly Dictionary<PartyRole, Vector2> StackSpots = new()
    {
        [MainTank] = new(-0.1f, 0.1f),
        [OffTank] = new(0, 0.4f),
        [RegenHealer] = new(0, 0),
        [ShieldHealer] = new(0, -0.3f),
        [MeleeDpsA] = new(0.2f, 0.2f),
        [MeleeDpsB] = new(0.1f, 0.5f),
        [PhysRangedDps] = new(0.2f, 0.2f),
        [CasterDps] = new(0.3f, 0.2f),
    };

    public void Run(FruP4State state, SimWorld world)
    {
        var ai = new AiManager(world);
        ai.Move(4.5f, () => ByRole(role => MirroredToTheUsurper(state, SpotsWhenTheUsurperArrivesNorth[role])));
        ai.Move(16.4f, () => ByRole(role => role == MainTank ? MirroredToTheUsurper(state, new(0.3f, 8.1f)) : null));
        ai.Move(17f, () => ByRole(role => role == MainTank ? null : StackSpots[role]));
        world.Events.Add(Judging.None, FruP4DarklitDragonsong.PhaseStart, () => darklit.Run(state.Darklit, world));
        ai.Move(79.6f, () => ByRole(role => StackSpots[role]));
        world.Events.Add(Judging.None, FruP4CrystallizeTime.PhaseStart, () => crystallize.Run(state.Crystallize, world));
        ai.Move(162.4f, () => ByRole(role => StackSpots[role]));
    }

    private static Vector2 MirroredToTheUsurper(FruP4State state, Vector2 spot) => state.UsurperArrivesNorth ? spot : -spot;

    private static IAiMove ByRole(Func<PartyRole, Vector2?> at)
        => AiMove.Create(Enum.GetValues<PartyRole>().Select(at).ToArray()).NaturalOrder();
}
