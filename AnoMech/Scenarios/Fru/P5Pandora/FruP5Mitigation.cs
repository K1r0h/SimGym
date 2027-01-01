using System;
using System.Linq;
using AnoMech.Core.Game.Ai;
using AnoMech.Core.Game.Party;
using AnoMech.Core.SimObjects;
using AnoMech.Core.UserActions;

namespace AnoMech.Scenarios.Fru.P5Pandora;

// What the standard party's bots press for each other, on the clock of a full P5, by the same mit sheet as FruP2Mitigation, and
// when there is time to be raised. The tank limit break for Pandora's Box is FruP5Ai's.
internal static class FruP5Mitigation
{
    private const uint Reprisal = 7535, Feint = 7549, Addle = 7560, Troubadour = 7405;
    private const uint ShakeItOff = 7388, DivineVeil = 3540, Holmgang = 43, HallowedGround = 30;
    private const uint Rampart = 7531, ThrillOfBattle = 40, Damnation = 36923, Bloodwhetting = 25751, NascentFlash = 16464;
    private const uint Guardian = 36920, Bulwark = 22, HolySheltron = 25746, Intervention = 7382;
    private const uint Plenary = 7433, Temperance = 16536, MedicaIII = 37010, DivineBenison = 7432, Aquaveil = 25861;
    private const uint SacredSoil = 188, FeyIllumination = 16538, Concitation = 37013, Expedient = 25868;
    private const uint Recitation = 16542, Adloquium = 185, DeploymentTactics = 3585;

    private static readonly PlannedMitigation[] Party =
    [
        // Fulgent Blade
        new(8f, JobId.WhiteMage, MedicaIII),
        new(9f, JobId.Scholar, Concitation),
        new(11f, JobId.Scholar, SacredSoil),
        new(12f, JobId.Warrior, Reprisal),
        new(12f, JobId.Dragoon, Feint),
        new(12f, JobId.WhiteMage, Plenary),
        new(12.5f, JobId.Scholar, Concitation),

        // Akh Morn
        new(33f, JobId.Scholar, Recitation),
        new(33.3f, JobId.Scholar, Adloquium),
        new(33.9f, JobId.Scholar, DeploymentTactics),
        new(36f, JobId.Warrior, ShakeItOff),
        new(37f, JobId.Paladin, Reprisal),
        new(37f, JobId.Monk, Feint),
        new(37f, JobId.BlackMage, Addle),
        new(37f, JobId.WhiteMage, MedicaIII),
        new(41f, JobId.Scholar, SacredSoil),

        // Paradise Regained
        new(56f, JobId.Scholar, Concitation),
        new(57f, JobId.WhiteMage, MedicaIII),

        // Polarizing Strikes, all four
        new(72.5f, JobId.WhiteMage, Temperance),
        new(73f, JobId.Scholar, FeyIllumination),
        new(75.5f, JobId.Scholar, Expedient),
        new(77f, JobId.WhiteMage, MedicaIII),
        new(78f, JobId.Scholar, Concitation),
        new(79f, JobId.Paladin, DivineVeil),
        new(80f, JobId.Warrior, Reprisal),
        new(81f, JobId.Scholar, SacredSoil),
        new(84f, JobId.Scholar, Concitation),
        new(84.5f, JobId.Bard, Troubadour),
        new(88.8f, JobId.Scholar, Concitation),
        new(89f, JobId.WhiteMage, MedicaIII),
        new(93.4f, JobId.Scholar, Concitation),

        // Pandora's Box and the second Fulgent Blade, which the 15 s ones reach both of
        new(111f, JobId.WhiteMage, MedicaIII),
        new(112f, JobId.Scholar, Concitation),
        new(114f, JobId.Paladin, Reprisal),
        new(114f, JobId.Dragoon, Feint),
        new(114f, JobId.Scholar, SacredSoil),
        new(119.5f, JobId.WhiteMage, MedicaIII),
        new(124f, JobId.Scholar, Concitation),
        new(125f, JobId.WhiteMage, Plenary),

        // The second Akh Morn
        new(146f, JobId.Scholar, Recitation),
        new(146.3f, JobId.Scholar, Adloquium),
        new(146.9f, JobId.Scholar, DeploymentTactics),
        new(149.5f, JobId.Warrior, ShakeItOff),
        new(150f, JobId.WhiteMage, MedicaIII),
        new(151f, JobId.Scholar, SacredSoil),
        new(151.5f, JobId.Warrior, Reprisal),
        new(151.5f, JobId.Monk, Feint),
        new(151.5f, JobId.BlackMage, Addle),

        // The second Paradise Regained
        new(173f, JobId.Scholar, Concitation),
        new(174f, JobId.WhiteMage, MedicaIII),
        new(181f, JobId.Scholar, SacredSoil),

        // The second Polarizing Strikes
        new(184f, JobId.Paladin, Reprisal),
        new(189f, JobId.WhiteMage, MedicaIII),
        new(190f, JobId.Scholar, Concitation),
        new(191f, JobId.Paladin, DivineVeil),
        new(192.5f, JobId.WhiteMage, Temperance),
        new(193f, JobId.Scholar, FeyIllumination),
        new(195.5f, JobId.Scholar, Expedient),
        new(196f, JobId.Scholar, Concitation),
        new(197f, JobId.Bard, Troubadour),
        new(200.8f, JobId.Scholar, Concitation),
        new(201f, JobId.WhiteMage, MedicaIII),
        new(205.4f, JobId.Scholar, Concitation),

        // The third Fulgent Blade
        new(211f, JobId.Scholar, SacredSoil),
        new(211.5f, JobId.WhiteMage, MedicaIII),
        new(211.8f, JobId.Warrior, Reprisal),
        new(213f, JobId.Scholar, Concitation),
        new(215f, JobId.WhiteMage, Plenary),
        new(215f, JobId.Dragoon, Feint),

        // The third Akh Morn
        new(237.5f, JobId.Scholar, Recitation),
        new(237.8f, JobId.Scholar, Adloquium),
        new(238.4f, JobId.Scholar, DeploymentTactics),
        new(240.5f, JobId.Warrior, ShakeItOff),
        new(241f, JobId.WhiteMage, MedicaIII),
        new(242f, JobId.Scholar, SacredSoil),
        new(244f, JobId.Paladin, Reprisal),
        new(242f, JobId.Monk, Feint),
        new(242f, JobId.BlackMage, Addle),
    ];

    // Each tank takes a wing and the other's buster, 3.6 s apart: the Warrior's invulnerability for the first, the Paladin's for
    // the second, and everything the other has.
    private static readonly PlannedMitigation[] Wings =
    [
        new(59f, JobId.Warrior, Holmgang),
        new(58.5f, JobId.Paladin, Rampart),
        new(58.7f, JobId.Paladin, Guardian),
        new(59f, JobId.Paladin, Bulwark),
        new(60.4f, JobId.Paladin, HolySheltron),

        new(176f, JobId.Paladin, HallowedGround),
        new(175.5f, JobId.Warrior, Rampart),
        new(175.7f, JobId.Warrior, Damnation),
        new(176.5f, JobId.Warrior, ThrillOfBattle),
        new(177.4f, JobId.Warrior, Bloodwhetting),
    ];

    private static readonly PlannedMitigation[] OnPaladin =
    [
        new(58f, JobId.WhiteMage, DivineBenison, OnTank: true),
        new(58.5f, JobId.WhiteMage, Aquaveil, OnTank: true),
        new(61.3f, JobId.Warrior, NascentFlash, OnTank: true),
    ];

    private static readonly PlannedMitigation[] OnWarrior =
    [
        new(175f, JobId.WhiteMage, DivineBenison, OnTank: true),
        new(175.5f, JobId.WhiteMage, Aquaveil, OnTank: true),
        new(178.5f, JobId.Paladin, Intervention, OnTank: true),
    ];

    // After Akh Morn, after Polarizing Strikes, and after the second Akh Morn.
    private static readonly float[] Gaps = [43.2f, 97.9f, 156.2f];

    public static void Schedule(FruP5Stage stage, float startsAt = 0f, float until = float.PositiveInfinity)
    {
        void Plan(PlannedMitigation[] plan, Func<SimCharacter?> tank)
            => BotMitigation.Schedule(stage.World, startsAt, Array.FindAll(plan, press => press.At < until), () => stage.Pandora, tank);
        Plan(Party, () => stage.Hold.Tank);
        Plan(Wings, () => stage.Hold.Tank);
        Plan(OnPaladin, () => TankOtherThan(stage, JobId.Warrior));
        Plan(OnWarrior, () => TankOtherThan(stage, JobId.Paladin));
        foreach (var gap in Gaps)
            if (gap > startsAt && gap < until) stage.World.Raises.Gap(gap - startsAt, FruConstants.Geometry.ArenaRadius);
    }

    private static SimCharacter? TankOtherThan(FruP5Stage stage, JobId job)
        => new[] { PartyRole.MainTank, PartyRole.OffTank }.Select(stage.Living)
            .FirstOrDefault(tank => tank is ISimPartyMember member && (JobId)member.ClassJob != job);
}
