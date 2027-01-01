using System.Collections.Generic;
using AnoMech.Core.EnemyActions;
using static AnoMech.Scenarios.Tea.TeaConstants;

namespace AnoMech.Scenarios.Tea;

// TEA P1 (Living Liquid), from 24 FFLogs kills: unmitigated, the median that landed, and how many hits. What kills
// whoever fails (visible Proteans, Living Liquid's shadow Protean, Sluice, Outburst, Exhaust Overload, Dropsy) isn't
// here and goes by the rules. Hand of Prayer wasn't seen in these kills.
public static class TeaP1Damage
{
    public static readonly DamageProfile Profile = new()
    {
        Hits = new Dictionary<uint, RoleDamage>
        {
            [ActionId.LivingLiquidAttack] = new(new HitDamage(11_000, 8_000, 492), default, default),
            [ActionId.LiquidHandAttack] = new(new HitDamage(11_000, 8_000, 387), default, default),
            [ActionId.JagdDollAttack] = new(default, default, new HitDamage(1_000, 1_000, 102)),
            [ActionId.FluidSwing] = new(new HitDamage(26_000, 15_000, 64), default, default),
            [ActionId.FluidStrike] = new(new HitDamage(26_000, 14_000, 40), default, default),
            [ActionId.Cascade] = new(new HitDamage(18_000, 12_000, 74), new HitDamage(27_000, 21_000, 76), new HitDamage(29_000, 22_000, 152)),
            [ActionId.HandOfParting] = new(new HitDamage(1_000, 1_000, 34), new HitDamage(2_000, 1_000, 21), new HitDamage(2_000, 1_000, 38)),
            // Wide [2-54] / [3-85] / [3-87]: scales with the HP gap between Living Liquid and Liquid Hand; the median is even HP.
            [ActionId.HandOfPain] = new(new HitDamage(2_000, 2_000, 66), new HitDamage(3_000, 3_000, 71), new HitDamage(3_000, 3_000, 154)),
            // The tank's is the clean hit, as the helpers' waves deal it; see Vulnerable. Healer wide [8-20].
            [ActionId.ProteanWaveTornadoInvisible] = new(new HitDamage(11_500, 11_000, 45), new HitDamage(18_000, 12_000, 8), new HitDamage(19_000, 17_000, 51)),
            [ActionId.ProteanWaveHelperInvisible] = new(new HitDamage(11_000, 11_000, 45), new HitDamage(18_000, 16_000, 44), new HitDamage(19_000, 17_000, 92)),
            [ActionId.Exhaust] = new(new HitDamage(3_000, 2_000, 19), new HitDamage(4_000, 2_000, 17), new HitDamage(4_000, 3_000, 58)),
            [ActionId.ReducibleComplexity] = new(new HitDamage(7_000, 4_000, 101), new HitDamage(11_000, 9_000, 111), new HitDamage(12_000, 9_000, 234)),
            // Healer [2-8] and DPS [3-8] are wide.
            [ActionId.Splash] = new(new HitDamage(4_000, 2_000, 96), new HitDamage(7_000, 4_000, 137), new HitDamage(7_000, 5_000, 288)),
            // Wide [36-46].
            [ActionId.Drainage] = new(new HitDamage(39_000, 20_000, 29), default, default),
        },
        // 104k at the median on the tank Fluid Swing has just hit, who takes it on an invulnerability.
        Vulnerable = new Dictionary<uint, VulnerableDamage> { [ActionId.ProteanWaveTornadoInvisible] = new(StatusId.WaterResistanceDownII, 9.05f) },
        // WaterDamage carries a tank Water Resistance Down II threshold, so surviving tanks need this to take real HP damage.
        SurvivorsTakeIt =
        [
            ActionId.Cascade,
            ActionId.ProteanWaveTornadoInvisible,
            ActionId.ProteanWaveHelperInvisible,
            ActionId.Splash,
        ],
    };
}
