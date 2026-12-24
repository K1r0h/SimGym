namespace AnoMech.Core.Game.Ai;

public enum BotMovement
{
    // Exactly what the strat says, on the frame it says it.
    Perfect,
    // Late, off the spot and off the straight line, but never enough to fail the mechanic.
    Human,
    // Sloppier still, with the odd real mistake.
    Messy,
}
