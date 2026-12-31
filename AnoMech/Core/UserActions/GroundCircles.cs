using System.Numerics;
using AnoMech.Core.Game;
using AnoMech.Core.SimObjects;

namespace AnoMech.Core.UserActions;

// What a player's action draws on the ground: the server spawns an area object owned by the caster, whose id is a VFX
// row. The ids from logs.
internal static class GroundCircles
{
    public const uint LeyLines = 377, StarryMuse = 1759, SacredSoil = 1770, Asylum = 1771;

    public static SimEventObject? Place(uint vfx, Vector3 at, SimCharacter owner)
        => Plugin.Game?.World.SpawnEventObject(new EventObjectSpawnConfig
        {
            ObjectKind = EventObjectSpawnConfig.Area,
            EObjId = vfx,
            OwnerId = owner.EntityId,
            Placement = new Placement(at, 0f),
        });

    // /simgym circles: all four around the player for ten seconds, for whoever has none of the jobs.
    public static string Show()
    {
        if (Plugin.Game?.Player is not { Dead: false } player || Plugin.Game.World.Map.IsInInstance != true) return "[SimGym] Only in SimGym, and alive.";
        var spot = 0;
        foreach (var vfx in new[] { LeyLines, StarryMuse, SacredSoil, Asylum })
        {
            var offset = new Vector3(spot % 2 == 0 ? -9f : 9f, 0f, spot < 2 ? -9f : 9f);
            spot++;
            if (Place(vfx, player.Position + offset, player) is { } drawn) Plugin.Game.World.Events.AddLasting(Judging.None, 10f, drawn.Despawn);
        }
        return "[SimGym] Northwest Ley Lines, northeast Starry Muse, southwest Sacred Soil, southeast Asylum, for 10 seconds.";
    }
}
