using System.Collections.Generic;
using AnoMech.Core.EnemyActions;
using static AnoMech.Scenarios.Tea.TeaConstants;

namespace AnoMech.Scenarios.Tea;

// TEA P2 (Brute Justice and Cruise Chaser, FFLogs phase 3), from 24 FFLogs kills: unmitigated, the median that landed,
// and how many hits. Super Jump shares its id with P3, where all three roles have samples. What kills whoever fails
// (chakrams, Hawk Blasters, Spin Crusher, Enumeration, Drainage, Punishing Wave/Thunder, Earth Missile, minefields,
// shrapnel, Propeller Wind, Final Sentence, Apocalyptic Ray, puddles) isn't here and goes by the rules.
public static class TeaP2Damage
{
    public static readonly DamageProfile Profile = new()
    {
        Hits = new Dictionary<uint, RoleDamage>
        {
            [ActionId.CruiseChaserAttack] = new(new HitDamage(11_000, 8_000, 641), default, default),
            [ActionId.BruteJusticeAttack] = new(new HitDamage(11_000, 9_000, 754), default, default),
            [ActionId.Whirlwind] = new(new HitDamage(12_000, 9_000, 98), new HitDamage(19_000, 15_000, 102), new HitDamage(19_000, 15_000, 204)),
            // Wide [17-26] / [17-27]: mixes headcounts sharing the water stack. Tanks never took one in the data.
            [ActionId.CrashingWave] = new(default, new HitDamage(24_000, 18_000, 82), new HitDamage(21_000, 17_000, 157)),
            // DPS wide [13-21].
            [ActionId.CrashingThunder] = new(new HitDamage(13_000, 9_000, 60), new HitDamage(19_000, 14_000, 51), new HitDamage(19_000, 17_000, 28)),
            [ActionId.EarthMissileIce] = new(new HitDamage(13_000, 6_000, 16), default, default),
            // Wide [28-42].
            [ActionId.HiddenMine] = new(new HitDamage(34_000, 12_000, 46), default, default),
            [ActionId.FlarethrowerCone] = new(new HitDamage(14_000, 11_000, 21), default, default),
            [ActionId.Gavel] = new(new HitDamage(1_000, 1_000, 29), new HitDamage(2_000, 2_000, 32), new HitDamage(2_000, 2_000, 71)),
            [ActionId.DoubleRocketPunch] = new(new HitDamage(43_000, 26_000, 35), default, default),
        },
        // Crashing Wave (3+ share it), Crashing Thunder (2 share it), and Double Rocket Punch (2 tanks share it) split by headcount.
        Stacks = new Dictionary<uint, IReadOnlyDictionary<int, RoleDamage>>
        {
            [ActionId.CrashingWave] = new Dictionary<int, RoleDamage>
            {
                // UNVERIFIED headcount split: the table mixes 3-, 4- and 5-player stacks in [17-26] / [17-27].
                [3] = new(default, new HitDamage(24_000, 18_000, 82), new HitDamage(21_000, 17_000, 157)),
            },
            [ActionId.CrashingThunder] = new Dictionary<int, RoleDamage>
            {
                // Other headcounts kill by Distribution.Exactly(2) and are UNVERIFIED.
                [2] = new(new HitDamage(13_000, 9_000, 60), new HitDamage(19_000, 14_000, 51), new HitDamage(19_000, 17_000, 28)),
            },
            [ActionId.DoubleRocketPunch] = new Dictionary<int, RoleDamage>
            {
                // Solo headcount [1] kills by Distribution.Stack(2) and is UNVERIFIED.
                [2] = new(new HitDamage(43_000, 26_000, 35), default, default),
            },
        },
        LeavesOneHp = [ActionId.PhotonHit],
    };
}
