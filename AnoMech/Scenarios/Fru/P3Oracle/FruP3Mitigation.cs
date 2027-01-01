using System;
using AnoMech.Core.Game.Ai;
using AnoMech.Core.Game.Party;
using AnoMech.Core.UserActions;

namespace AnoMech.Scenarios.Fru.P3Oracle;

// What the standard party's bots press for each other, on the clock of a full P3, by the same mit sheet as FruP2Mitigation, and
// when there is time to be raised.
internal static class FruP3Mitigation
{
    private const uint Reprisal = 7535, Feint = 7549, Addle = 7560, Troubadour = 7405;
    private const uint ShakeItOff = 7388, DivineVeil = 3540, Holmgang = 43;
    private const uint Rampart = 7531, ThrillOfBattle = 40, Damnation = 36923, Bloodwhetting = 25751, NascentFlash = 16464;
    private const uint Guardian = 36920, Bulwark = 22, HolySheltron = 25746, Intervention = 7382;
    private const uint Plenary = 7433, Temperance = 16536, MedicaIII = 37010, DivineBenison = 7432;
    private const uint SacredSoil = 188, FeyIllumination = 16538, Concitation = 37013, Expedient = 25868;
    private const uint Recitation = 16542, Adloquium = 185, DeploymentTactics = 3585;

    private static readonly PlannedMitigation[] Party =
    [
        // Ultimate Relativity, on the heels of Hell's Judgment
        new(16f, JobId.Warrior, Reprisal),
        new(16f, JobId.Dragoon, Feint),
        new(16f, JobId.BlackMage, Addle),
        new(17f, JobId.Scholar, SacredSoil),
        new(18f, JobId.Warrior, ShakeItOff),
        new(18f, JobId.WhiteMage, Plenary),
        new(20f, JobId.Scholar, Concitation),

        // Its three sets
        new(27f, JobId.Scholar, Recitation),
        new(27.3f, JobId.Scholar, Adloquium),
        new(27.9f, JobId.Scholar, DeploymentTactics),
        new(29f, JobId.WhiteMage, MedicaIII),
        new(31f, JobId.WhiteMage, Temperance),
        new(33f, JobId.Bard, Troubadour),
        new(43f, JobId.Scholar, FeyIllumination),
        new(47f, JobId.Scholar, SacredSoil),
        new(49f, JobId.WhiteMage, MedicaIII),
        new(53f, JobId.Paladin, Reprisal),

        // Shell Crusher and Shockwave Pulsar
        new(68.5f, JobId.Scholar, Concitation),
        new(69.5f, JobId.Monk, Feint),
        new(70f, JobId.Paladin, DivineVeil),
        new(74f, JobId.WhiteMage, MedicaIII),
        new(76f, JobId.Warrior, Reprisal),
        new(77f, JobId.Scholar, Concitation),
        new(77.5f, JobId.Scholar, SacredSoil),
        new(78f, JobId.WhiteMage, Plenary),

        // Dark Water, the first
        // JP's groups go to opposite edges for it, one of them out of the healers' reach: shield and regen before that.
        new(104f, JobId.Scholar, Concitation),
        new(106f, JobId.WhiteMage, MedicaIII),
        new(113f, JobId.Scholar, SacredSoil),
        new(117f, JobId.Scholar, Concitation),

        // Dark Eruption, and the second Dark Water after it. The shield goes up before the lights send the groups apart.
        new(119.3f, JobId.Scholar, Recitation),
        new(119.6f, JobId.Scholar, Adloquium),
        new(120.2f, JobId.Scholar, DeploymentTactics),
        new(120.3f, JobId.Scholar, Expedient),
        new(120f, JobId.WhiteMage, MedicaIII),
        new(127f, JobId.Paladin, Reprisal),
        new(127f, JobId.WhiteMage, MedicaIII),

        // The third, and Shockwave Pulsar
        new(144.5f, JobId.Scholar, SacredSoil),
        new(145f, JobId.WhiteMage, MedicaIII),
        new(146f, JobId.Scholar, Concitation),
        new(146.5f, JobId.WhiteMage, Plenary),
        new(147f, JobId.Warrior, ShakeItOff),

        // Memory's End. These reach back to the Pulsar too.
        new(148.3f, JobId.Warrior, Reprisal),
        new(148.3f, JobId.Dragoon, Feint),
        new(148.3f, JobId.BlackMage, Addle),
        new(148.3f, JobId.Bard, Troubadour),
        new(157f, JobId.WhiteMage, Temperance),
        new(158f, JobId.Scholar, Concitation),
        new(160f, JobId.Paladin, DivineVeil),
    ];

    private static readonly PlannedMitigation[] BlackHalo =
    [
        new(85f, JobId.Warrior, Rampart, IfHolding: true),
        new(85f, JobId.Warrior, Damnation, IfHolding: true),
        new(85.5f, JobId.Warrior, ThrillOfBattle, IfHolding: true),
        new(86f, JobId.Warrior, Bloodwhetting, IfHolding: true),
        new(86f, JobId.Paladin, Intervention, OnTank: true, IfNotHolding: true),
        new(85f, JobId.Paladin, Rampart, IfHolding: true),
        new(85f, JobId.Paladin, Guardian, IfHolding: true),
        new(85.5f, JobId.Paladin, Bulwark, IfHolding: true),
        new(86f, JobId.Paladin, HolySheltron, IfHolding: true),
        new(86f, JobId.Warrior, NascentFlash, OnTank: true, IfNotHolding: true),
        new(85f, JobId.WhiteMage, DivineBenison, OnTank: true),
        // JP and LPDU share it between the tanks.
        new(86.5f, JobId.Paladin, HolySheltron, IfNotHolding: true),
        new(86.5f, JobId.Warrior, Bloodwhetting, IfNotHolding: true),
        new(84.5f, JobId.Scholar, Concitation),
    ];

    // For the tank who baits it, holding her or not. Warrior: the rest is still down from Black Halo.
    private static readonly PlannedMitigation[] DarkestDance =
    [
        new(133.5f, JobId.Warrior, Holmgang, IfHolding: true),
        new(133.5f, JobId.Paladin, Guardian, IfHolding: true),
        new(133.5f, JobId.Paladin, Rampart, IfHolding: true),
        new(134f, JobId.Paladin, Bulwark, IfHolding: true),
        new(135f, JobId.Paladin, HolySheltron, IfHolding: true),
        new(134.5f, JobId.Warrior, NascentFlash, OnTank: true, IfNotHolding: true),
        new(134.5f, JobId.Paladin, Intervention, OnTank: true, IfNotHolding: true),
        new(134f, JobId.WhiteMage, DivineBenison, OnTank: true),
    ];

    // After Black Halo, and after Memory's End.
    private static readonly float[] Gaps = [89.6f, 164.3f];

    // dancer: the tank the strat has bait Darkest Dance.
    public static void Schedule(FruP3Stage stage, PartyRole dancer, float startsAt = 0f, float until = float.PositiveInfinity)
    {
        PlannedMitigation[] Before(PlannedMitigation[] plan) => Array.FindAll(plan, press => press.At < until);
        BotMitigation.Schedule(stage.World, startsAt, Before(Party), () => stage.Oracle, () => stage.Hold.Tank);
        BotMitigation.Schedule(stage.World, startsAt, Before(BlackHalo), () => stage.Oracle, () => stage.Hold.Tank);
        BotMitigation.Schedule(stage.World, startsAt, Before(DarkestDance), () => stage.Oracle, () => stage.Living(dancer) ?? stage.Hold.Tank);
        foreach (var gap in Gaps)
            if (gap > startsAt && gap < until) stage.World.Raises.Gap(gap - startsAt, FruConstants.Geometry.ArenaRadius);
    }

    // LPDU has the main tank bait it.
    public static PartyRole Dancer(int? strat) => strat == 2 ? PartyRole.MainTank : PartyRole.OffTank;
}
