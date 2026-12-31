using System.Collections.Generic;
using AnoMech.Core.EnemyActions;

namespace AnoMech.Scenarios.Fru;

// The rest of P5 has no numbers yet.
public static class FruP5Damage
{
    public static readonly DamageProfile Profile = new()
    {
        Hits = new Dictionary<uint, RoleDamage>
        {
            // Tanks from 397 hits in 10 kills. Nobody else took one there: UNVERIFIED, by the ratio of P1's hits.
            [FruConstants.ActionId.PandoraAutoAttack] = new(new HitDamage(60_300), new HitDamage(102_000), new HitDamage(100_000)),
        },
    };
}
