using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Party;

namespace AnoMech.Scenarios.Fru.P1Fatebreaker;

public readonly record struct FaithTether(PartyRole Role, bool Fire);

// Cyclonic Break in fire (pairs) or lightning (spread), Utopian Sky in fire (two stacks, on both
// tanks or both healers) or lightning (spread) with one safe line through the centre, then an
// image's Cyclonic Break, rolled on its own. Turn of the Heavens then picks which element's halos are
// the large ones, which side they're on, and who each of the two images tethers. Fall of Faith tethers
// four different players, each in either element. Of the last three towers' six soakers each tower
// takes at least one.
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

    // The Halos of Flame are the large circles; otherwise those of Levin are.
    public bool TurnFire { get; }
    public bool LargeCirclesEast { get; }
    public PartyRole BoundFromEast { get; }
    public PartyRole BoundFromWest { get; }

    // In the order they go off.
    public IReadOnlyList<FaithTether> FaithTethers { get; }

    // The line before the towers knocks away; otherwise it widens.
    public bool TowersKnockback { get; }
    public bool TowersEast { get; }
    // North to south.
    public IReadOnlyList<int> TowerSoakers { get; }

    public static readonly IReadOnlyList<IReadOnlyList<int>> SoakPatterns =
        [[1, 1, 4], [1, 4, 1], [4, 1, 1], [1, 2, 3], [1, 3, 2], [2, 1, 3], [2, 3, 1], [3, 1, 2], [3, 2, 1], [2, 2, 2]];

    public FruP1FatebreakerState(Rng rng, FruP1FatebreakerStateOverrides overrides, PartyRole playerRole)
    {
        OpenerPairs = overrides.OpenerPairs ?? rng.NextBool();
        UtopianStacks = (overrides.UtopianStacks ?? rng.NextBool()) && !RaiseDrill.Armed;
        StacksOnTanks = overrides.StacksOnTanks ?? rng.NextBool();
        SafeLine = overrides.SafeLine ?? rng.Next(4);
        RaisedImages = Enumerable.Range(0, 4).Where(line => line != SafeLine).Select(line => rng.NextBool() ? line : line + 4).ToList();
        ImagePairs = overrides.ImagePairs ?? rng.NextBool();

        TurnFire = overrides.TurnFire ?? rng.NextBool();
        LargeCirclesEast = overrides.SafeSideWest ?? rng.NextBool();
        var bound = rng.Shuffle(Enum.GetValues<PartyRole>()).ToList();
        if (overrides.PlayerTether is { } forced) PlacePlayer(bound, playerRole, forced switch
        {
            FruP1PlayerTether.Long => 0,
            FruP1PlayerTether.Short => 1,
            _ => null,
        });
        (BoundFromEast, BoundFromWest) = LargeCirclesEast ? (bound[0], bound[1]) : (bound[1], bound[0]);

        bool?[] fires = [overrides.FaithFire1, overrides.FaithFire2, overrides.FaithFire3, overrides.FaithFire4];
        var holders = rng.Shuffle(Enum.GetValues<PartyRole>()).ToList();
        if (overrides.PlayerFaithTether is { } faith)
            PlacePlayer(holders, playerRole, faith == FruP1PlayerFaithTether.None ? null : (int)faith - 1, slots: fires.Length);
        FaithTethers = fires.Select((fire, i) => new FaithTether(holders[i], fire ?? rng.NextBool())).ToList();

        TowersKnockback = overrides.TowersKnockback ?? rng.NextBool();
        TowersEast = overrides.TowersEast ?? rng.NextBool();
        TowerSoakers = SoakPatterns[overrides.SoakPattern ?? rng.Next(SoakPatterns.Count)];
    }

    // Swaps the player into `slot`, or out of the first `slots` for null.
    private static void PlacePlayer(List<PartyRole> order, PartyRole player, int? slot, int slots = 2)
    {
        var from = order.IndexOf(player);
        var to = slot ?? (from < slots ? order.Count - 1 : from);
        (order[from], order[to]) = (order[to], order[from]);
    }

    public bool IsBound(PartyRole role) => role == BoundFromEast || role == BoundFromWest;

    // The tether that crosses the arena, seen from the small circles' side.
    public PartyRole LongTether => LargeCirclesEast ? BoundFromEast : BoundFromWest;
    public PartyRole ShortTether => LargeCirclesEast ? BoundFromWest : BoundFromEast;

    public bool TakesUtopianHit(PartyRole role)
        => !UtopianStacks || (StacksOnTanks ? role.IsTank() : role is PartyRole.RegenHealer or PartyRole.ShieldHealer);

    // Octants clockwise from north.
    public static Vector3 Point(float octant, float radius)
        => new(MathF.Sin(octant * MathF.PI / 4) * radius, 0, -MathF.Cos(octant * MathF.PI / 4) * radius);
}
