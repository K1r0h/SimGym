namespace AnoMech.Core.Game;

// /simgym glow shows the raise's glow on the player, without dying for it.
internal static class GlowTest
{
    public static string Play()
    {
        if (Plugin.Game?.Player is not { Dead: false } player || Plugin.Game.World.Map.IsInInstance != true) return "[SimGym] Only in SimGym, and alive.";
        player.ActorControl.GlowForRaise();
        return "[SimGym] The raise's glow.";
    }
}
