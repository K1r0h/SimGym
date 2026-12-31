using System.Collections.Generic;
using AnoMech.Core.EnemyActions;

namespace AnoMech.Scenarios.Fru;

// FRU P1 direct damage per role, from 24 FFLogs kills: Unmitigated is the median of amount + absorbed
// on hits taken with no damage-reduction or shield buff up (p75 of all hits where too few were clean);
// Mitigated is the median amount landed. Nobody takes Powder Mark Trail or a Burn Mark bare: those are worked back from
// what the tank and the boss carried, blocks left out.
public static class FruP1Damage
{
    public static readonly IReadOnlyDictionary<uint, RoleDamage> Hits = new Dictionary<uint, RoleDamage>
    {
        [40145] = new RoleDamage
        {
            Tank = new HitDamage(44100, 12850, 96),
            Healer = new HitDamage(78300, 29350, 96),
            Dps = new HitDamage(73650, 20050, 192),
        }, // CyclonicBreakBait
        [40170] = new RoleDamage
        {
            Tank = new HitDamage(50950, 1250, 96),
            Healer = new HitDamage(76350, 24450, 96),
            Dps = new HitDamage(78950, 24900, 192),
        }, // BurnishedGlory
        [40116] = new RoleDamage
        {
            Tank = new HitDamage(58300, 25450, 15),
        }, // FatebreakerAutoAttack
        [40156] = new RoleDamage
        {
            Tank = new HitDamage(67050, 48300, 52),
            Healer = new HitDamage(110000, 79950, 4),
            Dps = new HitDamage(115550, 79300, 3),
        }, // FaithSinblaze
        [40149] = new RoleDamage
        {
            Tank = new HitDamage(52500, 31300, 50),
            Healer = new HitDamage(75150, 54200, 50),
            Dps = new HitDamage(78200, 60700, 100),
        }, // Sinsmite
        [40167] = new RoleDamage
        {
            Tank = new HitDamage(66050, 33200, 48),
            Healer = new HitDamage(101900, 67700, 48),
            Dps = new HitDamage(107550, 70600, 96),
        }, // BoundSinsmoke
        [40147] = new RoleDamage
        {
            Tank = new HitDamage(50550, 33550, 46),
            Healer = new HitDamage(74700, 55350, 45),
            Dps = new HitDamage(80050, 60550, 92),
        }, // Sinsmoke
        [40143] = new RoleDamage
        {
            Tank = new HitDamage(67050, 40800, 35),
            Healer = new HitDamage(97800, 69650, 31),
            Dps = new HitDamage(102750, 72500, 63),
        }, // FaithBowShock
        [40169] = new RoleDamage
        {
            Tank = new HitDamage(274250, 81750, 79),
        }, // BurnMark
        [40159] = new RoleDamage
        {
            Tank = new HitDamage(67900, 45150, 26),
            Healer = new HitDamage(114750, 81350, 3),
            Dps = new HitDamage(121950, 82250, 5),
        }, // SinboundFire
        [40160] = new RoleDamage
        {
            Tank = new HitDamage(74200, 52800, 3),
            Healer = new HitDamage(103150, 75700, 22),
            Dps = new HitDamage(121200, 80400, 7),
        }, // SinboundThunder
        [40142] = new RoleDamage
        {
            Tank = new HitDamage(65750, 37850, 9),
            Healer = new HitDamage(95700, 65500, 10),
            Dps = new HitDamage(101000, 76300, 24),
        }, // FaithSinsmite
        [40168] = new RoleDamage
        {
            Tank = new HitDamage(663000, 134850, 35),
        }, // PowderMarkTrail
    };

    // Hits that land on the whole party at once, keyed by how many targets the hit took at that moment.
    public static readonly IReadOnlyDictionary<uint, IReadOnlyDictionary<int, RoleDamage>> Stacks = new Dictionary<uint, IReadOnlyDictionary<int, RoleDamage>>
    {
        [40147] = new Dictionary<int, RoleDamage>
        {
            [1] = new RoleDamage
            {
            },
            [2] = new RoleDamage
            {
            },
            [3] = new RoleDamage
            {
            },
            [4] = new RoleDamage
            {
                Tank = new HitDamage(45350),
                Healer = new HitDamage(68900),
                Dps = new HitDamage(73850),
            },
            [5] = new RoleDamage
            {
                Dps = new HitDamage(58400),
            },
            [6] = new RoleDamage
            {
                Dps = new HitDamage(58050),
            },
            [7] = new RoleDamage
            {
                Tank = new HitDamage(39050),
                Healer = new HitDamage(73650),
                Dps = new HitDamage(79000),
            },
            [8] = new RoleDamage
            {
                Tank = new HitDamage(45800),
                Healer = new HitDamage(67300),
                Dps = new HitDamage(73050),
            },
        },
        [40156] = new Dictionary<int, RoleDamage>
        {
            [1] = new RoleDamage
            {
                Tank = new HitDamage(54050),
                Healer = new HitDamage(87150),
                Dps = new HitDamage(94700),
            },
            [2] = new RoleDamage
            {
                Tank = new HitDamage(59300),
                Healer = new HitDamage(91350),
                Dps = new HitDamage(90000),
            },
            [3] = new RoleDamage
            {
                Tank = new HitDamage(63450),
                Healer = new HitDamage(89550),
                Dps = new HitDamage(104050),
            },
        },
        [40167] = new Dictionary<int, RoleDamage>
        {
            [2] = new RoleDamage
            {
                Tank = new HitDamage(64550),
                Healer = new HitDamage(97300),
                Dps = new HitDamage(100550),
            },
            [4] = new RoleDamage
            {
                Tank = new HitDamage(61300),
                Healer = new HitDamage(96300),
                Dps = new HitDamage(100750),
            },
            [6] = new RoleDamage
            {
                Tank = new HitDamage(59150),
                Healer = new HitDamage(84550),
                Dps = new HitDamage(91400),
            },
        },
        [40159] = new Dictionary<int, RoleDamage>
        {
            [2] = new RoleDamage
            {
                Tank = new HitDamage(60750),
                Healer = new HitDamage(102300),
                Dps = new HitDamage(104250),
            },
            [4] = new RoleDamage
            {
                Tank = new HitDamage(66050),
                Healer = new HitDamage(99700),
                Dps = new HitDamage(103900),
            },
            [6] = new RoleDamage
            {
                Tank = new HitDamage(55150),
                Healer = new HitDamage(109550),
                Dps = new HitDamage(112850),
            },
        },
    };

    // From the ticks of 8 kills. The mitigation up as Burnished Glory lands holds for every tick.
    public static readonly DamageProfile Profile = new()
    {
        Hits = Hits,
        Stacks = Stacks,
        Ticks = new Dictionary<ushort, RoleDamage>
        {
            [FruConstants.StatusId.BurnishedGloryBleeding] = new(new HitDamage(54_200, 29_950, 157), new HitDamage(82_700, 43_850, 160), new HitDamage(87_000, 45_650, 320)),
        },
    };
}
