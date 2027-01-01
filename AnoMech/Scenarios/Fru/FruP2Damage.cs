using System.Collections.Generic;
using AnoMech.Core.EnemyActions;
using static AnoMech.Scenarios.Fru.FruConstants;

namespace AnoMech.Scenarios.Fru;

// FRU P2 and the intermission, from 24 FFLogs kills: unmitigated, the median that landed, and how many hits. What kills
// whoever fails (kicks, icicles, needles, cleaves) isn't here and goes by the rules.
public static class FruP2Damage
{
    public static readonly DamageProfile Profile = new()
    {
        Hits = new Dictionary<uint, RoleDamage>
        {
            [ActionId.UsurperAutoAttack] = new(new HitDamage(60_150, 44_400, 361), new HitDamage(102_000), new HitDamage(100_000)),   // others than tanks: UNVERIFIED, by the ratio of P1's hits
            [ActionId.QuadrupleSlapFirst] = new(new HitDamage(527_250, 514_200, 13), default, default),
            [ActionId.QuadrupleSlapSecond] = new(new HitDamage(1_027_750, 980_350, 12), default, default),   // with the vulnerability of the first
            [ActionId.DiamondDust] = new(new HitDamage(120_900, 76_750, 46), new HitDamage(180_500, 115_750, 48), new HitDamage(190_800, 122_850, 96)),
            [ActionId.FrigidStone] = new(new HitDamage(74_600, 65_750, 22), new HitDamage(112_100, 97_650, 22), new HitDamage(120_300, 110_500, 52)),
            [ActionId.HeavenlyStrike] = new(new HitDamage(18_850, 16_000, 4), new HitDamage(29_400, 25_000, 7), new HitDamage(29_350, 24_400, 13)),
            [ActionId.SinboundHoly] = new(new HitDamage(43_100, 31_900, 104), new HitDamage(65_100, 48_700, 155), new HitDamage(68_600, 50_400, 332)),
            [ActionId.HallowedRay] = new(new HitDamage(117_000, 82_300, 47), new HitDamage(176_250, 119_450, 47), new HitDamage(185_100, 126_450, 92)),
            [ActionId.HouseOfLightDiamondDust] = new(new HitDamage(74_400, 59_700, 113), new HitDamage(112_950, 101_450, 121), new HitDamage(117_450, 101_300, 236)),
            [ActionId.BanishPairs] = new(new HitDamage(54_900, 41_950, 37), new HitDamage(84_250, 64_600, 37), new HitDamage(87_950, 66_550, 75)),
            [ActionId.BanishSpread] = new(new HitDamage(55_900, 44_950, 52), new HitDamage(83_750, 66_800, 56), new HitDamage(88_100, 68_700, 112)),
            [ActionId.LightRampant] = new(new HitDamage(120_050, 80_450, 48), new HitDamage(185_350, 125_050, 48), new HitDamage(189_800, 130_750, 96)),
            [ActionId.LuminousHammer] = new(new HitDamage(14_150, 13_700, 27), new HitDamage(21_100, 20_000, 23), new HitDamage(22_500, 19_700, 56)),
            [ActionId.BrightHunger] = new(new HitDamage(28_600, 25_200, 27), new HitDamage(42_750, 37_850, 36), new HitDamage(44_750, 40_100, 81)),
            [ActionId.PowerfulLight] = new(new HitDamage(75_800, 70_000, 48), new HitDamage(116_400, 106_050, 48), new HitDamage(120_450, 107_600, 96)),
            [ActionId.HouseOfLight] = new(new HitDamage(75_200, 58_350, 48), new HitDamage(112_400, 89_850, 48), new HitDamage(118_750, 95_150, 96)),
            [ActionId.AbsoluteZero] = new(new HitDamage(119_400, 81_050, 47), new HitDamage(179_400, 124_600, 48), new HitDamage(191_450, 132_200, 96)),
            [ActionId.HiemalRay] = new(new HitDamage(28_100, 27_700, 40), new HitDamage(44_000), new HitDamage(46_100, 44_850, 49)),   // healers: UNVERIFIED, none took one
            [ActionId.Junction] = new(new HitDamage(105_100, 75_800, 47), new HitDamage(160_900, 115_850, 48), new HitDamage(169_800, 122_200, 96)),
        },
        Stacks = new Dictionary<uint, IReadOnlyDictionary<int, RoleDamage>>
        {
            [ActionId.HallowedRay] = new Dictionary<int, RoleDamage>
            {
                [6] = new(new HitDamage(139_700, 110_150, 2), new HitDamage(206_200, 150_350, 2), new HitDamage(211_400, 171_200, 2)),
                [7] = new(new HitDamage(133_300, 87_200, 5), new HitDamage(200_500, 131_150, 5), new HitDamage(203_850, 134_800, 10)),
                [8] = new(new HitDamage(116_100, 79_900, 40), new HitDamage(175_100, 118_200, 40), new HitDamage(183_600, 123_600, 80)),
            },
            [ActionId.BrightHunger] = new Dictionary<int, RoleDamage>
            {
                [2] = new(new HitDamage(17_100, 15_400, 9), new HitDamage(41_500, 31_150, 14), new HitDamage(43_450, 31_500, 30)),   // Darklit Dragonsong
                [1] = new(new HitDamage(29_300, 26_800, 10), new HitDamage(42_400, 36_050, 21), new HitDamage(44_650, 39_600, 42)),
                [4] = new(new HitDamage(28_600, 25_100, 17), new HitDamage(43_100, 38_000, 15), new HitDamage(44_950, 40_600, 39)),
            },
        },
        Ticks = new Dictionary<ushort, RoleDamage>
        {
            [StatusId.DeepFreeze] = new(new HitDamage(2_950, 0, 254), new HitDamage(4_650, 0, 258), new HitDamage(4_800, 0, 511)),
        },
    };
}
