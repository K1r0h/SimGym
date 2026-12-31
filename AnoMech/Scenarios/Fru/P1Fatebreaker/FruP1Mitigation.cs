using AnoMech.Core.Game.Ai;
using AnoMech.Core.UserActions;

namespace AnoMech.Scenarios.Fru.P1Fatebreaker;

// What the standard party's bots press for each other, on the phase's clock, placed as in FRU kills.
internal static class FruP1Mitigation
{
    private const uint Reprisal = 7535, Feint = 7549, Addle = 7560, Troubadour = 7405;
    private const uint ShakeItOff = 7388, DivineVeil = 3540;
    private const uint Temperance = 16536, SacredSoil = 188, FeyIllumination = 16538, Concitation = 37013;

    private const uint Rampart = 7531, Damnation = 36923, Bloodwhetting = 25751, Holmgang = 43, Guardian = 36920, HolySheltron = 25746;
    private const uint Aquaveil = 25861, DivineBenison = 7432;
    private const ushort PowderMark = 4166;

    public static readonly PlannedMitigation[] Plan =
    [
        // Cyclonic Break, then the pairs or the spread
        new(9f, JobId.Warrior, Reprisal),
        new(9.5f, JobId.Dragoon, Feint),
        new(10.5f, JobId.Warrior, ShakeItOff),
        new(10.5f, JobId.Paladin, DivineVeil),

        // Powder Mark Trail; Rampart is still up as it explodes
        new(19.5f, JobId.Warrior, Rampart),
        new(20f, JobId.Warrior, Damnation, IfHolding: true),
        new(20.5f, JobId.Warrior, Bloodwhetting, IfHolding: true),
        new(19.8f, JobId.WhiteMage, DivineBenison, OnTank: true),
        new(20.6f, JobId.WhiteMage, Aquaveil, OnTank: true),
        // Before they spread for Utopian Sky, out of its reach; the marked tank gets one more
        new(29f, JobId.Scholar, Concitation),
        new(35f, JobId.WhiteMage, DivineBenison, OnHolderOf: PowderMark),
        new(36.5f, JobId.Paladin, Rampart),
        new(37f, JobId.Paladin, HolySheltron),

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
        new(125f, JobId.WhiteMage, DivineBenison, OnTank: true),
        new(125.5f, JobId.Warrior, Holmgang, IfHolding: true),
        new(125.5f, JobId.Paladin, Guardian, IfHolding: true),
        new(126.2f, JobId.Paladin, HolySheltron, IfHolding: true),
        new(126.5f, JobId.Warrior, Rampart),
        new(126.5f, JobId.Paladin, Rampart),

        // It explodes during the towers
        new(136.5f, JobId.Scholar, SacredSoil),
        new(141.5f, JobId.Scholar, Concitation),
        new(142f, JobId.Warrior, Damnation),
        new(142.3f, JobId.WhiteMage, DivineBenison, OnTank: true),
        new(142.5f, JobId.Paladin, HolySheltron),
    ];
}
