using AnoMech.Core.Game.Party;
using AnoMech.Scenarios.Fru.P2DiamondDust;
using AnoMech.Scenarios.Fru.P2LightRampant;
using AnoMech.Scenarios.Fru.P2MirrorMirror;

namespace AnoMech.Scenarios.Fru.P2Usurper;

// User-forced rolls for FruP2State; null leaves a field randomized.
public sealed class FruP2StateOverrides
{
    public PartyRole? HallowedRayTarget { get; set; }
    public FruP2DiamondDustStateOverrides DiamondDust { get; init; } = new();
    public FruP2MirrorMirrorStateOverrides MirrorMirror { get; init; } = new();
    public FruP2IntermissionStateOverrides Intermission { get; init; } = new();
    // Retail puts Banish's pairs on the DPS every time.
    public FruP2LightRampantStateOverrides LightRampant { get; init; } = new() { SupportPairs = false };
}
