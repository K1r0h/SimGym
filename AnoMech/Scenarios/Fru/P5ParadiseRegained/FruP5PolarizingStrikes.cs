using System;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Party;
using AnoMech.Core.SimObjects;
using AnoMech.Scenarios.Fru.P5Pandora;
using static AnoMech.Scenarios.Fru.FruConstants;
using Actions = AnoMech.Scenarios.Fru.FruActions;

namespace AnoMech.Scenarios.Fru.P5ParadiseRegained;

// Four rounds of a light and a dark line stack, one on each of the two players nearest Pandora, split
// by which of them stands further to each side.
internal sealed class FruP5PolarizingStrikes(FruP5Stage stage)
{
    public const int Rounds = 4;

    // Counted from when Pandora casts it.
    public static float LinesAt(int round) => 6.55f + 4.6f * round;
    private static float PathsCastAt(int round) => LinesAt(round) + 2.05f;
    public static float EchoAt(int round) => LinesAt(round) + 2.6f;

    private readonly SimWorld world = stage.World;
    private SimEnemy? pandora => stage.Pandora;
    // Per round: where the light and the dark line point, from the center.
    private readonly (float Light, float Dark)?[] lineAims = new (float, float)?[Rounds];

    // speaks: in retail the battle talk comes with the phase's first one only.
    public void Schedule(float castAt, bool speaks = true)
    {
        world.Events.Add(Judging.Shown, castAt, () => pandora?.Cast(ActionId.PolarizingStrikes, animationLock: 2.1f));
        for (var round = 0; round < Rounds; round++)
        {
            var r = round;
            world.Events.Add(castAt + LinesAt(r) - 0.1f, () => AimLines(r));
            world.Events.Add(castAt + LinesAt(r), () => CastLines(r));
            if (r < Rounds - 1) world.Events.Add(Judging.Shown, castAt + PathsCastAt(r), () => pandora?.Cast(ActionId.PolarizingPaths, animationLock: 2.1f));
            world.Events.Add(castAt + EchoAt(r), () => Echo(r));
        }
        if (speaks) world.Events.Add(Judging.Shown, castAt + 19.1f, () => stage.BattleTalk(0x29, GaiaBattleTalk));
    }

    private void AimLines(int round)
    {
        if (pandora is not { } boss) return;
        var nearest = world.Party.ActiveMembers().OrderBy(m => Vector3.DistanceSquared(m.Position, boss.Position)).Take(2).ToList();
        if (nearest.Count < 2) return;
        var right = new Vector3(MathF.Cos(boss.Rotation), 0f, -MathF.Sin(boss.Rotation));
        var (light, dark) = Vector3.Dot(nearest[0].Position - nearest[1].Position, right) > 0f
            ? (nearest[0], nearest[1])
            : (nearest[1], nearest[0]);
        lineAims[round] = (FromCenter(light), FromCenter(dark));
    }

    private static float FromCenter(SimCharacter bait) => new Placement(Vector3.Zero, 0f).Face(bait.Position).Rotation;

    private void CastLines(int round)
    {
        if (lineAims[round] is not { } aim) return;
        pandora?.CastFromHelper(Actions.CruelPathOfLight, at: new Placement(Vector3.Zero, aim.Light));
        pandora?.CastFromHelper(Actions.CruelPathOfDarkness, at: new Placement(Vector3.Zero, aim.Dark));
    }

    // The echo repeats each line where it went, still turned to its bait.
    private void Echo(int round)
    {
        if (lineAims[round] is not { } aim) return;
        pandora?.CastFromHelper(Actions.CruelPathOfLightEcho, at: new Placement(Vector3.Zero, aim.Light));
        pandora?.CastFromHelper(Actions.CruelPathOfDarknessEcho, at: new Placement(Vector3.Zero, aim.Dark));
    }
}
