using AnoMech.Core.Game;
using static AnoMech.Scenarios.Tea.TeaConstants;

namespace AnoMech.Scenarios.Tea;

// The bosses' HP and what each phase's enrage asks.
internal static class TeaDamageChecks
{
    // Liquid Hand's full HP too: it splits off with half of what Living Liquid has left.
    public const double LivingLiquidHealth = 3_356_051;

    // Only Living Liquid has to die; Hand of Pain allows Liquid Hand this much more.
    public const float LiquidHandLeft = 0.049f;

    // UNVERIFIED: no party that saw this enrage was found. Its cast began about now going by how the casts before it are spaced.
    public const float P1EnrageAt = 137.0f;
    public const float P1EnrageLandsAfter = 4.3f;

    public static readonly PhaseCheck P1 = new("Phase 1", ActionId.CascadeEnrage, 1.6f,
        [2844, 2844, 2993, 2789, 4900, 4380, 3795, 4186]);
}
