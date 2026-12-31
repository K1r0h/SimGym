using System.Collections.Generic;

namespace AnoMech.Core.Native.Interfaces;

// Somebody's enmity share, 0-100: the local player's on this enemy, or this party member's on the player's target.
public readonly record struct Hater(uint EntityId, byte Enmity);

// The server's Hater packet: the enemies that have the local player on their enmity list.
// The game fills UIState.Hater from it, and the _EnemyList addon (names, HP, cast bars) from that.
public interface IHaterList
{
    // Holds 32 entries; the rest are dropped.
    void Receive(IReadOnlyList<Hater> haters);

    // The entity the player has targeted, 0 for none.
    uint PlayerTarget { get; }

    // The party's enmity on the player's target, highest first; empty for none. UIState.Hate, from which the party list
    // takes its numbers (the order) and bars.
    void ReceiveParty(uint enemy, IReadOnlyList<Hater> party);
}
