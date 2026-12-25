using System;
using System.Numerics;

namespace AnoMech.Core.Game.Motion;

internal sealed record WalkOrder(Vector3 To, float Speed, float? FinalRotation = null)
{
    // The strat's own spot and how far around it `To` was scattered; null where it scatters nobody.
    public (Vector3 Spot, float Radius)? Scatter { get; init; }

    // Given with no time to spare: a perfect bot sets off at once and isn't waited for.
    public bool Rush { get; init; }

    // Leaves no room: whoever is late, or off the spot, gets somebody hit.
    public bool Strict { get; init; }

    // Even a perfect bot has to sprint to make it.
    public bool Sprint { get; init; }

    // The scenario time a perfect bot sets off, for an order given ahead of it.
    public float? LeaveBy { get; init; }

    // Asked every frame: until it's true the walker carries on with what it was doing. Null sets
    // off at once.
    public Func<bool>? LeaveWhen { get; init; }

    // Walks along the line from here to the destination, joining it from wherever the walker is,
    // instead of straight there.
    public Vector3? LineFrom { get; init; }

    // The order that follows once this one's walk is done.
    public WalkOrder? Then { get; init; }

    // Walks without turning.
    public bool Sidesteps { get; init; }

    // The walker may still be on the way when the strat has it face something, and then turns that
    // way as it arrives.
    public bool Dawdles { get; init; }

    // Radians the walker heads off the straight line. Kept all the way in, so the path bends into
    // the destination.
    public float Veer { get; init; }
}
