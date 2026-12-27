using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game.Party;
using AnoMech.Core.SimObjects;
using static AnoMech.Scenarios.Tea.TeaConstants;

namespace AnoMech.Scenarios.Tea.P1LivingLiquid;

// Per-run randomization: each tornado T on any of the eight 45° orientations, which two tornadoes
// Pressurize and which Embolus aims where, which two tether Drainage to which tank, and six
// Throttle targets, and how fast each doll comes down. The second Hand mechanic is decided live, by
// how far apart the bosses are.
public sealed class TeaP1LivingLiquidState
{
    public TeaP1LivingLiquidScenarioObjects Objects { get; } = new();
    public TornadoT FirstTornadoes { get; }
    public TornadoT SecondTornadoes { get; }
    public int FirstCalmTornado { get; }
    public int SecondCalmTornado { get; }
    public bool FirstHandOrbFromEarlier { get; }
    public bool SecondHandOrbFromEarlier { get; }
    public int UntetheredTornado { get; }
    public bool MainTankHoldsEarlierTether { get; }
    public IReadOnlyList<PartyRole> Throttled { get; }
    // Doll k's, by TeaP1LivingLiquidState.DollBearings[k].
    public IReadOnlyList<DollRoll> DollRolls { get; }

    // The model state Liquid Hand shows its tell with; 0 = none.
    public byte HandTell { get; set; }

    public static readonly float[] DollBearings = [337.5f, 247.5f, 157.5f, 67.5f];

    public TeaP1LivingLiquidState(Rng rng, TeaP1LivingLiquidStateOverrides overrides)
    {
        FirstTornadoes = new TornadoT(overrides.FirstTornadoesOpenSide ?? rng.NextInt(8) * 45);
        SecondTornadoes = new TornadoT(overrides.SecondTornadoesOpenSide ?? rng.NextInt(8) * 45);
        FirstCalmTornado = overrides.FirstCalmTornado ?? rng.NextInt(3);
        FirstHandOrbFromEarlier = overrides.FirstHandOrbFromEarlier ?? rng.NextBool();
        UntetheredTornado = overrides.UntetheredTornado ?? rng.NextInt(3);
        MainTankHoldsEarlierTether = overrides.MainTankHoldsEarlierTether ?? rng.NextBool();
        Throttled = overrides.Throttled ?? rng.Shuffle(PerRole.All).Take(6).ToList();
        SecondCalmTornado = overrides.SecondCalmTornado ?? rng.NextInt(3);
        SecondHandOrbFromEarlier = overrides.SecondHandOrbFromEarlier ?? rng.NextBool();
        DollRolls = DollBearings.Select(_ => overrides.DollRoll ?? new DollRoll(Percentile(rng), Percentile(rng), Percentile(rng), Percentile(rng))).ToList();
    }

    private static float Percentile(Rng rng) => 0.1f + 0.8f * rng.NextSingle();
}
