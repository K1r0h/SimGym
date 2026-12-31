using System.Numerics;
using AnoMech.Core.Game;
using AnoMech.Core.SimObjects;

namespace AnoMech.Core.UserActions;

// What a player's action draws on the ground: the server spawns an area object owned by the caster, whose id is a VFX
// row. The ids from logs.
internal static class GroundCircles
{
    public const uint LeyLines = 377, StarryMuse = 1759, SacredSoil = 1770, Asylum = 1771;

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

    private const float ShownFor = 5f;

    // /simgym circles: each in turn under the player, for whoever has none of the jobs.
    public static string Show()
    {
        if (Plugin.Game?.Player is not { Dead: false } player || Plugin.Game.World.Map.IsInInstance != true) return "[SimGym] Only in SimGym, and alive.";
        var events = Plugin.Game.World.Events;
        var at = player.Position;
        var wait = 0f;
        foreach (var (vfx, radius, name) in new[] { (LeyLines, 3f, "Ley Lines"), (StarryMuse, 8f, "Starry Muse"), (SacredSoil, 15f, "Sacred Soil"), (Asylum, 15f, "Asylum") })
        {
            events.AddLasting(Judging.None, wait, () =>
            {
                Plugin.ChatGui.Print($"[SimGym] {name}, {radius:F0} yalms");
                if (Place(vfx, at, radius, player) is { } drawn) events.AddLasting(Judging.None, ShownFor - 0.5f, drawn.Despawn);
            });
            wait += ShownFor;
        }
        return "[SimGym] Four circles where you stand, 5 seconds each.";
    }
}
