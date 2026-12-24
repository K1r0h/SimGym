namespace AnoMech.Scenarios.Fru.P2Usurper;

// User-forced rolls for FruP2IntermissionState; null leaves a field randomized.
public sealed class FruP2IntermissionStateOverrides
{
    // All four at once, on the intermission's clock.
    public float? LightFallsAt { get; set; }
}
