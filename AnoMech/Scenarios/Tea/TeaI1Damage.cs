using System.Collections.Generic;
using AnoMech.Core.EnemyActions;
using static AnoMech.Scenarios.Tea.TeaConstants;

namespace AnoMech.Scenarios.Tea;

// TEA Limit Cut intermission (FFLogs phase 2), from 24 FFLogs kills: unmitigated, the median that landed, and how many
// hits. Hawk Blaster kills whoever fails and goes by the rules.
public static class TeaI1Damage
{
    public static readonly DamageProfile Profile = new()
    {
        Hits = new Dictionary<uint, RoleDamage>
        {
            [ActionId.AlphaSword] = new(new HitDamage(10_000, 9_000, 23), new HitDamage(16_000, 16_000, 31), new HitDamage(16_000, 16_000, 43)),
            [ActionId.SuperBlasstyCharge] = new(new HitDamage(10_000, 10_000, 25), new HitDamage(16_000, 16_000, 18), new HitDamage(16_000, 15_000, 53)),
            [ActionId.JKick] = new(new HitDamage(15_000, 13_000, 47), new HitDamage(23_000, 20_000, 48), new HitDamage(23_000, 20_000, 96)),
        },
    };
}
