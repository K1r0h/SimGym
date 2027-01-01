using System.Collections.Generic;
using AnoMech.Core.EnemyActions;
using static AnoMech.Scenarios.Tea.TeaConstants;

namespace AnoMech.Scenarios.Tea;

// TEA P3 (Alexander Prime, FFLogs phase 5), from 24 FFLogs kills: unmitigated, the median that landed, and how many
// hits. Alpha Sword (18484) shares its id with Limit Cut; Plaint of Severity, Plaint of Surety, Alpha Sword (18539)
// and Flarethrower share their ids with Temporal Stasis; Plaint of Solidarity shares its id with P4; Super Jump shares
// its id with P2. What kills whoever fails (Sacrament, Confession, chakrams, Apocalyptic Ray, Enumeration, failed
// crystals, Eternal Darkness, Divine Judgment enrage) isn't here and goes by the rules.
public static class TeaP3Damage
{
    public static readonly DamageProfile Profile = new()
    {
        Hits = new Dictionary<uint, RoleDamage>
        {
            [ActionId.AlexanderPrimeAttack] = new(new HitDamage(11_000, 9_000, 301), default, default),
            [ActionId.ChasteningHeat] = new(new HitDamage(65_000, 35_000, 38), default, default),
            // Clean, 15 hits; see Vulnerable.
            [ActionId.DivineSpear] = new(new HitDamage(39_500, 23_000, 15), default, default),
            [ActionId.JudgmentCrystalAoe] = new(new HitDamage(7_000, 6_000, 16), new HitDamage(11_000, 10_000, 16), new HitDamage(12_000, 11_000, 51)),
            [ActionId.Aetheroplasm] = new(new HitDamage(6_000, 5_000, 14), new HitDamage(10_000, 8_000, 17), new HitDamage(10_000, 9_000, 33)),
            // Wide [2-20] / [3-13] / [3-15]: distance falloff from each crystal.
            [ActionId.Tetrashatter] = new(new HitDamage(6_000, 4_000, 192), new HitDamage(3_000, 3_000, 192), new HitDamage(3_000, 3_000, 384)),
            // P4's all-roles row (wide [10-14] / [16-21] / [16-22], mixing 4- and 5-player stacks) as fallback; P3's 3-player stack is in Stacks.
            [ActionId.PlaintOfSolidarity] = new(new HitDamage(13_000, 11_000, 43), new HitDamage(19_000, 17_000, 51), new HitDamage(18_000, 17_000, 109)),
            // UNVERIFIED for a tank: one clean hit in the data; see Vulnerable. Healer and DPS are clean Wormhole (and P2) hits.
            [ActionId.SuperJumpLanding] = new(new HitDamage(5_000, 5_000, 1), new HitDamage(8_000, 8_000, 9), new HitDamage(8_000, 7_000, 11)),
            [ActionId.Repentance1] = new(new HitDamage(5_000, 5_000, 8), new HitDamage(8_000, 8_000, 14), new HitDamage(8_000, 8_000, 24)),
            [ActionId.Repentance2] = new(new HitDamage(5_000, 5_000, 16), new HitDamage(8_000, 8_000, 7), new HitDamage(9_000, 8_000, 25)),
            [ActionId.Repentance3] = new(new HitDamage(5_000, 5_000, 13), new HitDamage(8_000, 8_000, 13), new HitDamage(9_000, 9_000, 21)),
            // Tank [9-15].
            [ActionId.SuperBlasstyChargeP3] = new(new HitDamage(10_000, 9_000, 20), new HitDamage(16_000, 16_000, 35), new HitDamage(16_000, 15_000, 43)),
            // Healer [26-31] and DPS [26-32].
            [ActionId.IncineratingHeat] = new(new HitDamage(18_000, 16_000, 46), new HitDamage(27_000, 24_000, 48), new HitDamage(28_000, 25_000, 92)),
            [ActionId.MegaHoly] = new(new HitDamage(21_000, 15_000, 95), new HitDamage(32_000, 22_000, 96), new HitDamage(34_000, 23_000, 191)),
            [ActionId.JStorm] = new(new HitDamage(14_000, 14_000, 47), new HitDamage(21_000, 21_000, 48), new HitDamage(23_000, 23_000, 96)),
            // Wide [5-15] / [8-20] / [9-21]: Brute Justice stacks Damage Up after every wave.
            [ActionId.JWave] = new(new HitDamage(9_000, 7_000, 318), new HitDamage(14_000, 10_000, 392), new HitDamage(15_000, 11_000, 795)),
            [ActionId.DivineJudgmentRaidwide] = new(new HitDamage(100_000, 18_000, 48), new HitDamage(147_000, 26_000, 48), new HitDamage(155_000, 27_000, 96)),
        },
        // Plaint of Solidarity (3 share it in Inception, 4-5 in P4) and Incinerating Heat (8 share it) split by headcount.
        Stacks = new Dictionary<uint, IReadOnlyDictionary<int, RoleDamage>>
        {
            [ActionId.PlaintOfSolidarity] = new Dictionary<int, RoleDamage>
            {
                // P3 Inception (3-player stack). Tank wide [6-18]; healers never took a 3-player stack (UNVERIFIED).
                [3] = new(new HitDamage(14_000, 13_000, 46), default, new HitDamage(27_000, 27_000, 23)),
                // P4 Alpha and Beta: UNVERIFIED headcount split; table mixes 4- and 5-player stacks in [10-14] / [16-21] / [16-22].
                [4] = new(new HitDamage(13_000, 11_000, 43), new HitDamage(19_000, 17_000, 51), new HitDamage(18_000, 17_000, 109)),
            },
            [ActionId.IncineratingHeat] = new Dictionary<int, RoleDamage>
            {
                // Headcounts under 8 kill by Distribution.Stack(8) and are UNVERIFIED.
                [8] = new(new HitDamage(18_000, 16_000, 46), new HitDamage(27_000, 24_000, 48), new HitDamage(28_000, 25_000, 92)),
            },
        },
        // Divine Spear 192k with it, 84 hits; Super Jump in Inception 29k, 25 hits.
        Vulnerable = new Dictionary<uint, VulnerableDamage>
        {
            [ActionId.DivineSpear] = new(StatusId.MagicVulnerabilityUp, 4.87f),
            [ActionId.SuperJumpLanding] = new(StatusId.PhysicalVulnerabilityUp, 5.8f),
        },
        SurvivorsTakeIt = [ActionId.DivineJudgmentRaidwide],
    };
}
