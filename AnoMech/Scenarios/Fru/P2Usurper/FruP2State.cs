using System.Collections.Generic;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Party;
using AnoMech.Scenarios.Fru.P2DiamondDust;
using AnoMech.Scenarios.Fru.P2LightRampant;
using AnoMech.Scenarios.Fru.P2MirrorMirror;

namespace AnoMech.Scenarios.Fru.P2Usurper;

// Every roll of a full P2: those of its mechanics and of the intermission, and whom Hallowed Ray is aimed at.
public sealed class FruP2State(Rng rng, PartyRole playerRole, FruP2StateOverrides overrides, IReadOnlyList<PartyRole>? chainRing = null)
{
    public PartyRole HallowedRayTarget { get; } = overrides.HallowedRayTarget ?? rng.NextRole();
    public FruP2DiamondDustState DiamondDust { get; } = new(rng, overrides.DiamondDust);
    public FruP2MirrorMirrorState MirrorMirror { get; } = new(rng, overrides.MirrorMirror);
    public FruP2IntermissionState Intermission { get; } = new(rng, overrides.Intermission);
    public FruP2LightRampantState LightRampant { get; } = new(rng, playerRole, overrides.LightRampant, chainRing);
}
