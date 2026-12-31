using AnoMech.Core.Game.Ai;
using AnoMech.Core.UserActions;

namespace AnoMech.Scenarios.Fru.P1Fatebreaker;

// What the standard party's bots press for each other, on the phase's clock. The tanks go by a common static's mit sheet
// (Warrior and Paladin, either way round), the rest is placed as in FRU kills.
internal static class FruP1Mitigation
{
    private const uint Reprisal = 7535, Feint = 7549, Addle = 7560, Troubadour = 7405;
    private const uint ShakeItOff = 7388, DivineVeil = 3540;
    private const uint Temperance = 16536, SacredSoil = 188, FeyIllumination = 16538, Concitation = 37013;

    private const uint Rampart = 7531, Damnation = 36923, Bloodwhetting = 25751, Holmgang = 43, Guardian = 36920, HolySheltron = 25746;
    private const uint Aquaveil = 25861, DivineBenison = 7432;
    private const uint HallowedGround = 30, Bulwark = 22, ThrillOfBattle = 40, Intervention = 7382, NascentFlash = 16464;
    private const ushort PowderMark = 4166;

    public static readonly PlannedMitigation[] Plan =
    [
        // Cyclonic Break, then the pairs or the spread
        new(9f, JobId.Warrior, Reprisal),
        new(9.5f, JobId.Dragoon, Feint),
        new(10.5f, JobId.Warrior, ShakeItOff),

        // Powder Mark Trail
        new(19.6f, JobId.Warrior, Holmgang, IfHolding: true),
        new(19.6f, JobId.Paladin, HallowedGround, IfHolding: true),

        // It explodes on both tanks. The shield goes out before they spread for Utopian Sky, out of its reach.
        new(29f, JobId.Scholar, Concitation),
        new(35f, JobId.WhiteMage, DivineBenison, OnHolderOf: PowderMark),
        new(36.5f, JobId.Warrior, Rampart),
        new(36.7f, JobId.Warrior, ThrillOfBattle),
        new(37f, JobId.Warrior, Bloodwhetting),
        new(36.5f, JobId.Paladin, Rampart),
        new(36.8f, JobId.Paladin, Bulwark),
        new(37f, JobId.Paladin, HolySheltron),

        // Utopian Sky and the image's Cyclonic Break: nobody there to debuff
        new(45f, JobId.Scholar, Concitation),
        new(46.5f, JobId.Scholar, SacredSoil),

        // The lines' knockback or stacks, and Burnished Glory
        new(73.5f, JobId.Scholar, Concitation),
        new(75f, JobId.Scholar, SacredSoil),
        new(80f, JobId.Monk, Feint),
        new(80f, JobId.Warrior, Reprisal),
        new(80f, JobId.Paladin, DivineVeil),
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

        // Late: the forties cover the Glory too. The other tank provokes and helps.
        new(120f, JobId.Warrior, Damnation, IfHolding: true),
        new(120f, JobId.Paladin, Guardian, IfHolding: true),
        new(125f, JobId.WhiteMage, DivineBenison, OnTank: true),
        new(125.8f, JobId.WhiteMage, Aquaveil, OnTank: true),
        new(126.2f, JobId.Warrior, Bloodwhetting, IfHolding: true),
        new(126.2f, JobId.Paladin, HolySheltron, IfHolding: true),
        new(126.5f, JobId.Warrior, Rampart),
        new(126.5f, JobId.Paladin, Rampart),
        new(127f, JobId.Warrior, ThrillOfBattle, IfHolding: true),
        new(126.9f, JobId.Paladin, Bulwark, IfHolding: true),
        new(126.9f, JobId.Paladin, Intervention, OnTank: true, IfNotHolding: true),
        new(126.9f, JobId.Warrior, NascentFlash, OnTank: true, IfNotHolding: true),

        // It explodes during the towers: Rampart is still up
        new(136.5f, JobId.Scholar, SacredSoil),
        new(141.5f, JobId.Scholar, Concitation),
        new(142f, JobId.Warrior, Damnation, IfNotHolding: true),
        new(142f, JobId.Paladin, Guardian, IfNotHolding: true),
        new(142.3f, JobId.WhiteMage, DivineBenison, OnTank: true),
        new(142.5f, JobId.Paladin, Bulwark, IfNotHolding: true),
        new(142.8f, JobId.Paladin, HolySheltron, IfHolding: true),
        new(142.8f, JobId.Paladin, Intervention, OnTank: true, IfNotHolding: true),
    ];
}
