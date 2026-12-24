using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Party;

namespace AnoMech.Scenarios.Fru.P1Fatebreaker;

// Cyclonic Break in fire (pairs) or lightning (spread), Utopian Sky in fire (two stacks, on both
// tanks or both healers) or lightning (spread) with one safe line through the centre, then an
// image's Cyclonic Break, rolled on its own.
public sealed class FruP1FatebreakerState
{
    public bool OpenerPairs { get; }
    public bool UtopianStacks { get; }
    public bool StacksOnTanks { get; }
    // 0 = N/S, 1 = NE/SW, 2 = E/W, 3 = SE/NW.
    public int SafeLine { get; }
    // One end of each of the other three lines, as octants clockwise from north.
    public IReadOnlyList<int> RaisedImages { get; }
    public bool ImagePairs { get; }

    public FruP1FatebreakerState(Rng rng, FruP1FatebreakerStateOverrides overrides)
    {
        OpenerPairs = overrides.OpenerPairs ?? rng.NextBool();
        UtopianStacks = overrides.UtopianStacks ?? rng.NextBool();
        StacksOnTanks = overrides.StacksOnTanks ?? rng.NextBool();
        SafeLine = overrides.SafeLine ?? rng.Next(4);
        RaisedImages = Enumerable.Range(0, 4).Where(line => line != SafeLine).Select(line => rng.NextBool() ? line : line + 4).ToList();
        ImagePairs = overrides.ImagePairs ?? rng.NextBool();
    }

    public bool TakesUtopianHit(PartyRole role)
        => !UtopianStacks || (StacksOnTanks ? role.IsTank() : role is PartyRole.RegenHealer or PartyRole.ShieldHealer);

    // Octants clockwise from north.
    public static Vector3 Point(float octant, float radius)
        => new(MathF.Sin(octant * MathF.PI / 4) * radius, 0, -MathF.Cos(octant * MathF.PI / 4) * radius);
}
