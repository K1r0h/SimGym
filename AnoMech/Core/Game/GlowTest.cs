namespace AnoMech.Core.Game;

// For finding the glow a raise starts with: /simgym glow plays the next candidate on the player, by eye.
internal static class GlowTest
{
    // ActionTimeline rows.
    private static readonly (ushort Timeline, string Name)[] Candidates =
    [
        (6118, "revive"), (140, "warp start"), (3709, "warp start 2"), (7739, "warp start 3"), (7740, "warp start, no motion"),
        (8488, "return warp"), (10923, "raise start"),
    ];

    private const float Lasts = 3f;
    private static int next;

    public static string Play()
    {
        if (Plugin.Game?.Player is not { Dead: false } player || Plugin.Game.World.Map.IsInInstance != true) return "[SimGym] Only in SimGym, and alive.";
        var number = next % Candidates.Length;
        next++;
        player.PlayActionTimeline(Candidates[number].Timeline);
        // Some end with the character gone, as they would before a teleport.
        Plugin.Game.World.Events.AddLasting(Judging.None, Lasts, () => { if (!player.Dead) player.ActorControl.ZoneIn(); });
        return $"[SimGym] Glow {number + 1} of {Candidates.Length}: {Candidates[number].Name}";
    }
}
