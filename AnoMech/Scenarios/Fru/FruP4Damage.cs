using System.Collections.Generic;
using AnoMech.Core.EnemyActions;
using static AnoMech.Scenarios.Fru.FruConstants;

namespace AnoMech.Scenarios.Fru;

// FRU P4, from 24 FFLogs kills: unmitigated, the median that landed, and how many hits. Dark Water, Unholy Darkness, Dark
// Eruption, Spirit Taker and Bright Hunger share their ids, and their numbers, with the phases before. What kills whoever fails
// (Maelstrom, Tidal Light, the dragon heads) isn't here and goes by the rules.
public static class FruP4Damage
{
    public static readonly DamageProfile Profile = new()
    {
        Hits = new Dictionary<uint, RoleDamage>
        {
            // Others than tanks: UNVERIFIED, by the ratio of P1's hits.
            [ActionId.UsurperAutoAttackP4] = new(new HitDamage(60_550, 50_800, 87), new HitDamage(102_000), new HitDamage(100_000)),
            [ActionId.GreatWyrmAutoAttack] = new(new HitDamage(59_700, 49_800, 91), new HitDamage(102_000), new HitDamage(100_000)),
            [ActionId.DarklitDragonsong] = new(new HitDamage(119_500, 76_100, 45), new HitDamage(183_400, 118_450, 48), new HitDamage(190_300, 123_100, 95)),
            [ActionId.PathOfLight] = new(new HitDamage(71_700, 56_750, 23), new HitDamage(109_700, 87_750, 24), new HitDamage(111_400, 93_950, 48)),
            [ActionId.SomberDanceFar] = new(new HitDamage(277_450, 250_800, 19), default, default),
            [ActionId.EdgeOfOblivion] = new(new HitDamage(37_500, 31_550, 120), new HitDamage(56_750, 49_450, 156), new HitDamage(59_500, 52_100, 324)),
            [ActionId.MornAfah] = new(new HitDamage(112_700, 74_000, 84), new HitDamage(169_850, 123_900, 94), new HitDamage(176_950, 129_650, 188)),
            [ActionId.CrystallizeTimeOracle] = new(new HitDamage(117_550, 80_450, 46), new HitDamage(180_650, 123_900, 48), new HitDamage(187_300, 129_400, 96)),
            [ActionId.DarkAero] = new(new HitDamage(15_950, 13_600, 15), new HitDamage(24_450, 20_250, 13), new HitDamage(26_000, 21_900, 42)),
            [ActionId.LongingOfTheLost] = new(new HitDamage(70_300, 60_700, 25), new HitDamage(100_450, 87_400, 21), new HitDamage(106_500, 89_700, 50)),
            [ActionId.Quietus] = new(new HitDamage(12_650, 12_500, 81), new HitDamage(19_300, 19_100, 93), new HitDamage(20_300, 20_100, 183)),
            // With the first one's vulnerability it is about 8.5 million, and goes by the rules.
            [ActionId.SomberDanceNear] = new(new HitDamage(283_000), default, default),
            [ActionId.AkhMornUsurperHit] = new(new HitDamage(23_750, 16_350, 23), new HitDamage(36_700, 27_600, 75), new HitDamage(38_700, 28_650, 152)),
            [ActionId.AkhMornOracleHit] = new(new HitDamage(24_000, 20_000, 22), new HitDamage(36_450, 29_500, 62), new HitDamage(38_600, 31_350, 146)),
            [ActionId.HallowedWingsKnockback] = new(new HitDamage(45_000), new HitDamage(69_000), new HitDamage(72_000)),
        },
        Stacks = new Dictionary<uint, IReadOnlyDictionary<int, RoleDamage>>
        {
            [ActionId.AkhMornUsurperHit] = new Dictionary<int, RoleDamage>
            {
                [1] = new(new HitDamage(169_100, 69_600, 47), default, default),
                [2] = new(new HitDamage(85_550, 42_850, 72), default, default),
                [4] = new(new HitDamage(43_650, 33_750, 14), new HitDamage(64_350, 45_500, 31), new HitDamage(68_000, 47_600, 60)),
                [6] = new(new HitDamage(30_150, 18_550, 1), new HitDamage(45_900, 35_350, 2), new HitDamage(47_600, 36_650, 3)),
                [7] = new(new HitDamage(23_750, 16_350, 23), new HitDamage(36_700, 27_600, 75), new HitDamage(38_700, 28_650, 152)),
            },
            [ActionId.AkhMornOracleHit] = new Dictionary<int, RoleDamage>
            {
                [1] = new(new HitDamage(168_000, 65_850, 39), default, default),
                [3] = new(new HitDamage(64_400, 52_800, 2), new HitDamage(92_500, 83_250, 2), new HitDamage(87_750, 79_000, 2)),
                [4] = new(new HitDamage(42_500, 30_450, 21), new HitDamage(65_150, 46_750, 27), new HitDamage(67_150, 48_150, 53)),
                [5] = new(default, new HitDamage(51_350, 39_750, 9), new HitDamage(56_400, 43_400, 12)),
                [6] = new(new HitDamage(29_350, 23_550, 6), new HitDamage(43_450, 34_900, 85), new HitDamage(44_850, 36_450, 179)),
                [7] = new(new HitDamage(24_000, 20_000, 22), new HitDamage(36_450, 29_500, 62), new HitDamage(38_600, 31_350, 146)),
            },
            [ActionId.MornAfah] = new Dictionary<int, RoleDamage>
            {
                [7] = new(new HitDamage(113_850, 87_350, 4), new HitDamage(172_150, 131_800, 3), new HitDamage(186_100, 142_800, 7)),
                [8] = new(new HitDamage(112_600, 73_000, 78), new HitDamage(169_700, 122_450, 90), new HitDamage(176_500, 129_000, 180)),
            },
        },
        // UNVERIFIED: the steps between the front and the back, read from the order of the amounts in 46 hits, as the logs don't
        // say who stood where. Firm are the tank in front (103k, 450k with the first wing's vulnerability) and about 105k for
        // the vulnerable tank at the back.
        Places = new Dictionary<uint, PlacedDamage>
        {
            [ActionId.HallowedWingsKnockback] = new(
            [
                new(new HitDamage(103_000), new HitDamage(158_000), new HitDamage(165_000)),
                new(new HitDamage(45_000), new HitDamage(69_000), new HitDamage(72_000)),
                new(new HitDamage(41_000), new HitDamage(63_000), new HitDamage(66_000)),
                new(new HitDamage(39_000), new HitDamage(60_000), new HitDamage(62_000)),
                new(new HitDamage(25_000), new HitDamage(50_000), new HitDamage(55_000)),
            ], StatusId.MagicVulnerabilityUp, TankFactor: 4.35f),
        },
        SurvivorsTakeIt = [ActionId.HallowedWingsKnockback, ActionId.LongingOfTheLost],
    };
}
