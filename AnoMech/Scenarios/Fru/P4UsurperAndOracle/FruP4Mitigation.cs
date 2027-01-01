using System;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game.Ai;
using AnoMech.Core.Game.Party;
using AnoMech.Core.SimObjects;
using AnoMech.Core.UserActions;

namespace AnoMech.Scenarios.Fru.P4UsurperAndOracle;

// What the standard party's bots press for each other, on the clock of a full P4, by the same mit sheet as FruP2Mitigation, and
// when there is time to be raised.
internal static class FruP4Mitigation
{
    private const uint Reprisal = 7535, Feint = 7549, Addle = 7560, Troubadour = 7405;
    private const uint ShakeItOff = 7388, DivineVeil = 3540, Holmgang = 43, HallowedGround = 30;
    private const uint Rampart = 7531, ThrillOfBattle = 40, Damnation = 36923, Bloodwhetting = 25751, NascentFlash = 16464;
    private const uint Guardian = 36920, Bulwark = 22, HolySheltron = 25746, Intervention = 7382;
    private const uint Plenary = 7433, Temperance = 16536, MedicaIII = 37010, DivineBenison = 7432, AfflatusRapture = 16534;
    private const uint SacredSoil = 188, FeyIllumination = 16538, Concitation = 37013, Expedient = 25868, Indomitability = 3583;
    private const uint Recitation = 16542, Adloquium = 185, DeploymentTactics = 3585;

    private static readonly PlannedMitigation[] Party =
    [
        // Darklit Dragonsong and its towers
        new(30.5f, JobId.WhiteMage, MedicaIII),
        new(33f, JobId.Scholar, Concitation),
        new(34.5f, JobId.Scholar, SacredSoil),
        new(36f, JobId.Scholar, Concitation),
        new(37f, JobId.Paladin, DivineVeil),
        new(37.5f, JobId.WhiteMage, Temperance),
        new(41f, JobId.WhiteMage, Plenary),
        new(41.5f, JobId.WhiteMage, MedicaIII),
        new(42.5f, JobId.Scholar, Concitation),
        new(47f, JobId.Scholar, FeyIllumination),

        // Akh Morn and Morn Afah
        new(66f, JobId.Scholar, Concitation),
        new(67f, JobId.WhiteMage, MedicaIII),
        new(72f, JobId.Scholar, SacredSoil),
        new(73f, JobId.Scholar, Concitation),
        new(73.5f, JobId.Bard, Troubadour),
        new(81f, JobId.WhiteMage, MedicaIII),
        new(82f, JobId.Scholar, Concitation),
        new(82.5f, JobId.WhiteMage, Plenary),

        // Crystallize Time
        new(95f, JobId.WhiteMage, MedicaIII),
        new(97f, JobId.Warrior, ShakeItOff),
        new(98f, JobId.Scholar, Concitation),
        new(102.5f, JobId.Scholar, Concitation),
        // After the Edge of Oblivion, which would eat it, and before the corners, out of the healers' reach.
        new(107.3f, JobId.Scholar, Recitation),
        new(107.6f, JobId.Scholar, Adloquium),
        new(108.2f, JobId.Scholar, DeploymentTactics),
        new(103.3f, JobId.WhiteMage, MedicaIII),
        new(108f, JobId.Scholar, SacredSoil),
        new(110.3f, JobId.Scholar, Expedient),
        new(112f, JobId.WhiteMage, MedicaIII),
        // Some take the water and the darkness 5 s apart.
        new(114f, JobId.Scholar, Indomitability),
        new(114.2f, JobId.WhiteMage, AfflatusRapture),
        new(115.8f, JobId.Scholar, Concitation),
        new(116.6f, JobId.WhiteMage, AfflatusRapture),

        // Hallowed Wings, before the stun
        new(138f, JobId.WhiteMage, MedicaIII),
        new(139.3f, JobId.Scholar, Concitation),
        new(140f, JobId.Scholar, SacredSoil),
        new(140.5f, JobId.Paladin, DivineVeil),

        // Akh Morn and Morn Afah again
        new(151f, JobId.WhiteMage, MedicaIII),
        new(152f, JobId.Scholar, Concitation),
        new(155.5f, JobId.Scholar, Concitation),
        new(157f, JobId.WhiteMage, Temperance),
        new(163.5f, JobId.Scholar, Concitation),
        new(164f, JobId.WhiteMage, Plenary),
        new(164f, JobId.Bard, Troubadour),
    ];

    // Each boss hits for herself. Reprisal reaches both where they stand together.
    private static readonly PlannedMitigation[] OnUsurper =
    [
        new(33f, JobId.Paladin, Reprisal),
        new(74.5f, JobId.Warrior, Reprisal),
        new(74.5f, JobId.Dragoon, Feint),
        new(156.5f, JobId.Warrior, Reprisal),
        new(164.5f, JobId.Dragoon, Feint),
    ];

    private static readonly PlannedMitigation[] OnOracle =
    [
        new(74.5f, JobId.Warrior, Reprisal),
        new(94f, JobId.Paladin, Reprisal),
        new(95f, JobId.Monk, Feint),
        new(95f, JobId.BlackMage, Addle),
        new(156.5f, JobId.Warrior, Reprisal),
        new(157.3f, JobId.Warrior, NascentFlash, OnTank: true, IfNotHolding: true),
    ];

    private static readonly PlannedMitigation[] Tanks =
    [
        // The first Akh Morn: both tanks share the Usurper's, or the main tank has it alone
        new(66f, JobId.Warrior, Rampart),   // early, to have it back for the second
        new(75f, JobId.Warrior, Bloodwhetting),
        new(74f, JobId.Paladin, Bulwark),
        new(75f, JobId.Paladin, HolySheltron),
        new(75.3f, JobId.Paladin, Intervention, OnTank: true, IfNotHolding: true),
        new(74f, JobId.WhiteMage, DivineBenison, OnTank: true),

        // Hallowed Wings, before the stun
        new(140f, JobId.Warrior, Damnation),
        new(140.6f, JobId.Warrior, ThrillOfBattle),
        new(140f, JobId.Paladin, Guardian),

        // The second Akh Morn. In JP the off tank has the Oracle's alone; 7-1 elsewhere leaves the main tank alone again.
        new(156.5f, JobId.Warrior, Rampart),
        new(157.3f, JobId.Paladin, Intervention, OnTank: true, IfNotHolding: true),
        new(156.5f, JobId.Paladin, Rampart),
        new(157f, JobId.Paladin, HolySheltron),
        new(157f, JobId.Warrior, Bloodwhetting),
    ];

    // Both of it, for whichever tank is out baiting it.
    private static readonly PlannedMitigation[] SomberDance =
    [
        new(61f, JobId.Warrior, Holmgang, IfHolding: true),
        new(61f, JobId.Paladin, HallowedGround, IfHolding: true),
    ];

    private static SimCharacter? FarthestTank(FruP4Stage stage)
        => new[] { PartyRole.MainTank, PartyRole.OffTank }.Select(stage.Living).OfType<SimCharacter>()
            .MaxBy(tank => stage.Oracle is { } oracle ? Vector3.DistanceSquared(tank.Position, oracle.Position) : 0f);

    // While she arrives, before Crystallize Time, and after the last Morn Afah.
    private static readonly float[] Gaps = [5f, 86.9f, 169.4f];

    public static void Schedule(FruP4Stage stage, float startsAt = 0f, float until = float.PositiveInfinity)
    {
        PlannedMitigation[] Before(PlannedMitigation[] plan) => Array.FindAll(plan, press => press.At < until);
        BotMitigation.Schedule(stage.World, startsAt, Before(Party), () => stage.Usurper, () => stage.UsurperHold.Tank);
        BotMitigation.Schedule(stage.World, startsAt, Before(Tanks), () => stage.Usurper, () => stage.UsurperHold.Tank);
        BotMitigation.Schedule(stage.World, startsAt, Before(OnUsurper), () => stage.Usurper, () => stage.UsurperHold.Tank);
        BotMitigation.Schedule(stage.World, startsAt, Before(OnOracle), () => stage.Oracle, () => stage.OracleHold.Tank);
        BotMitigation.Schedule(stage.World, startsAt, Before(SomberDance), () => stage.Oracle, () => FarthestTank(stage));
        foreach (var gap in Gaps)
            if (gap > startsAt && gap < until) stage.World.Raises.Gap(gap - startsAt, FruConstants.Geometry.ArenaRadius);
    }
}
