using AnoMech.Core.Game;
using static AnoMech.Scenarios.Fru.FruConstants;

namespace AnoMech.Scenarios.Fru;

// The bosses' HP and what each phase's enrage asks. Phases 2 and 3 end at a share of the boss's HP, not at a kill.
internal static class FruDamageChecks
{
    public const double FatebreakerHealth = 22_289_071;
    public const double UsurperHealth = 25_151_231;
    public const double CrystalOfLightHealth = 1_628_795;
    public const double IceVeilHealth = 2_513_805;
    public const double OracleHealth = 30_909_445;
    public const double P4BossHealth = 11_943_869;
    public const double PandoraHealth = 48_541_857;

    public const float UsurperLeaves = 0.2f;
    public const float OracleLeaves = 0.2f;
    // The script ends those phases, not the damage: they lose HP down to here until it does. UNVERIFIED: that they can't be
    // killed; the strongest parties leave the Usurper 7%, the Oracle 9% and the veil 20%.
    public const float Holds = 0.01f;
    // UNVERIFIED: Gaia breaks the veil once it is about this far down; above it, only its HP running out does.
    public const float VeilBreaks = 0.5f;

    // From an enrage's cast to what it does to whoever is too slow.
    public const float EnrageLandsAfter = 9.97f;
    public const float ParadiseLostLandsAfter = 21.5f;

    // 2% over the average party, or an average Dragoon misses it by a hair.
    public static readonly PhaseCheck P1 = new("Phase 1", ActionId.BurnishedGloryEnrage, 2.85f,
        [20416, 20410, 15131, 13320, 35174, 34588, 28870, 32786], HitsFrom: -2.9f);

    public static readonly PhaseCheck P2 = new("Phase 2", ActionId.AbsoluteZeroEnrage, 3.1f,
        [20260, 18923, 12078, 10729, 33777, 29983, 22951, 28401]);

    public static readonly PhaseCheck Intermission = new("Intermission", ActionId.EndlessIceAge, 0f,
        [19299, 19222, 15620, 11608, 37996, 33458, 26671, 31316]);

    public static readonly PhaseCheck P3 = new("Phase 3", ActionId.MemorysEndEnrage, 2.3f,
        [18733, 18200, 9686, 8217, 32624, 32247, 20737, 24568]);

    public static readonly PhaseCheck P4 = new("Phase 4", ActionId.AbsoluteZeroP4, 3f,
        [21675, 23449, 11703, 10640, 40731, 34428, 28872, 34187]);

    // UNVERIFIED: the average of Phases 1 to 4. No party that lived through the whole phase has been measured, and
    // the opening minutes that were came out about a seventh lower, which would not beat her.
    // Then 2% more, as in P1.
    public static readonly PhaseCheck P5 = new("Phase 5", ActionId.ParadiseLost, 2.7f,
        [20480, 20431, 12106, 10665, 35955, 33270, 25383, 30037]);
}
