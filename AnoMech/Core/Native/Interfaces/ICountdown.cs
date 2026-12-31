namespace AnoMech.Core.Native.Interfaces;

// The game's own pull countdown, shown on this client only.
public interface ICountdown
{
    void Start(float seconds);
    void Stop();

    // Every frame while it runs: keeps back the game's own "Battle commencing in 10 seconds!". That waits in line behind the
    // duty's opening texts and comes seconds late, unlike the big numbers.
    void HoldBackTexts();
}
