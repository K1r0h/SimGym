using AnoMech.Core.Game.Ai;
using AnoMech.Core.UserActions;

namespace AnoMech.Scenarios.Fru.P1Fatebreaker;

// What the standard party's bots press for each other, on the phase's clock, placed as in FRU kills.
internal static class FruP1Mitigation
{
    private const uint Reprisal = 7535, Feint = 7549, Addle = 7560, Troubadour = 7405;
    private const uint ShakeItOff = 7388, DivineVeil = 3540;
    private const uint Temperance = 16536, SacredSoil = 188, FeyIllumination = 16538, Concitation = 37013;

    public static readonly PlannedMitigation[] Plan =
    [
        // Cyclonic Break, then the pairs or the spread
        new(9f, JobId.Warrior, Reprisal),
        new(9.5f, JobId.Dragoon, Feint),
        new(10.5f, JobId.Warrior, ShakeItOff),
        new(10.5f, JobId.Paladin, DivineVeil),

        // Utopian Sky and the image's Cyclonic Break: nobody there to debuff
        new(45f, JobId.Scholar, Concitation),
        new(46.5f, JobId.Scholar, SacredSoil),

        // The lines' knockback or stacks, and Burnished Glory
        new(73.5f, JobId.Scholar, Concitation),
        new(75f, JobId.Scholar, SacredSoil),
        new(80f, JobId.Monk, Feint),
        new(80f, JobId.Warrior, Reprisal),
        new(80.5f, JobId.BlackMage, Addle),
        new(80.5f, JobId.Scholar, FeyIllumination),

        // Fall of Faith: the images hit, so everything goes on the party
        new(101f, JobId.Scholar, Concitation),
        new(102f, JobId.WhiteMage, Temperance),
        new(102.5f, JobId.Bard, Troubadour),
        new(105f, JobId.Scholar, SacredSoil),

        // Burnished Glory and the second Powder Mark Trail
        new(115.5f, JobId.Paladin, Reprisal),
        new(115.5f, JobId.Dragoon, Feint),
        new(117f, JobId.Warrior, ShakeItOff),
    ];
}
