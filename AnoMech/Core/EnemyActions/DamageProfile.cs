using System.Collections.Generic;
using System.Linq;

namespace AnoMech.Core.EnemyActions;

// One role's damage for an ability, in HP: the hit with nothing mitigating it, the median that landed,
// and how many rows went into the first number. Both are 0 when the data has no hit for the role.
public readonly record struct HitDamage(int Unmitigated = 0, int Mitigated = 0, int Samples = 0);

public readonly record struct RoleDamage(HitDamage Tank = default, HitDamage Healer = default, HitDamage Dps = default)
{
    public HitDamage For(PartyRoleKind role) => role switch
    {
        PartyRoleKind.Tank => Tank,
        PartyRoleKind.Healer => Healer,
        _ => Dps,
    };
}

// What a fight's hits do to real HP. A hit that isn't in here goes by the rules alone. A zone hands its own to WorldHealth.
public sealed record DamageProfile
{
    // By action id, unmitigated.
    public required IReadOnlyDictionary<uint, RoleDamage> Hits { get; init; }

    // Hits that land on several at once, by action id and how many they took.
    public IReadOnlyDictionary<uint, IReadOnlyDictionary<int, RoleDamage>> Stacks { get; init; } = new Dictionary<uint, IReadOnlyDictionary<int, RoleDamage>>();

    // Damage over time by status id, unmitigated, for one tick (every 3 s).
    public IReadOnlyDictionary<ushort, RoleDamage> Ticks { get; init; } = new Dictionary<ushort, RoleDamage>();

    // Hits that take everyone to their last HP, past shields and mitigation alike.
    public IReadOnlyList<uint> LeavesOneHp { get; init; } = [];

    // Hits that go by how far forward someone stands, by action id.
    public IReadOnlyDictionary<uint, PlacedDamage> Places { get; init; } = new Dictionary<uint, PlacedDamage>();

    // Hits a debuff makes bigger, by action id: the number in Hits is the one without it.
    public IReadOnlyDictionary<uint, VulnerableDamage> Vulnerable { get; init; } = new Dictionary<uint, VulnerableDamage>();

    // Hits whose rules kill whoever fails, and whose number the others still take.
    public IReadOnlyList<uint> SurvivorsTakeIt { get; init; } = [];

    // 0 when there is no number for it.
    public int Unmitigated(uint actionId, PartyRoleKind role, int count)
    {
        if (!Hits.TryGetValue(actionId, out var roles) || roles.For(role).Unmitigated <= 0) return 0;
        // A count the table never saw (or a role it left out at that count) falls back to the action's one-target hit
        // rather than to nothing.
        if (Stacks.TryGetValue(actionId, out var byCount) && byCount.GetValueOrDefault(count).For(role).Unmitigated is > 0 and var stacked) return stacked;
        return roles.For(role).Unmitigated;
    }

    // One fight's phases as one.
    public static DamageProfile Join(params DamageProfile[] phases) => new()
    {
        Hits = phases.SelectMany(p => p.Hits).ToDictionary(),
        Stacks = phases.SelectMany(p => p.Stacks).ToDictionary(),
        Ticks = phases.SelectMany(p => p.Ticks).ToDictionary(),
        Places = phases.SelectMany(p => p.Places).ToDictionary(),
        Vulnerable = phases.SelectMany(p => p.Vulnerable).ToDictionary(),
        SurvivorsTakeIt = phases.SelectMany(p => p.SurvivorsTakeIt).ToArray(),
        LeavesOneHp = phases.SelectMany(p => p.LeavesOneHp).ToArray(),
    };
}

// ByPlace: front first, the last one for everyone behind. A tank who carries Vulnerability takes TankFactor times as much; the
// rules kill anyone else who does.
public sealed record PlacedDamage(IReadOnlyList<RoleDamage> ByPlace, ushort Vulnerability, float TankFactor)
{
    public RoleDamage At(int place) => ByPlace[System.Math.Min(place, ByPlace.Count - 1)];
}

// Who holds the status takes Factor times as much.
public readonly record struct VulnerableDamage(ushort StatusId, float Factor);

// The role class the damage data groups players into.
public enum PartyRoleKind : byte
{
    Tank,
    Healer,
    Dps,
}
