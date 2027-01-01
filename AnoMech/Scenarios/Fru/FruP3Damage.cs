using System.Collections.Generic;
using AnoMech.Core.EnemyActions;
using static AnoMech.Scenarios.Fru.FruConstants;

namespace AnoMech.Scenarios.Fru;

// FRU P3, from 24 FFLogs kills: unmitigated, the median that landed, and how many hits. What kills whoever fails (Dark
// Blizzard, the sweeping lasers, Apocalypse) isn't here and goes by the rules.
public static class FruP3Damage
{
    public static readonly DamageProfile Profile = new()
    {
        Hits = new Dictionary<uint, RoleDamage>
        {
            [ActionId.OracleAutoAttack] = new(new HitDamage(60_450, 43_650, 197), new HitDamage(102_000), new HitDamage(100_000)),   // others than tanks: UNVERIFIED, by the ratio of P1's hits
            [ActionId.UltimateRelativity] = new(new HitDamage(120_700, 75_550, 40), new HitDamage(181_900, 112_250, 48), new HitDamage(189_850, 118_850, 96)),
            [ActionId.DarkFire] = new(new HitDamage(90_050, 63_600, 33), new HitDamage(140_450, 108_000, 40), new HitDamage(146_350, 105_200, 82)),
            [ActionId.UnholyDarkness] = new(new HitDamage(65_300, 50_500, 67), new HitDamage(95_750, 71_600, 83), new HitDamage(102_050, 76_450, 184)),
            [ActionId.SinboundMeltdownFirst] = new(new HitDamage(75_350, 61_650, 42), new HitDamage(112_400, 87_850, 47), new HitDamage(118_000, 97_950, 95)),
            [ActionId.DarkEruption] = new(new HitDamage(46_600, 42_100, 64), new HitDamage(70_650, 68_100, 58), new HitDamage(73_700, 69_650, 136)),
            [ActionId.DarkWater] = new(new HitDamage(46_950, 41_700, 131), new HitDamage(71_450, 64_650, 168), new HitDamage(75_800, 68_300, 329)),
            [ActionId.ShellCrusher] = new(new HitDamage(74_300, 51_550, 46), new HitDamage(114_150, 79_950, 47), new HitDamage(118_200, 85_900, 96)),
            [ActionId.ShockwavePulsar] = new(new HitDamage(97_800, 65_700, 86), new HitDamage(146_900, 101_700, 96), new HitDamage(156_250, 107_400, 192)),
            [ActionId.BlackHalo] = new(new HitDamage(683_950, 151_100, 24), default, default),
            [ActionId.SpiritTaker] = new(new HitDamage(41_550, 38_200, 7), new HitDamage(70_800, 62_700, 7), new HitDamage(66_500, 59_850, 10)),
            [ActionId.DarkestDance] = new(new HitDamage(685_350, 231_300, 23), default, default),
            [ActionId.DarkestDanceKnockback] = new(new HitDamage(9_750, 7_400, 35), new HitDamage(14_450, 13_000, 26), new HitDamage(15_600, 14_100, 52)),
            [ActionId.MemorysEnd] = new(new HitDamage(119_050, 78_350, 45), new HitDamage(179_400, 111_550, 48), new HitDamage(189_950, 117_900, 96)),
        },
        Stacks = new Dictionary<uint, IReadOnlyDictionary<int, RoleDamage>>
        {
            [ActionId.UnholyDarkness] = new Dictionary<int, RoleDamage>
            {
                [5] = new(new HitDamage(73_750, 53_950, 25), new HitDamage(110_700, 81_850, 20), new HitDamage(117_050, 90_550, 57)),
                [6] = new(new HitDamage(63_000, 44_850, 42), new HitDamage(94_650, 66_900, 63), new HitDamage(97_600, 70_100, 127)),
            },
            [ActionId.DarkWater] = new Dictionary<int, RoleDamage>
            {
                [4] = new(new HitDamage(47_000, 41_700, 129), new HitDamage(71_350, 64_550, 164), new HitDamage(75_800, 68_300, 329)),
            },
            [ActionId.BlackHalo] = new Dictionary<int, RoleDamage>
            {
                [1] = new(new HitDamage(687_100, 154_300, 21), default, default),
                [2] = new(new HitDamage(351_800, 83_800, 3), default, default),
            },
        },
        LeavesOneHp = [ActionId.HellsJudgment],
    };
}
