using System;
using System.Numerics;
using AnoMech.Core.Game.Geometry;
using AnoMech.Core.Game.Party;
using AnoMech.Core.SimObjects;
using static AnoMech.Scenarios.Fru.FruConstants;

namespace AnoMech.Scenarios.Fru.P4CrystallizeTime;

// Anyone who steps in a puddle spends it, so the bots walk around the one a human player still needs.
internal sealed class PlayersPuddle
{
    // The puddle's own 1y, and some for a bot that cuts it close. The safe corner's spots are 1.7y from the nearest one.
    private const float KeepOut = 1.5f;

    private CircleObstacle? obstacle;

    // The world drops its obstacles with every run.
    public void Reset() => obstacle = null;

    public void Tick(SimWorld world, Func<PartyRole, Vector3?> puddleFor)
    {
        var at = Find(world, puddleFor);
        if (obstacle is { } old && at != old.Center)
        {
            world.Obstacles.Remove(old);
            obstacle = null;
        }
        if (at is { } center) obstacle ??= world.Obstacles.Add(new CircleObstacle(center, KeepOut));
    }

    private static Vector2? Find(SimWorld world, Func<PartyRole, Vector3?> puddleFor)
    {
        if (world.Party.Player is not { } player || !player.IsAlive() || world.Party.IsBotDriven(player) || !player.HasStatus(StatusId.Wyrmfang)) return null;
        return puddleFor(player.Role) is { } puddle ? new Vector2(puddle.X, puddle.Z) : null;
    }
}
