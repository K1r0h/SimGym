using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game.Party;
using AnoMech.Core.SimObjects;
using static AnoMech.Scenarios.Tea.TeaConstants;

namespace AnoMech.Scenarios.Tea;

// Wormhole's limit cut for LimitCutRoom: the bots that make room there still have the wormholes to soak and Brute
// Justice, the chakrams and Sacrament to stay clear of. Times are the Wormhole practice's.
internal static class WormholeRoom
{
    // Seconds from Alexander Prime's phase beginning to the practice's.
    public const float IntoThePhase = 115.2f;

    private static readonly LimitCutRoom.Pair[] Pairs =
        [new(25.62f, 26.70f, 28.17f), new(29.85f, 30.93f, 32.40f), new(34.10f, 35.18f, 36.65f), new(38.33f, 39.41f, 40.88f)];

    // Each size's reach, and who soaks it in the west and in the east.
    private static readonly (float At, float Radius, int West, int East)[] Soaks = [(31.30f, 8f, 5, 6), (35.54f, 6f, 7, 8), (39.77f, 3f, 1, 2)];

    private static readonly float[] RaysAt = [29.74f, 30.80f, 31.87f, 32.94f, 34.01f];
    private const float RaysAimed = 28.79f;
    private const float RayReach = 25f;
    private const float ChakramsAt = 25.1f;
    private const float ChakramHalfWidth = 3f;
    private const float SuperJumpAt = 26.70f;
    private const float SuperJumpReach = 10f;
    private const float SacramentAt = 33.3f;
    private const float SacramentHalfWidth = 8f;
    private const float SacramentFrom = 21.5f;

    public static LimitCutRoom Make(SimWorld world, float startsAt, IReadOnlyList<PartyRole> numbers, bool mirrored, Func<SimEnemy?> cruiseChaser,
        Func<SimEnemy?> bruteJustice, IReadOnlyList<SimEnemy> chakrams, Func<int, Vector2> spot)
    {
        var others = new List<LimitCutRoom.Other> { new(ChakramsAt, (_, from) => OutsideChakrams(from)), new(SuperJumpAt, OutsideSuperJump) };
        others.AddRange(RaysAt.Select(at => new LimitCutRoom.Other(at, (_, from) => OutsideRays(from))));
        others.Add(new(SacramentAt, (_, from) => MathF.Max(MathF.Abs(from.X), SacramentFrom - from.Y) - SacramentHalfWidth));
        var west = mirrored ? new Vector2(-11.09f, 4.59f) : new Vector2(-11.09f, -4.59f);
        foreach (var soak in Soaks)
            others.Add(new(soak.At, (number, from) => number == soak.West ? soak.Radius - Vector2.Distance(from, west)
                : number == soak.East ? soak.Radius - Vector2.Distance(from, -west)
                : MathF.Min(Vector2.Distance(from, west), Vector2.Distance(from, -west)) - soak.Radius));
        return new(world, cruiseChaser, numbers, new LimitCutRoom.Plan(Pairs, others) { Odd = odd => (spot(odd), Vector2.Normalize(spot(odd))), Even = spot });

        float OutsideChakrams(Vector2 from) => chakrams.Where(c => c.IsActive).Select(c =>
        {
            var off = from - Flat(c.Position);
            return MathF.Abs(off.X * MathF.Cos(c.Rotation) - off.Y * MathF.Sin(c.Rotation)) - ChakramHalfWidth;
        }).DefaultIfEmpty(float.PositiveInfinity).Min();

        // On his farthest player.
        float OutsideSuperJump(int number, Vector2 from)
            => bruteJustice() is { } boss && world.Party.Find.Farest(boss.Position) is { } bait && bait != world.Party.Get(numbers[number - 1])
                ? Vector2.Distance(from, Flat(bait.Position)) - SuperJumpReach
                : float.PositiveInfinity;

        float OutsideRays(Vector2 from)
        {
            if (bruteJustice() is not { } boss || world.Events.Elapsed < startsAt + RaysAimed) return float.PositiveInfinity;
            var off = from - Flat(boss.Position);
            return MathF.Max(LimitCutRoom.OutsideQuarter(off, new(MathF.Sin(boss.Rotation), MathF.Cos(boss.Rotation))), off.Length() - RayReach);
        }
    }

    private static Vector2 Flat(Vector3 v) => new(v.X, v.Z);
}
