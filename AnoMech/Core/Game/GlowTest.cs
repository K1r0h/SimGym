namespace AnoMech.Core.Game;

// The glow a raise starts with. UNVERIFIED which one retail plays: /simgym glow plays the next candidate on the player, and raises
// use the one shown last.
internal static class GlowTest
{
    // ActionTimeline rows whose files carry an effect; the plain warp and revive ones have none.
    private static readonly (ushort Timeline, string Name)[] Candidates =
    [
        (10923, "raise start, the old number 7"), (5306, "player warp"), (8488, "return warp"), (6192, "forced warp"),
    ];

    private const float Lasts = 3f;
    private static int shown = -1;

    public static ushort Chosen => Candidates[int.Max(shown, 0)].Timeline;

    public static string Play()
    {
        if (Plugin.Game?.Player is not { Dead: false } player || Plugin.Game.World.Map.IsInInstance != true) return "[SimGym] Only in SimGym, and alive.";
        shown = (shown + 1) % Candidates.Length;
        player.PlayActionTimeline(Chosen);
        // Some end with the character gone, as they would before a teleport.
        Plugin.Game.World.Events.AddLasting(Judging.None, Lasts, () => { if (!player.Dead) player.ActorControl.ZoneIn(); });
        return $"[SimGym] Glow {shown + 1} of {Candidates.Length}: {Candidates[shown].Name}. Raises use this one now.";
    }
}
