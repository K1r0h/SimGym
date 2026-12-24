using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.EnemyActions;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Ai;
using AnoMech.Core.Game.Party;
using AnoMech.Core.SimObjects;
using static AnoMech.Scenarios.Fru.FruConstants;
using Actions = AnoMech.Scenarios.Fru.FruActions;

namespace AnoMech.Scenarios.Fru.P1Fatebreaker;

public sealed class FruP1FatebreakerScenario : IScenario
{
    public string Name => "Cyclonic Break";
    public IPhase Phase => FruZone.P1;

    public IReadOnlyList<IScenarioAi> AiStrats => [new FruP1FatebreakerAi()];

    public void DrawSettings() => settingsWindow.Draw();
    public object SettingsOverrides => settingsWindow.Overrides;
    private readonly FruP1FatebreakerSettingsWindow settingsWindow = new();

    private static readonly Placement Center = new(Vector3.Zero, MathF.PI);

    private SimWorld world = null!;
    private FruP1FatebreakerState state = null!;
    private SimEnemy? fatebreaker;

    public void Run(SimWorld worldParam, int? selectedAi)
    {
        world = worldParam;
        state = new FruP1FatebreakerState(world.Rng, settingsWindow.Overrides);
        if (selectedAi is { } idx && idx < AiStrats.Count)
            ((IScenarioAi<FruP1FatebreakerState>)AiStrats[idx]).Run(state, world);

        world.Events.Add(0f, SpawnFatebreaker);
        world.Events.Add(5f, () => fatebreaker?.Cast(state.OpenerPairs ? ActionId.CyclonicBreakFire : ActionId.CyclonicBreakLightning, animationLock: 3.44f));
        world.Events.Add(12.11f, BaitCyclonicBreak);
        world.Events.Add(14.19f, () => PairsOrSpread(state.OpenerPairs));
        world.Events.Add(16.98f, () => MainTank?.AttachLockonVfx(LockonId.PowderMarkTrail));
        world.Events.Add(16.98f, () => fatebreaker?.Cast(Actions.PowderMarkTrail, MainTank));
        world.Events.Add(38.06f, ExplodePowderMark);
    }

    private void SpawnFatebreaker()
        => fatebreaker = world.SpawnEnemy(new EnemySpawnConfig(
            BNpcBaseId: BNpcBaseId.Fatebreaker,
            NameId: BNpcNameId.Fatebreaker,
            Level: Level,
            Targetable: true,
            Placement: Center,
            LayoutId: LayoutId.Fatebreaker));

    private SimCharacter? MainTank => world.Party.Get(PartyRole.MainTank) is { } tank && tank.IsAlive() ? tank : null;

    // One cone at each player. Three repeats follow the first cones, not the players: along the same
    // lines, then turned 22.5° clockwise each time.
    private void BaitCyclonicBreak()
    {
        var cones = world.Party.ActiveMembers().Select(m => Center.Face(m.Position)).ToList();
        foreach (var cone in cones) fatebreaker?.CastFromHelper(Actions.CyclonicBreakBait, at: cone);
        world.Events.Add(2.06f, () => RepeatCyclonicBreak(cones, 0f));
        world.Events.Add(4.11f, () => RepeatCyclonicBreak(cones, -MathF.PI / 8f));
        world.Events.Add(6.17f, () => RepeatCyclonicBreak(cones, -MathF.PI / 4f));
    }

    private void RepeatCyclonicBreak(List<Placement> cones, float turn)
    {
        foreach (var cone in cones) fatebreaker?.CastFromHelper(Actions.CyclonicBreakRepeat, at: cone.AddToRotation(turn));
    }

    // Retail's pair stacks always go on the four DPS.
    private void PairsOrSpread(bool pairs)
    {
        foreach (var role in Enum.GetValues<PartyRole>())
            if ((!pairs || role.IsDps()) && world.Party.Get(role) is { } target && target.IsAlive())
                fatebreaker?.CastFromHelper(pairs ? Actions.Sinsmoke : Actions.Sinsmite, target, at: Center);
    }

    // On the marked tank and on whoever stands nearest them.
    private void ExplodePowderMark()
    {
        if (MainTank is not { } marked) return;
        var nearest = world.Party.ActiveMembers().Where(m => m != marked).MinBy(m => Vector3.Distance(m.Position, marked.Position));
        fatebreaker?.CastFromHelper(Actions.BurnMark, at: marked.Placement());
        if (nearest is not null) fatebreaker?.CastFromHelper(Actions.BurnMark, at: nearest.Placement());
    }
}
