using System;
using System.Collections.Generic;
using System.Linq;
using AnoMech.Core.Game.Party;
using AnoMech.Core.SimObjects;
using AnoMech.Core.UserActions;
using AnoMech.Scenarios.Fru;

namespace AnoMech.Core.EnemyActions;

// A hit as a real number, for fights whose damage profile is known and RealHealth is on: the table's
// unmitigated value for the action and role, cut by the target's damage reductions, then soaked by
// its shield buckets before HP. A hit the table has no entry for stays on the legacy flytext path.
internal static class DamageModel
{
    // Mitigation percentage reductions. Shield and max-HP fractions are not part of it.
    public static float Reductions(IEnumerable<Mitigation> held, DamageType type)
    {
        var taken = 1f;
        foreach (var m in held)
            taken *= (1f - m.Damage) * (1f - (type.IsMagic ? m.Magic : type.IsPhysical ? m.Physical : 0f));
        return 1f - taken;
    }

    // What a status's shield bucket holds, in HP.
    public static int AbsorbAmount(Mitigation m, uint maxHp, bool tank)
        => (int)(m.ShieldFractionOfMaxHp(tank) * maxHp);

    public static bool Active => Plugin.Config.RealHealth;

    // The profile's unmitigated hit for this action and target, 0 when the profile has none.
    public static int Unmitigated(EnemyAction action, SimCharacter target, int count)
        => UnmitigatedFor(action, target is ISimPartyMember { Role: { } role } ? RoleOf(role) : PartyRoleKind.Dps, count);

    public static int UnmitigatedFor(EnemyAction action, PartyRoleKind role, int count)
    {
        if (!FruP1Damage.Hits.TryGetValue(action.ActionId, out var roles)) return 0;
        if (FruP1Damage.Stacks.TryGetValue(action.ActionId, out var byCount))
            return byCount.TryGetValue(count, out roles) ? roles.For(role).Unmitigated : 0;
        return roles.For(role).Unmitigated;
    }

    public static PartyRoleKind RoleOf(PartyRole role) => role.IsTank() ? PartyRoleKind.Tank : role.IsDps() ? PartyRoleKind.Dps : PartyRoleKind.Healer;

    // The target's stood-down reductions: what its active statuses cut from a hit of `type`.
    public static float Reductions(SimCharacter target, DamageType type)
        => Reductions(target.ActiveStatuses.Select(Mitigation.Of), type);
}
