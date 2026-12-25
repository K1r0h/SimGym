using System;
using System.Numerics;
using AnoMech.Core.EnemyActions;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Party;
using AnoMech.Core.SimObjects;
using AnoMech.Scenarios.Fru.P5Pandora;
using static AnoMech.Scenarios.Fru.FruConstants;
using static AnoMech.Scenarios.Fru.P5FulgentBlade.FruP5FulgentBladeState;
using Actions = AnoMech.Scenarios.Fru.FruActions;

namespace AnoMech.Scenarios.Fru.P5FulgentBlade;

// Pandora's exalines: three groups of two seams, each seam splitting into a light and a dark strip
// telegraphed by its first cast's omen and then rolling on as instant hits.
// Akh Morn closes it on one member of each light party.
internal sealed class FruP5FulgentBlade(FruP5Stage stage, FruP5FulgentBladeState state)
{
    // When Pandora casts it, on the piece's clock.
    public const float CastAt = 1.5f;

    private const uint SeamAppearState = 1;
    private const uint SeamAppearMask = 0x2;
    private const uint SeamArmState = 32;
    private const uint SeamArmMask = 0x10;
    private const uint SeamFireState = 4;
    private const uint SeamFireMask = 0x8;
    private const uint SeamArg2Base = 0x40;

    private readonly SimWorld world = stage.World;
    private SimEnemy? pandora => stage.Pandora;
    private readonly SimEventObject?[,] seams = new SimEventObject?[GroupCount, SeamsPerGroup];
    private SimCharacter? akhMornLeftTarget;
    private SimCharacter? akhMornRightTarget;

    public void Schedule(bool solo = false)
    {
        world.Events.Add(1f, () => pandora?.SetTarget(world.Party.Get(PartyRole.MainTank), follow: false));
        world.Events.Add(Judging.Shown, 1.5f, () => pandora?.Cast(Actions.FulgentBlade));
        world.Events.Add(1.5f, () => pandora?.KeepFacing(world.Party.Get(PartyRole.MainTank)));
        world.Events.Add(1.5f, SpawnSeams);
        world.Events.Add(9.45f, () => BeatAllSeams(SeamAppearState, SeamAppearMask));
        world.Events.Add(10.65f, stage.SwingAtTanks);
        world.Events.Add(11.35f, stage.AutoAttackTanks);
        world.Events.Add(11.45f, () => BeatSeams(0, SeamArmState, SeamArmMask));
        world.Events.Add(11.55f, () => StartStrips(0));
        world.Events.Add(13.8f, stage.SwingAtTanks);
        world.Events.Add(14.55f, stage.AutoAttackTanks);
        world.Events.Add(15.45f, () => BeatSeams(1, SeamArmState, SeamArmMask));
        world.Events.Add(15.6f, () => StartStrips(1));
        world.Events.Add(16.9f, stage.SwingAtTanks);
        world.Events.Add(17.7f, stage.AutoAttackTanks);
        world.Events.Add(18.5f, () => BeatSeams(0, SeamFireState, SeamFireMask));
        world.Events.Add(19.45f, () => BeatSeams(2, SeamArmState, SeamArmMask));
        world.Events.Add(19.55f, () => StartStrips(2));
        world.Events.Add(20.05f, stage.SwingAtTanks);
        world.Events.Add(20.75f, () => RemoveSeams(0));
        world.Events.Add(20.8f, stage.AutoAttackTanks);
        world.Events.Add(22.55f, () => BeatSeams(1, SeamFireState, SeamFireMask));
        world.Events.Add(23.3f, stage.SwingAtTanks);
        world.Events.Add(23.95f, stage.AutoAttackTanks);
        world.Events.Add(24.75f, () => RemoveSeams(1));
        world.Events.Add(Judging.Shown, 26.35f, () => pandora?.Cast(ActionId.AkhMornPandora, animationLock: 3.1f));
        world.Events.Add(26.5f, () => BeatSeams(2, SeamFireState, SeamFireMask));
        world.Events.Add(28.75f, () => RemoveSeams(2));
        for (var group = 0; group < GroupCount; group++)
            for (var hit = 1; hit < MaxHitCount; hit++)
            {
                var g = group;
                var h = hit;
                world.Events.Add(HitAt(g, h), () => RollStrips(g, h));
            }
        // TODO: solo has nobody to share the light-party stacks with; spawning support bots
        // mid-run isn't possible, so solo practice ends with the exalines.
        if (!solo)
        {
            world.Events.Add(34.05f, PickAkhMornTargets);
            world.Events.Add(34.45f, AkhMornOnLightParties);
        }
    }

    private void SpawnSeams()
    {
        for (var group = 0; group < GroupCount; group++)
            for (var seam = 0; seam < SeamsPerGroup; seam++)
                seams[group, seam] = world.SpawnEventObject(new EventObjectSpawnConfig
                {
                    EObjId = EObjId.ExalineSeam,
                    Placement = state.Seam(group, seam),
                    EventId = DirectorEventId,
                    TargetableStatus = 5,
                    TimelineState = 4,
                    Arg2 = (SeamArg2Base + (uint)(group * SeamsPerGroup + seam)) << 16 | 3,
                });
    }

    private void BeatAllSeams(uint beatState, uint mask)
    {
        for (var group = 0; group < GroupCount; group++)
            BeatSeams(group, beatState, mask);
    }

    private void BeatSeams(int group, uint beatState, uint mask)
    {
        for (var seam = 0; seam < SeamsPerGroup; seam++)
            seams[group, seam]?.PlayBeat(beatState, mask);
    }

    private void RemoveSeams(int group)
    {
        for (var seam = 0; seam < SeamsPerGroup; seam++)
        {
            seams[group, seam]?.Despawn();
            seams[group, seam] = null;
        }
    }

    private void StartStrips(int group)
    {
        for (var seam = 0; seam < SeamsPerGroup; seam++)
        {
            pandora?.CastFromHelper(Actions.PathOfDarknessFirst, at: state.Strip(group, seam, false, 0)!.Value);
            pandora?.CastFromHelper(Actions.PathOfLightFirst, at: state.Strip(group, seam, true, 0)!.Value);
        }
    }

    private void RollStrips(int group, int hit)
    {
        for (var seam = 0; seam < SeamsPerGroup; seam++)
            for (var light = 0; light < 2; light++)
            {
                if (state.Strip(group, seam, light == 1, hit) is not { } placement) continue;
                pandora?.CastFromHelper(light == 1 ? Actions.PathOfLightRest : Actions.PathOfDarknessRest, at: placement);
            }
    }

    // As the bar ends: one random member of the four furthest to Pandora's left, and one of the
    // four furthest to her right.
    private void PickAkhMornTargets()
    {
        if (pandora is null) return;
        var byBearing = world.Party.Find.ByBearing(pandora.Placement());
        if (byBearing.Count == 0) return;
        var half = Math.Min(4, byBearing.Count);
        akhMornRightTarget = byBearing[Math.Min(state.AkhMornRightPick, half - 1)];
        akhMornLeftTarget = byBearing[byBearing.Count - 1 - Math.Min(state.AkhMornLeftPick, half - 1)];
    }

    private void AkhMornOnLightParties()
    {
        if (akhMornLeftTarget is { } left) pandora?.CastFromHelper(Actions.AkhMornPandoraLeft, left);
        if (akhMornRightTarget is { } right) pandora?.CastFromHelper(Actions.AkhMornPandoraRight, right);
    }
}
