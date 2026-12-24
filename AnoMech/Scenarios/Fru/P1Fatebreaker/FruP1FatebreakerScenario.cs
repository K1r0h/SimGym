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
    public string Name => "Cyclonic Break & Utopian Sky";
    public IPhase Phase => FruZone.P1;

    public IReadOnlyList<IScenarioAi> AiStrats => [new FruP1FatebreakerAi()];

    public void DrawSettings() => settingsWindow.Draw();
    public object SettingsOverrides => settingsWindow.Overrides;
    private readonly FruP1FatebreakerSettingsWindow settingsWindow = new();

    // The sword held up: what tells a raised image from the rest.
    private const byte RaisedWeaponModelState = 4;

    private static readonly Placement Center = new(Vector3.Zero, MathF.PI);

    private SimWorld world = null!;
    private FruP1FatebreakerState state = null!;
    private SimEnemy? fatebreaker, cyclonicImage;
    // By octant clockwise from north, on the wall.
    private readonly SimEnemy?[] images = new SimEnemy?[8];

    public void Run(SimWorld worldParam, int? selectedAi)
    {
        world = worldParam;
        state = new FruP1FatebreakerState(world.Rng, settingsWindow.Overrides);
        if (selectedAi is { } idx && idx < AiStrats.Count)
            ((IScenarioAi<FruP1FatebreakerState>)AiStrats[idx]).Run(state, world);

        world.Events.Add(0f, SpawnFatebreaker);
        world.Events.Add(0f, SpawnImages);
        world.Events.Add(5f, () => fatebreaker?.Cast(state.OpenerPairs ? ActionId.CyclonicBreakFire : ActionId.CyclonicBreakLightning, animationLock: 3.44f));
        world.Events.Add(12.11f, () => BaitCyclonicBreak(fatebreaker));
        world.Events.Add(14.19f, () => PairsOrSpread(fatebreaker, state.OpenerPairs));
        world.Events.Add(16.98f, () => MainTank?.AttachLockonVfx(LockonId.PowderMarkTrail));
        world.Events.Add(16.98f, () => fatebreaker?.Cast(Actions.PowderMarkTrail, MainTank));
        world.Events.Add(28.54f, FatebreakerBattleTalk);
        world.Events.Add(28.62f, () => fatebreaker?.Cast(state.UtopianStacks ? ActionId.UtopianSkyFire : ActionId.UtopianSkyLightning, animationLock: 3.1f));
        world.Events.Add(32.6f, () => fatebreaker?.SetTargetable(false));
        world.Events.Add(35.61f, () => OnImages(image => image.AddStatus(StatusId.Concealed, statusParam: 1)));
        world.Events.Add(35.71f, () => OnImages(image => image.PlayActionTimeline(ActionTimelineId.WarpEnd)));
        world.Events.Add(37.78f, () => OnRaisedImages(image => image.SetModelState(RaisedWeaponModelState)));
        world.Events.Add(37.87f, () => OnRaisedImages(image => image.CastFromHelper(ActionId.BlastingZoneCast, at: Center, animationLock: 3.1f)));
        world.Events.Add(38.06f, ExplodePowderMark);
        world.Events.Add(40.91f, HideImages);
        world.Events.Add(45.28f, () => cyclonicImage?.PlayActionTimeline(ActionTimelineId.WarpEnd));
        world.Events.Add(46.42f, () => cyclonicImage?.Cast(state.ImagePairs ? ActionId.ImageCyclonicBreakFire : ActionId.ImageCyclonicBreakLightning, animationLock: 3.44f));
        world.Events.Add(46.9f, () => OnRaisedImages(image => image.RemoveStatus(StatusId.Concealed)));
        world.Events.Add(46.95f, () => OnRaisedImages(image => image.Cast(Actions.BlastingZone)));
        world.Events.Add(47.7f, () => OnRaisedImages(image => image.SetModelState(0)));
        world.Events.Add(47.74f, SinboundFireOrThunder);
        world.Events.Add(49.33f, () => OnRaisedImages(image => image.PlayActionTimeline(ActionTimelineId.WarpStart)));
        world.Events.Add(54.02f, () => BaitCyclonicBreak(cyclonicImage));
        world.Events.Add(56.11f, () => PairsOrSpread(cyclonicImage, state.ImagePairs));
        world.Events.Add(56.84f, () => cyclonicImage?.PlayActionTimeline(ActionTimelineId.WarpStart));
    }

    private void SpawnFatebreaker()
        => fatebreaker = world.SpawnEnemy(new EnemySpawnConfig(
            BNpcBaseId: BNpcBaseId.Fatebreaker,
            NameId: BNpcNameId.Fatebreaker,
            Level: Level,
            Targetable: true,
            Placement: Center,
            LayoutId: LayoutId.Fatebreaker));

    private void SpawnImages()
    {
        for (var octant = 0; octant < images.Length; octant++)
            images[octant] = SpawnImage(new Placement(FruP1FatebreakerState.Point(octant, Geometry.ArenaRadius), 0f).Face(Vector3.Zero));
        cyclonicImage = SpawnImage(new Placement(Vector3.Zero, 0f));
    }

    // UNVERIFIED: whether retail lists the images in the enemy list.
    private SimEnemy? SpawnImage(Placement placement)
        => world.SpawnEnemy(new EnemySpawnConfig(
            BNpcBaseId: BNpcBaseId.FatebreakersImage,
            NameId: BNpcNameId.FatebreakersImage,
            Level: Level,
            EnemyList: EnemyListMode.Never,
            Visibility: SpawnVisibility.HiddenUntilShown,
            Placement: placement,
            LayoutId: LayoutId.FatebreakersImage));

    private void OnImages(Action<SimEnemy> act)
    {
        foreach (var image in images)
            if (image is not null) act(image);
    }

    private void OnRaisedImages(Action<SimEnemy> act)
    {
        foreach (var octant in state.RaisedImages)
            if (images[octant] is { } image) act(image);
    }

    private void HideImages()
    {
        for (var octant = 0; octant < images.Length; octant++)
            images[octant]?.PlayActionTimeline(state.RaisedImages.Contains(octant) ? TimelineId.RaisedImageHide : TimelineId.ImageHide);
    }

    private void FatebreakerBattleTalk()
    {
        if (fatebreaker is { } boss) world.Map.DirectorUpdate(0x80000027U, 0x1U, 0x2U, BNpcNameId.Fatebreaker, boss.EntityId);
    }

    private void SinboundFireOrThunder()
    {
        foreach (var role in Enum.GetValues<PartyRole>())
            if (state.TakesUtopianHit(role) && world.Party.Get(role) is { } target && target.IsAlive())
                fatebreaker?.CastFromHelper(state.UtopianStacks ? Actions.SinboundFire : Actions.SinboundThunder, target, at: Center);
    }

    private SimCharacter? MainTank => world.Party.Get(PartyRole.MainTank) is { } tank && tank.IsAlive() ? tank : null;

    // One cone at each player. Three repeats follow the first cones, not the players: along the same
    // lines, then turned 22.5° clockwise each time.
    private void BaitCyclonicBreak(SimEnemy? caster)
    {
        var cones = world.Party.ActiveMembers().Select(m => Center.Face(m.Position)).ToList();
        foreach (var cone in cones) caster?.CastFromHelper(Actions.CyclonicBreakBait, at: cone);
        world.Events.Add(2.06f, () => RepeatCyclonicBreak(caster, cones, 0f));
        world.Events.Add(4.11f, () => RepeatCyclonicBreak(caster, cones, -MathF.PI / 8f));
        world.Events.Add(6.17f, () => RepeatCyclonicBreak(caster, cones, -MathF.PI / 4f));
    }

    private static void RepeatCyclonicBreak(SimEnemy? caster, List<Placement> cones, float turn)
    {
        foreach (var cone in cones) caster?.CastFromHelper(Actions.CyclonicBreakRepeat, at: cone.AddToRotation(turn));
    }

    // Retail's pair stacks always go on the four DPS.
    private void PairsOrSpread(SimEnemy? caster, bool pairs)
    {
        foreach (var role in Enum.GetValues<PartyRole>())
            if ((!pairs || role.IsDps()) && world.Party.Get(role) is { } target && target.IsAlive())
                caster?.CastFromHelper(pairs ? Actions.Sinsmoke : Actions.Sinsmite, target, at: Center);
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
