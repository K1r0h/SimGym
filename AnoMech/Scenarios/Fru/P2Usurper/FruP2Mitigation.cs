using System;
using AnoMech.Core.Game.Ai;
using AnoMech.Core.UserActions;

namespace AnoMech.Scenarios.Fru.P2Usurper;

// What the standard party's bots press for each other, on the clock of a full P2, by a common static's mit sheet (Tank 1 the
// Warrior, Tank 2 the Paladin, Melee 1 the Dragoon, Melee 2 the Monk), and when there is time to be raised.
internal static class FruP2Mitigation
{
    private const uint Reprisal = 7535, Feint = 7549, Addle = 7560, Troubadour = 7405;
    private const uint ShakeItOff = 7388, DivineVeil = 3540, Holmgang = 43, HallowedGround = 30;
    private const uint Rampart = 7531, ThrillOfBattle = 40, Bloodwhetting = 25751, Bulwark = 22, HolySheltron = 25746;
    private const uint Plenary = 7433, Temperance = 16536, MedicaIII = 37010;
    private const uint SacredSoil = 188, DivineBenison = 7432, FeyIllumination = 16538, Concitation = 37013, Expedient = 25868;
    private const uint Recitation = 16542, Adloquium = 185, DeploymentTactics = 3585;

    private static readonly PlannedMitigation[] Plan =
    [
        // Quadruple Slap, both of them
        new(8.5f, JobId.Paladin, HallowedGround, IfHolding: true),
        new(8.5f, JobId.Warrior, Holmgang, IfHolding: true),

        // Diamond Dust. Feint and Addle go early, to be back for Banish.
        new(21f, JobId.Monk, Feint),
        new(21f, JobId.BlackMage, Addle),
        new(25f, JobId.Warrior, Reprisal),
        new(26f, JobId.Paladin, DivineVeil),
        new(27f, JobId.Scholar, Concitation),
        new(28f, JobId.WhiteMage, Plenary),
        new(28.5f, JobId.Scholar, SacredSoil),

        // Sinbound Holy: a critical shield, spread to everyone. All of it before the knockback puts half the party out of reach.
        new(45f, JobId.Scholar, Recitation),
        new(45.3f, JobId.Scholar, Adloquium),
        new(45.9f, JobId.Scholar, DeploymentTactics),
        new(46.5f, JobId.Scholar, Expedient),
        new(46.5f, JobId.Bard, Troubadour),
        new(49.5f, JobId.WhiteMage, MedicaIII),
        new(52f, JobId.WhiteMage, DivineBenison),

        // Hallowed Ray
        new(72.5f, JobId.Paladin, Reprisal),
        new(73.5f, JobId.Dragoon, Feint),
        new(74f, JobId.Warrior, ShakeItOff),
        new(75.5f, JobId.Scholar, Concitation),
        new(77f, JobId.Scholar, SacredSoil),

        // The mirrors
        new(100.5f, JobId.Scholar, FeyIllumination),
        new(101f, JobId.WhiteMage, Temperance),

        // The tank's own are free here: the auto-attacks around the mirrors' cones
        new(101.5f, JobId.Warrior, Bloodwhetting, IfHolding: true),
        new(101.5f, JobId.Paladin, HolySheltron, IfHolding: true),
        new(104f, JobId.Warrior, Rampart, IfHolding: true),
        new(104f, JobId.Paladin, Rampart, IfHolding: true),
        new(110f, JobId.Warrior, ThrillOfBattle, IfHolding: true),
        new(110f, JobId.Paladin, Bulwark, IfHolding: true),

        // Banish, and Light Rampant right after it
        new(114.5f, JobId.Warrior, Reprisal),
        new(115f, JobId.Monk, Feint),
        new(115f, JobId.BlackMage, Addle),
        new(115.5f, JobId.Scholar, Concitation),
        new(117f, JobId.Scholar, SacredSoil),
        new(119.5f, JobId.WhiteMage, Plenary),
        new(125f, JobId.Scholar, Concitation),

        // Powerful Light, and the second Banish
        new(138f, JobId.WhiteMage, MedicaIII),
        new(138.5f, JobId.Scholar, Recitation),
        new(139f, JobId.Scholar, Adloquium),
        new(140f, JobId.Scholar, DeploymentTactics),
        new(140.5f, JobId.Paladin, DivineVeil),
        new(141.5f, JobId.Bard, Troubadour),
        new(150.5f, JobId.Scholar, SacredSoil),
        new(154f, JobId.Scholar, Concitation),

        // House of Light
        new(161f, JobId.Paladin, Reprisal),
        new(162.5f, JobId.Scholar, Expedient),
        new(163f, JobId.Scholar, Concitation),

        // Absolute Zero
        new(178f, JobId.Warrior, Reprisal),
        new(178.5f, JobId.Dragoon, Feint),
        new(179f, JobId.Warrior, ShakeItOff),
        new(181f, JobId.Scholar, Concitation),
        new(181.5f, JobId.WhiteMage, Plenary),
        new(182f, JobId.Scholar, SacredSoil),

        // Junction
        new(257f, JobId.WhiteMage, Temperance),
        new(258f, JobId.Paladin, DivineVeil),
        new(259f, JobId.Scholar, SacredSoil),
        new(260f, JobId.Scholar, Concitation),
    ];

    // After Hallowed Ray, after House of Light, and once the veil has broken.
    private static readonly float[] Gaps = [80.4f, 166.6f, 249.5f];

    // until: where a run of one piece ends. A bot failing with no gap left dies and is raised at once.
    public static void Schedule(FruP2Stage stage, float startsAt = 0f, float until = float.PositiveInfinity)
    {
        BotMitigation.Schedule(stage.World, startsAt, Array.FindAll(Plan, press => press.At < until), () => stage.Usurper, () => stage.Hold.Tank);
        foreach (var gap in Gaps)
            if (gap < until) stage.World.Raises.Gap(gap - startsAt, FruConstants.Geometry.ArenaRadius);
    }
}
