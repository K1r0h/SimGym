using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game;

namespace AnoMech.Scenarios.Fru.P2MirrorMirror;

// One blue mirror on any of the eight spots, two red ones a quarter turn apart, and Banish as pairs
// or spreads.
public sealed class FruP2MirrorMirrorState
{
    public const float MirrorRadius = 20f;

    // Octants clockwise from the blue mirror. Retail never puts the reds at 3 and 5, evenly around
    // the spot opposite the blue one.
    public static readonly IReadOnlyList<(int First, int Second)> RedPatterns = [(1, 3), (2, 4), (4, 6), (5, 7), (7, 1)];

    public int BlueOctant { get; }
    public int RedPattern { get; }
    public bool Pairs { get; }

    public FruP2MirrorMirrorState(Rng rng, FruP2MirrorMirrorStateOverrides overrides)
    {
        BlueOctant = overrides.BlueOctant ?? rng.Next(8);
        RedPattern = overrides.RedPattern ?? rng.Next(RedPatterns.Count);
        Pairs = overrides.Pairs ?? rng.NextBool();
    }

    public IReadOnlyList<int> RedOctants => RedOffsets.Select(offset => (BlueOctant + offset) % 8).ToList();

    public IReadOnlyList<int> RedOffsets => [RedPatterns[RedPattern].First, RedPatterns[RedPattern].Second];

    public static Vector3 Mirror(int octant) => TurnedTo(octant, new(0, -MirrorRadius));

    // A spot given with the octant's mirror to the north.
    public static Vector3 TurnedTo(int octant, Vector2 spot)
    {
        var (sin, cos) = System.MathF.SinCos(octant * System.MathF.PI / 4f);
        return new(spot.X * cos - spot.Y * sin, 0, spot.X * sin + spot.Y * cos);
    }
}
