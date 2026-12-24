namespace AnoMech.Scenarios.Fru.P2MirrorMirror;

// User-forced rolls for FruP2MirrorMirrorState; null leaves a field randomized.
public sealed class FruP2MirrorMirrorStateOverrides
{
    // Clockwise from north.
    public int? BlueOctant { get; set; }
    // An index into FruP2MirrorMirrorState.RedPatterns.
    public int? RedPattern { get; set; }
    public bool? Pairs { get; set; }
}
