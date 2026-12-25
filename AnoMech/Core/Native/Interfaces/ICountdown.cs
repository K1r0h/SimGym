namespace AnoMech.Core.Native.Interfaces;

// The game's own pull countdown, shown on this client only.
public interface ICountdown
{
    void Start(float seconds);
    void Stop();
}
