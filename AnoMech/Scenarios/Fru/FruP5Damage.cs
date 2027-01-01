using System.Collections.Generic;
using AnoMech.Core.EnemyActions;

namespace AnoMech.Scenarios.Fru;

// FRU P5, from 24 FFLogs kills: unmitigated, the median that landed, and how many hits. What kills whoever fails (the Paths of
// Light and Darkness, the echoes of the lines, an empty tower) isn't here and goes by the rules.
public static class FruP5Damage
{
    public static readonly DamageProfile Profile = new()
    {
        Hits = new Dictionary<uint, RoleDamage>
        {
            // Tanks from 1,174 hits. Nobody else took one there: UNVERIFIED, by the ratio of P1's hits.
            [FruConstants.ActionId.PandoraAutoAttack] = new(new HitDamage(60_300), new HitDamage(102_000), new HitDamage(100_000)),
            // The tower's for a tank: UNVERIFIED, by the same ratio; none took one.
            [FruConstants.ActionId.FulgentBlade] = new(new HitDamage(111_400, 64_700, 130), new HitDamage(187_150, 111_550, 144), new HitDamage(177_650, 107_350, 287)),
            [FruConstants.ActionId.AkhMornPandoraLeft] = new(new HitDamage(120_000, 82_800, 64), new HitDamage(184_300, 127_400, 66), new HitDamage(189_100, 129_400, 142)),
            [FruConstants.ActionId.AkhMornPandoraRight] = new(new HitDamage(118_400, 83_500, 61), new HitDamage(181_300, 126_800, 71), new HitDamage(192_850, 133_850, 144)),
            [FruConstants.ActionId.WingsCleaveLight] = new(new HitDamage(458_550, 153_850, 32), default, default),
            [FruConstants.ActionId.WingsCleaveDark] = new(new HitDamage(463_000, 172_100, 39), default, default),
            [FruConstants.ActionId.WingsBusterLight] = new(new HitDamage(457_700, 168_550, 38), default, default),
            [FruConstants.ActionId.WingsBusterDark] = new(new HitDamage(463_800, 161_650, 32), default, default),
            [FruConstants.ActionId.ParadiseTowerExplosion] = new(new HitDamage(29_000), new HitDamage(42_850, 42_450, 94), new HitDamage(44_950, 44_600, 186)),
            [FruConstants.ActionId.CruelPathOfLight] = new(new HitDamage(70_950, 48_800, 154), new HitDamage(107_400, 76_100, 185), new HitDamage(112_750, 78_750, 374)),
            [FruConstants.ActionId.CruelPathOfDarkness] = new(new HitDamage(70_900, 47_650, 152), new HitDamage(108_200, 76_000, 184), new HitDamage(111_750, 78_150, 368)),
            [FruConstants.ActionId.PandorasBox] = new(new HitDamage(487_000, 76_950, 46), new HitDamage(740_800, 114_750, 48), new HitDamage(775_900, 121_650, 94)),
        },
        SurvivorsTakeIt = [FruConstants.ActionId.PandorasBox],
    };
}
