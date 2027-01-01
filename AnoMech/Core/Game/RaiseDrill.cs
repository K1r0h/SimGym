namespace AnoMech.Core.Game;

// For tests: Utopian Sky in FRU P1 comes with lightning, and a bot walks into the player's.
internal static class RaiseDrill
{
    public static bool Armed { get; set; }

    // Early in FRU P1 a damage dealer bot fails Cyclonic Break.
    public static bool BotFails { get; set; }
}
