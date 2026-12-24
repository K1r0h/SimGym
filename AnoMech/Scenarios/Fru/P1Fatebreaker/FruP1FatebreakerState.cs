using System;
using System.Numerics;
using AnoMech.Core.Game;

namespace AnoMech.Scenarios.Fru.P1Fatebreaker;

// Cyclonic Break in fire (pairs) or lightning (spread).
public sealed class FruP1FatebreakerState
{
    public bool OpenerPairs { get; }

    public FruP1FatebreakerState(Rng rng, FruP1FatebreakerStateOverrides overrides)
    {
        OpenerPairs = overrides.OpenerPairs ?? rng.NextBool();
    }

    // Octants clockwise from north.
    public static Vector3 Point(float octant, float radius)
        => new(MathF.Sin(octant * MathF.PI / 4) * radius, 0, -MathF.Cos(octant * MathF.PI / 4) * radius);
}
