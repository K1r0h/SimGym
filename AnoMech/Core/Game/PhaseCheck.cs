using System;
using System.Collections.Generic;

namespace AnoMech.Core.Game;

// What a phase's enrage asks of the party.
// Rates: the damage per second of an average player in each seat (PartyRole order), alive and with something to hit.
// KillsAfter: from the moment the enrage is decided to the deaths. HitsFrom: when the party's first hits land on
// the phase's clock; a run that begins later is given what an average party did until then.
public sealed record PhaseCheck(string Name, uint EnrageActionId, float KillsAfter, IReadOnlyList<float> Rates, float HitsFrom = 0f);

// Percent: met, what the party did beyond what was needed, as a share of it. Left: missed, what every boss still had.
public sealed record CheckResult(string Phase, bool Met, float Percent, string Left, double OwnDamage, float OwnShare, bool OwnIsAverage)
{
    public string Describe()
    {
        var own = OwnIsAverage
            ? "You counted as an average player."
            : FormattableString.Invariant($"You did {OwnDamage / 1e6:F2}M ({100 * OwnShare:F0}%).");
        var outcome = !Met ? $"missed: {Left}."
            : Percent < 0.05f ? "met, just in time."
            : FormattableString.Invariant($"met with {Percent:F1}% to spare.");
        return $"{Phase} damage check {outcome} {own}";
    }
}
