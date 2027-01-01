using System.Collections.Generic;
using AnoMech.Core.EnemyActions;
using static AnoMech.Scenarios.Tea.TeaConstants;

namespace AnoMech.Scenarios.Tea;

// TEA Temporal Stasis intermission (FFLogs phase 4), from 24 FFLogs kills: unmitigated, the median that landed, and how
// many hits. Plaint of Severity, Plaint of Surety, Alpha Sword and Flarethrower share their ids with P3 (and the plaints
// with P4).
public static class TeaI2Damage
{
    public static readonly DamageProfile Profile = new()
    {
        Hits = new Dictionary<uint, RoleDamage>
        {
            [ActionId.PlaintOfSeverity] = new(new HitDamage(15_000, 15_000, 11), new HitDamage(22_000, 22_000, 13), new HitDamage(23_000, 23_000, 24)),
            // Wide [3-9] / [0-7] / [3-8] (and 0k [0-18] in P4); TeaActions.PlaintOfSurety currently marks passed hits Harmless.
            [ActionId.PlaintOfSurety] = new(new HitDamage(5_000, 4_000, 23), new HitDamage(4_000, 3_000, 25), new HitDamage(4_000, 3_000, 48)),
            // Wide [7-13] / [17-22] / [15-21].
            [ActionId.AlphaSwordP3] = new(new HitDamage(11_000, 11_000, 14), new HitDamage(20_000, 20_000, 22), new HitDamage(18_000, 17_000, 36)),
            // Wide [10-15] / [18-23] / [18-25]; P3 Inception has even wider [2-15] / [6-23] / [8-23] (medians 9k / 15k / 14k).
            [ActionId.FlarethrowerP3] = new(new HitDamage(14_000, 13_000, 17), new HitDamage(23_000, 23_000, 6), new HitDamage(23_000, 22_000, 24)),
        },
    };
}
