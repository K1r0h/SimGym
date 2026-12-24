using System.Numerics;

namespace AnoMech.Core.Game.Motion;

internal readonly record struct WalkOrder(Vector3 To, float Speed, float? FinalRotation = null)
{
    // How far off the spot the strat scatters its bots itself; null where it doesn't say.
    public float? Scatter { get; init; }

    // Seconds the walker carries on with what it was doing before it follows this order.
    public float ReactSeconds { get; init; }

    // Radians the walker heads off the straight line. Kept all the way in, so the path bends into
    // the destination.
    public float Veer { get; init; }
}
