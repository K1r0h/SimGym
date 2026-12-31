using AnoMech.Core.Native.Interfaces;

namespace AnoMech.Tests;

internal sealed class FakeCountdown : ICountdown
{
    public float? Running { get; private set; }
    public int Starts { get; private set; }

    public void Start(float seconds)
    {
        Running = seconds;
        Starts++;
    }

    public void Stop() => Running = null;

    public int HeldBack { get; private set; }
    public void HoldBackTexts() => HeldBack++;
}
