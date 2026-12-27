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

    // UNVERIFIED: how soon after its cast it kills.
    public const float P1EnrageAt = 137.0f;
    public const float P1EnrageLandsAfter = 4.3f;

    // 83% of what parties do today, who skip the second Hand of Parting/Prayer: at this pace all of it comes.
    public static readonly PhaseCheck P1 = new("Phase 1", ActionId.CascadeEnrage, 1.6f,
        [2361, 2361, 2484, 2315, 4067, 3635, 3150, 3474]);

    public const double RobotHealth = 2_168_926;

    // UNVERIFIED: both robots' enrages as the sim has them; parties beat them before.
    public const float P2EnrageLandsAfter = 7.97f;

    // 90% of what parties do today, so Apocalyptic Ray and the Whirlwind after it still come.
    public static readonly PhaseCheck P2 = new("Phase 2", ActionId.FinalSentenceEnrage, 0.6f,
        [2457, 2273, 2461, 2039, 4371, 3941, 3646, 3977]);

    public const double AlexanderPrimeHealth = 3_180_181;
    // As they come back beside Alexander Prime.
    public const double SummonedRobotHealth = 433_785;
    // The party goes for Cruise Chaser and barely touches Brute Justice meanwhile.
    public const float CruiseChaserFirst = 0.9f;
    // UNVERIFIED: he can't be killed before the robots come back; the strongest parties leave him 6%.
    public const float AlexanderPrimeHolds = 0.01f;
    // What an average party leaves Inception with.
    public const float AlexanderPrimeAtWormhole = 0.72f;

    public static readonly PhaseCheck P3 = new("Phase 3", ActionId.DivineJudgmentEnrage, 10.75f,
        [2995, 2755, 2435, 2009, 5257, 4545, 4183, 4820]);

    public const double PerfectAlexanderHealth = 7_535_109;
    // What an average party has left before Temporal Interference.
    public const float PerfectAlexanderAtPrison = 0.12f;
    // What the jails cost the party by the enrage, as seconds of everybody's damage.
    public const float JailsCost = 12f;

    public static readonly PhaseCheck P4 = new("Phase 4", ActionId.TemporalPrison, 13.1f,
        [2644, 2425, 2405, 2096, 4787, 4103, 3793, 4259]);
}
