using System;
using AnoMech.Core.Game.Ai;
using AnoMech.Core.SimObjects;
using AnoMech.Core.UserActions;

namespace AnoMech.Scenarios.Tea.P3AlexanderPrime;

// Level 80 bot mitigation for P3 (Alexander Prime, Inception, Wormhole, and the add phase), on P3's clock, and when
// there is time to be raised. The tank limit break for Divine Judgment is TeaP3AlexanderPrimeAi's.
internal static class TeaP3Mitigation
{
    // Reprisal, Feint and Addle are 10 s at level 80 (15 s is a level 98 trait); keep each within 10 s of its hit.
    private const uint Reprisal = 7535, Feint = 7549, Addle = 7560;
    // UNVERIFIED at level 80: Troubadour's recast (120 s before the level 88 trait) and reduction (10% vs 15%).
    private const uint Troubadour = 7405;
    // UNVERIFIED at level 80: Divine Veil's self-triggering shield.
    private const uint ShakeItOff = 7388, DivineVeil = 3540, Holmgang = 43, HallowedGround = 30;
    private const uint Rampart = 7531, Vengeance = 44, ThrillOfBattle = 40, RawIntuition = 3551;
    // UNVERIFIED at level 80: Intervention grants Knight's Resolve/Benediction in the sim (level 82 trait in game).
    private const uint Sentinel = 17, Sheltron = 3542, Intervention = 7382;
    // UNVERIFIED at level 80: Plenary Indulgence's 10% mitigation. Divine Benison has 1 charge (30 s).
    private const uint Plenary = 7433, Temperance = 16536, MedicaII = 133, DivineBenison = 7432, AfflatusRapture = 16534;
    // Recitation is 90 s at level 80; UNVERIFIED: Deployment Tactics' recast (120 s before the level 88 trait).
    private const uint SacredSoil = 188, FeyIllumination = 16538, Succor = 186, Indomitability = 3583;
    private const uint WhisperingDawn = 16537, Consolation = 16546, Recitation = 16542, Adloquium = 185, DeploymentTactics = 3585;

    private static readonly PlannedMitigation[] Party =
    [
        // Inception: Judgment Crystals, Plasmaspheres, and Tetrashatters (party splits at 36.8 s)
        new(35.0f, JobId.Scholar, Succor),
        new(35.5f, JobId.Paladin, DivineVeil),
        new(36.0f, JobId.Warrior, ShakeItOff),
        new(48.0f, JobId.WhiteMage, Temperance),

        // Inception Flarethrowers x3
        new(57.5f, JobId.WhiteMage, MedicaII),
        new(58.0f, JobId.Scholar, Succor),
        new(58.5f, JobId.Scholar, SacredSoil),
        new(59.0f, JobId.Scholar, FeyIllumination),
        new(59.5f, JobId.Warrior, RawIntuition),

        // Inception Plaints, Alpha Swords x3, and Super Jump (before splitting to Sacrament wings at 73 s)
        new(70.5f, JobId.Scholar, Recitation),
        new(70.8f, JobId.Scholar, Adloquium),
        new(71.4f, JobId.Scholar, DeploymentTactics),
        new(72.0f, JobId.WhiteMage, MedicaII),
        new(72.5f, JobId.Scholar, WhisperingDawn),

        // Wormhole Limit Cut and Repentance soaks (stacked in the middle before spreading to number spots at 132.95 s)
        new(129.0f, JobId.Paladin, DivineVeil),
        new(129.5f, JobId.Warrior, ShakeItOff),
        new(130.0f, JobId.Scholar, Succor),
        new(130.5f, JobId.Scholar, Consolation),
        new(131.0f, JobId.WhiteMage, MedicaII),
        new(132.5f, JobId.Scholar, WhisperingDawn),

        // Incinerating Heat
        new(156.5f, JobId.Scholar, SacredSoil),
        new(157.0f, JobId.Scholar, Succor),
        new(157.5f, JobId.WhiteMage, Plenary),
        new(157.8f, JobId.WhiteMage, MedicaII),
        new(158.0f, JobId.Bard, Troubadour),
        new(161.5f, JobId.WhiteMage, AfflatusRapture),

        // Mega Holy 1 and Mega Holy 2
        new(169.5f, JobId.WhiteMage, Temperance),
        new(171.0f, JobId.Scholar, Succor),
        new(171.5f, JobId.WhiteMage, MedicaII),
        new(175.0f, JobId.Scholar, Indomitability),
        new(175.2f, JobId.WhiteMage, AfflatusRapture),
        new(175.5f, JobId.Scholar, Succor),
        new(179.0f, JobId.Scholar, FeyIllumination),

        // J Storm and escalating J Waves through the add phase
        new(194.0f, JobId.Scholar, Recitation),
        new(194.3f, JobId.Scholar, Adloquium),
        new(194.9f, JobId.Scholar, DeploymentTactics),
        new(195.0f, JobId.WhiteMage, MedicaII),
        new(195.5f, JobId.Scholar, WhisperingDawn),
        new(200.0f, JobId.Scholar, SacredSoil),
        new(208.0f, JobId.WhiteMage, MedicaII),
        new(212.0f, JobId.Scholar, Succor),
        new(218.0f, JobId.WhiteMage, Plenary),
        new(218.5f, JobId.WhiteMage, MedicaII),
        new(219.0f, JobId.Paladin, DivineVeil),
        new(219.5f, JobId.Warrior, ShakeItOff),
        new(220.0f, JobId.Scholar, Indomitability),
        new(222.0f, JobId.WhiteMage, AfflatusRapture),
        new(224.0f, JobId.Scholar, Succor),
        new(228.0f, JobId.WhiteMage, MedicaII),
        new(230.0f, JobId.Scholar, SacredSoil),
    ];

    // Divine Judgment, from its cast going off: it lands 15.6 s later, and the limit break alone leaves a healer dead.
    private static readonly PlannedMitigation[] DivineJudgment =
    [
        // The soil is out of the way again by the hit: the run goes on for as long as it ticks.
        new(1.5f, JobId.Scholar, SacredSoil),
        new(4.0f, JobId.WhiteMage, MedicaII),
        new(6.0f, JobId.Scholar, Succor),
        new(8.0f, JobId.Bard, Troubadour),
        new(11.0f, JobId.WhiteMage, Plenary),
        new(12.0f, JobId.Scholar, Consolation),
    ];

    public static void BeforeDivineJudgment(SimWorld world) => BotMitigation.Schedule(world, 0f, DivineJudgment, () => null, () => null);

    private static readonly PlannedMitigation[] OnAlexanderPrime =
    [
        // Chastening Heat 1 and Divine Spear x3: off tank provokes at 3.3 s and invulns all four.
        new(11.5f, JobId.Paladin, HallowedGround, IfHolding: true),

        // Chastening Heat 2: main tank provokes at 93.5 s, mitigates Chastening Heat, then Holmgangs all three Divine Spears.
        new(97.0f, JobId.Warrior, Reprisal),
        new(99.0f, JobId.Warrior, Vengeance, IfHolding: true),
        new(99.5f, JobId.Warrior, Rampart, IfHolding: true),
        new(100.0f, JobId.Warrior, ThrillOfBattle, IfHolding: true),
        new(100.2f, JobId.Warrior, RawIntuition, IfHolding: true),
        new(100.2f, JobId.Paladin, Intervention, OnTank: true, IfNotHolding: true),
        new(105.0f, JobId.Warrior, Holmgang, IfHolding: true),

        // Mega Holy 1 and Mega Holy 2
        new(170.5f, JobId.Warrior, Reprisal),
        new(170.5f, JobId.Dragoon, Feint),
        new(172.0f, JobId.BlackMage, Addle),
        new(176.5f, JobId.Paladin, Reprisal),
        new(176.5f, JobId.Monk, Feint),
    ];

    // Off tank baits the second Flarethrower and Inception Super Jump (with Physical Vulnerability Up).
    private static readonly PlannedMitigation[] OnOffTank =
    [
        new(60.5f, JobId.Paladin, Sheltron),
        new(85.5f, JobId.Paladin, Sentinel),
        new(86.0f, JobId.Paladin, Sheltron),
        new(86.5f, JobId.WhiteMage, DivineBenison, OnTank: true),
    ];

    // After the first Divine Spears, after Inception, and after Mega Holy 2.
    private static readonly float[] Gaps = [22.0f, 92.0f, 183.0f];

    public static void Schedule(SimWorld world, Func<SimEnemy?> alexanderPrime, Func<SimCharacter?> bossTank,
        Func<SimCharacter?> offTank, float startsAt = 0f, float until = float.PositiveInfinity)
    {
        PlannedMitigation[] Before(PlannedMitigation[] plan) => Array.FindAll(plan, press => press.At < until);
        BotMitigation.Schedule(world, startsAt, Before(Party), alexanderPrime, bossTank);
        BotMitigation.Schedule(world, startsAt, Before(OnAlexanderPrime), alexanderPrime, bossTank);
        BotMitigation.Schedule(world, startsAt, Before(OnOffTank), alexanderPrime, offTank);
        foreach (var gap in Gaps)
            if (gap > startsAt && gap < until) world.Raises.Gap(gap - startsAt, TeaConstants.Geometry.ArenaRadius);
    }
}
