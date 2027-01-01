using System.Collections.Generic;
using AnoMech.Core.EnemyActions;
using static AnoMech.Scenarios.Tea.TeaConstants;

namespace AnoMech.Scenarios.Tea;

// TEA P4 (Perfect Alexander, FFLogs phase 6), from 24 FFLogs kills: unmitigated, the median that landed, and how many
// hits. Plaint of Severity and Plaint of Surety share their ids with Temporal Stasis, and Plaint of Solidarity shares
// its id with P3. What kills whoever fails (Ordained Motion/Stillness fails, Divine Retribution, Faithlessness,
// Sacrament, Radiant Sacrament, Almighty Judgment blasts) isn't here and goes by the rules.
public static class TeaP4Damage
{
    public static readonly DamageProfile Profile = new()
    {
        Hits = new Dictionary<uint, RoleDamage>
        {
            [ActionId.PerfectAlexanderAttack] = new(new HitDamage(11_000, 9_000, 501), default, default),
            // Wide upper tail [13-22] / [19-25] / [19-24].
            [ActionId.IndividualReprobation] = new(new HitDamage(14_000, 10_000, 52), new HitDamage(20_000, 15_000, 58), new HitDamage(21_000, 15_000, 114)),
            // Wide [11-18] / [17-26] / [17-27]: mixes 4-player and 3-player stacks.
            [ActionId.CollectiveReprobation] = new(new HitDamage(13_000, 9_000, 50), new HitDamage(20_000, 14_000, 59), new HitDamage(21_000, 14_000, 117)),
            [ActionId.PlaintOfObloquy] = new(new HitDamage(14_000, 14_000, 5), new HitDamage(22_000, 22_000, 9), new HitDamage(23_000, 22_000, 10)),
            // Wide lower tail [2-11] / [12-20] / [13-19].
            [ActionId.JJump] = new(new HitDamage(11_000, 10_000, 22), new HitDamage(19_000, 17_000, 19), new HitDamage(18_000, 17_000, 29)),
            // Wide [25-53]: mixes 2-tank shared (~27k) with 1-tank solo invuln (~53k p90).
            [ActionId.OrdainedCapitalPunishmentHit] = new(new HitDamage(27_000, 12_000, 206), default, default),
            [ActionId.OrdainedPunishment] = new(new HitDamage(65_000, 33_000, 51), default, default),
            [ActionId.IrresistibleGrace] = new(new HitDamage(25_000, 15_000, 79), new HitDamage(37_000, 23_000, 93), new HitDamage(39_000, 24_000, 187)),
        },
        // Collective Reprobation (3-4 share it), Ordained Capital Punishment (1-2 tanks share it), and Irresistible Grace (8 share it) split by headcount.
        Stacks = new Dictionary<uint, IReadOnlyDictionary<int, RoleDamage>>
        {
            [ActionId.CollectiveReprobation] = new Dictionary<int, RoleDamage>
            {
                // UNVERIFIED headcount split: table mixes 3- and 4-player stacks in [11-18] / [17-26] / [17-27].
                [4] = new(new HitDamage(13_000, 9_000, 50), new HitDamage(20_000, 14_000, 59), new HitDamage(21_000, 14_000, 117)),
            },
            [ActionId.OrdainedCapitalPunishmentHit] = new Dictionary<int, RoleDamage>
            {
                // UNVERIFIED headcount split: table mixes 2-tank shared (~27k) with 1-tank solo (~53k p90); solo [1] isn't separated.
                [2] = new(new HitDamage(27_000, 12_000, 206), default, default),
            },
            [ActionId.IrresistibleGrace] = new Dictionary<int, RoleDamage>
            {
                // Headcounts under 8 kill by Distribution.Stack(8) and are UNVERIFIED.
                [8] = new(new HitDamage(25_000, 15_000, 79), new HitDamage(37_000, 23_000, 93), new HitDamage(39_000, 24_000, 187)),
            },
        },
    };
}
