using System.Numerics;
using AnoMech.Core.Game;
using AnoMech.Core.SimObjects;

namespace AnoMech.Core.UserActions;

// What a player's action draws on the ground: the server spawns an area object owned by the caster, whose id is a VFX
// row. The ids from logs.
internal static class GroundCircles
{
    public const uint LeyLines = 377, StarryMuse = 1759, SacredSoil = 1770, Asylum = 1771, SaltedEarth = 380, Doton = 194,
        Slipstream = 691, Hellsgate = 1219, Improvisation = 714, CollectiveUnconscious = 379;

    // radius: the packet's own, by which the client scales the effect (at 1 they came out tiny).
    public static SimEventObject? Place(uint vfx, Vector3 at, float radius, SimCharacter owner)
        => Plugin.Game?.World.SpawnEventObject(new EventObjectSpawnConfig
        {
            ObjectKind = EventObjectSpawnConfig.Area,
            EObjId = vfx,
            OwnerId = owner.EntityId,
            Radius = radius,
            Placement = new Placement(at, 0f),
        });
}
