namespace AnoMech.Core.Game;

// A switch for trying the player's raise: Utopian Sky in FRU P1 comes with lightning, and a bot walks into the player's.
// Off after every start of the game. /simgym drill
internal static class RaiseDrill
{
    public static bool Armed { get; set; }

    // Early in FRU P1 a damage dealer bot fails Cyclonic Break. /simgym oops
    public static bool BotFails { get; set; }
}
