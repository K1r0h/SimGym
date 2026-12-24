using System.Numerics;

namespace AnoMech.Core.Game.Motion;

internal readonly record struct WalkOrder(Vector3 To, float Speed, float? FinalRotation = null)
{
    // The strat's own spot, and how far around it `To` was scattered. Null where the strat
    // scatters nobody: it means `To` to the inch.
    public Vector3? Spot { get; init; }
    public float Scatter { get; init; }

    // Seconds the walker carries on with what it was doing before it follows this order.
    public float ReactSeconds { get; init; }

    // Radians the walker heads off the straight line. Kept all the way in, so the path bends into
    // the destination.
    public float Veer { get; init; }
}
