using AnoMech.Core.Game;
using System;
using System.Collections.Generic;
using System.Linq;
using AnoMech.Core.EnemyActions;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.SimObjects;

namespace AnoMech.Core.UserActions;

// What one status contributes to surviving a hit. Everything is a fraction (0.20f = 20%)
// except the potencies; a status sets only what it grants. ShieldHp and MaxHp are fractions
// of the target's max HP, TankHp of a tank's whoever holds it. Block is a guaranteed block, which two of them don't make a second one.
public readonly record struct Mitigation(
    float Damage = 0f, float Magic = 0f, float Physical = 0f,
    float ShieldHp = 0f, float ShieldPotency = 0f, float MaxHp = 0f, float Block = 0f,
    float HealerPotency = 0f, float TankHp = 0f)
{
    // Rough: fitted to a tank's own shields. A healer's potency is worth more HP per point.
    public const float ShieldHpPerPotency = 0.00015f;

    // From level 100 logs: a healer's barrier is about 66 HP per potency, a tank has about 233k HP, the others about 150k.
    public const float TankHpPerHealerPotency = 0.00028f;
    public const float TankHpToOthers = 1.55f;

    private const float Invulnerable = 1f;

    // Off, no hit checks mitigation, so nothing a bot could press would change the outcome.
    public static bool Required => Plugin.Config.EnableTankMitigation && Natives.UserActions.Enabled;

    public bool IsShield => ShieldHp > 0f || ShieldPotency > 0f || HealerPotency > 0f || TankHp > 0f;

    internal float ShieldFractionOfMaxHp(bool tank)
        => ShieldHp + (ShieldPotency * ShieldHpPerPotency + HealerPotency * TankHpPerHealerPotency + TankHp) * (tank ? 1f : TankHpToOthers);

    public static readonly IReadOnlyDictionary<ushort, Mitigation> ByStatusId = new Dictionary<ushort, Mitigation>
    {
        // Tank role
        [1191] = new(Damage: 0.20f),   // Rampart
        [1193] = new(Damage: 0.10f),   // Reprisal (on the enemy)

        // Before their upgrades, in a duty synced below them
        [74]   = new(Damage: 0.30f),   // Sentinel
        [728]  = new(Block: 0.20f),    // Sheltron
        [89]   = new(Damage: 0.30f),   // Vengeance
        [735]  = new(Damage: 0.10f),   // Raw Intuition
        [747]  = new(Damage: 0.30f),   // Shadow Wall
        [1834] = new(Damage: 0.30f),   // Nebula
        [1840] = new(Damage: 0.15f),   // Heart of Stone

        // PLD
        [82]   = new(Damage: Invulnerable),                   // Hallowed Ground
        [3829] = new(Damage: 0.40f),   // Guardian
        [3830] = new(ShieldPotency: 1000f),   // Guardian's Will
        [77]   = new(Block: 0.20f),    // Bulwark (guaranteed block; the real reduction scales with the shield)
        [1175] = new(Block: 0.20f),    // Passage of Arms
        [1176] = new(Damage: 0.15f),   // Arms Up (Passage of Arms, on whoever stands behind)
        [2674] = new(Damage: 0.15f),   // Holy Sheltron
        [2675] = new(Damage: 0.15f),   // Knight's Resolve
        [1174] = new(Damage: 0.10f),   // Intervention
        [1362] = new(TankHp: 0.10f),   // Divine Veil (of the paladin's max HP)
        [196]  = new(Damage: 0.80f),   // Last Bastion

        // WAR
        [409]  = new(Damage: Invulnerable),   // Holmgang
        [3832] = new(Damage: 0.40f),   // Damnation
        [87]   = new(MaxHp: 0.20f),    // Thrill of Battle
        [2678] = new(Damage: 0.10f),   // Bloodwhetting
        [2679] = new(Damage: 0.10f),   // Stem the Flow
        [2680] = new(ShieldPotency: 400f),    // Stem the Tide
        [1858] = new(Damage: 0.10f),   // Nascent Glint
        [1457] = new(ShieldHp: 0.15f), // Shake It Off
        [863]  = new(Damage: 0.80f),   // Land Waker

        // DRK
        [810]  = new(Damage: Invulnerable),   // Living Dead
        [811]  = new(Damage: Invulnerable),   // Walking Dead
        [3255] = new(Damage: Invulnerable),   // Undead Rebirth
        [3835] = new(Damage: 0.40f),   // Shadowed Vigil
        [746]  = new(Magic: 0.20f, Physical: 0.10f),   // Dark Mind
        [2682] = new(Damage: 0.10f),   // Oblation
        [1178] = new(ShieldHp: 0.25f), // The Blackest Night
        [1894] = new(Magic: 0.10f, Physical: 0.05f),   // Dark Missionary
        [864]  = new(Damage: 0.80f),   // Dark Force

        // GNB
        [1836] = new(Damage: Invulnerable),   // Superbolide
        [PartyRaises.Transcendent] = new(Damage: Invulnerable),   // just raised
        [3838] = new(Damage: 0.40f, MaxHp: 0.20f),     // Great Nebula
        [1832] = new(Damage: 0.10f),   // Camouflage
        [2683] = new(Damage: 0.15f),   // Heart of Corundum
        [2684] = new(Damage: 0.15f),   // Clarity of Corundum
        [1839] = new(Magic: 0.10f, Physical: 0.05f),   // Heart of Light
        [1931] = new(Damage: 0.80f),   // Gunmetal Soul
        [1898] = new(ShieldPotency: 200f),   // Brutal Shell

        // Role and enemy debuffs
        [1195] = new(Physical: 0.10f, Magic: 0.05f),   // Feint (on the enemy)
        [1203] = new(Magic: 0.10f, Physical: 0.05f),   // Addle (on the enemy)
        [860]  = new(Damage: 0.10f),   // Dismantled (on the enemy)

        // WHM
        [1873] = new(Damage: 0.10f),   // Temperance
        [1219] = new(Damage: 0.10f),   // Confession (Plenary Indulgence)
        [2708] = new(Damage: 0.15f),   // Aquaveil
        [1218] = new(HealerPotency: 500f),   // Divine Benison
        [3903] = new(HealerPotency: 400f),   // Divine Caress

        // SCH
        [299]  = new(Damage: 0.10f),   // Sacred Soil
        [2711] = new(Damage: 0.10f),   // Desperate Measures (Expedient)
        [317]  = new(Magic: 0.05f),    // Fey Illumination
        [1875] = new(Magic: 0.05f),    // Seraphic Illumination
        [297]  = new(HealerPotency: 360f),   // Galvanize, by Concitation; the others say their own
        [1918] = new(HealerPotency: 540f),   // Catalyze
        [1917] = new(HealerPotency: 250f),   // Seraphic Veil
        [2710] = new(MaxHp: 0.10f),    // Protraction

        // AST
        [849]  = new(Damage: 0.10f),   // Collective Unconscious
        [2717] = new(Damage: 0.10f),   // Exaltation
        [3896] = new(Damage: 0.10f),   // Sun Sign
        [3890] = new(Damage: 0.10f),   // The Bole
        [3892] = new(HealerPotency: 400f),   // The Spire
        [1889] = new(HealerPotency: 400f),   // Intersection
        [1921] = new(HealerPotency: 312f),   // Neutral Sect, by Helios Conjunction

        // SGE
        [2618] = new(Damage: 0.10f),   // Kerachole
        [2619] = new(Damage: 0.10f),   // Taurochole
        [3003] = new(Damage: 0.10f),   // Holos
        [3365] = new(HealerPotency: 300f),   // Holosakos
        [2607] = new(HealerPotency: 540f),   // Eukrasian Diagnosis
        [2609] = new(HealerPotency: 360f),   // Eukrasian Prognosis
        [2612] = new(HealerPotency: 300f),   // Haima
        [2613] = new(HealerPotency: 200f),   // Panhaima

        // Melee
        [1179] = new(Damage: 0.20f),   // Riddle of Earth
        [488]  = new(ShieldHp: 0.20f), // Shade Shift
        [1232] = new(Damage: 0.10f),   // Third Eye
        [3853] = new(Damage: 0.10f),   // Tengentsu
        [3854] = new(Damage: 0.10f),   // Tengentsu's Foresight
        [2597] = new(ShieldHp: 0.10f), // Crest of Time Borrowed

        // Physical ranged
        [1934] = new(Damage: 0.15f),   // Troubadour
        [1951] = new(Damage: 0.15f),   // Tactician
        [1826] = new(Damage: 0.15f),   // Shield Samba
        [2697] = new(ShieldHp: 0.05f), // Improvised Finish, without Rising Rhythm

        // Casters
        [2707] = new(Magic: 0.10f),    // Magick Barrier
        [168]  = new(ShieldHp: 0.30f), // Manaward
        [2702] = new(ShieldHp: 0.20f), // Radiant Aegis
        [3686] = new(ShieldHp: 0.20f), // Tempera Coat
        [3687] = new(ShieldHp: 0.10f), // Tempera Grassa
    };

    internal static Mitigation Of(SimStatus status) => status.Worth ?? ByStatusId.GetValueOrDefault(status.StatusId);

    // The single damage reduction that would let a full-HP target survive the same hit, 0..1:
    // 0.5 means a hit of twice its max HP is survivable. Percentage reductions stack
    // multiplicatively and shrink the hit; shields and bonus max HP add to the pool it lands on.
    public static float Effective(IEnumerable<ushort> statusIds, DamageType type)
        => Effective(statusIds.Select(id => ByStatusId.GetValueOrDefault(id)), type, tank: true);

    internal static float Effective(SimCharacter target, DamageType type)
        => Effective(target.ActiveStatuses.Select(Of), type, DamageCheck.IsTank(target));

    internal static float Effective(IEnumerable<Mitigation> held, DamageType type, bool tank)
    {
        var taken = 1f;
        var pool = 1f;
        var block = 0f;
        foreach (var m in held)
        {
            taken *= (1f - m.Damage) * (1f - (type.IsMagic ? m.Magic : type.IsPhysical ? m.Physical : 0f));
            block = MathF.Max(block, m.Block);
            pool += m.ShieldFractionOfMaxHp(tank) + m.MaxHp;
        }
        return 1f - taken * (1f - block) / pool;
    }

    // Banked shield as a fraction of max HP: what the gold overlay on the HP bar shows.
    internal static float ShieldFraction(SimCharacter target)
        => target.ActiveStatuses.Sum(s => Of(s).ShieldFractionOfMaxHp(DamageCheck.IsTank(target)));

    // The shield buckets a profiled hit may soak from: one per bucket the health state holds, in grant
    // order, each counted only while its grantor status is active.
    internal static List<(SimStatus Status, int Amount)> Absorbable(SimCharacter target)
    {
        var list = new List<(SimStatus, int)>();
        if (target.Health is not { } hp) return list;
        foreach (var bucket in hp.Absorbs)
            if (FindStatus(target, bucket.StatusId) is { } granted && Of(granted).IsShield)
                list.Add((granted, bucket.Amount));
        return list;
    }

    internal static int AbsorbableTotal(SimCharacter target) => Absorbable(target).Sum(s => s.Amount);

    // The bucket a shield status is worth on its holder, in HP.
    internal static int ShieldAmount(SimCharacter target, Mitigation worth)
        => target.Health is { } health ? DamageModel.AbsorbAmount(worth, health.MaxHp, DamageCheck.IsTank(target)) : 0;

    private static SimStatus? FindStatus(SimCharacter target, ushort statusId)
    {
        foreach (var status in target.ActiveStatuses)
            if (status.StatusId == statusId) return status;
        return null;
    }

    // A shield is used up by the hit it was counted against. A status carries either a
    // shield or a reduction, never both, so dropping the whole status loses nothing else.
    public static void SpendShields(SimCharacter target)
    {
        foreach (var status in target.ActiveStatuses)
            if (!status.FromBot && Of(status).IsShield) StatusReactions.Break(target, status);
    }
}
