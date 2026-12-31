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
    // Mitigation percentage reductions. Shield and max-HP fractions are not part of it; a guaranteed
    // block is, taking the larger of the blocks held, as Mitigation.Effective does.
    public static float Reductions(IEnumerable<Mitigation> held, DamageType type)
    {
        var taken = 1f;
        var block = 0f;
        foreach (var m in held)
        {
            taken *= (1f - m.Damage) * (1f - (type.IsMagic ? m.Magic : type.IsPhysical ? m.Physical : 0f));
            block = MathF.Max(block, m.Block);
        }
        return 1f - taken * (1f - block);
    }

    // What a status's shield bucket holds, in HP.
    public static int AbsorbAmount(Mitigation m, uint maxHp, bool tank)
        => (int)(m.ShieldFractionOfMaxHp(tank) * maxHp);

    public static bool Active => Plugin.Config.RealHealth && (Plugin.Game is not { } game || game.World.Health.Active);

    internal static event Action<SimCharacter, int>? Damaged;

    internal static void NotifyDamaged(SimCharacter target, int hpLoss)
    {
        if (hpLoss > 0) Damaged?.Invoke(target, hpLoss);
    }

    // Whether a hit a tank is asked to mitigate goes by its number instead of by a threshold. Not for a human who has
    // mitigation switched off.
    public static bool DecidesFor(EnemyAction action, SimCharacter target, VulnSpec spec, Severity severity, SimParty party, int count)
        => Active && DamageCheck.IsTank(target)
           && (severity.Kind == SeverityKind.TankBuster || severity.MinMitigation > 0f)
           && spec.Vulnerabilities.All(v => v.RequiredMitigation is not null || !target.HasStatus(v.StatusId))
           && (party.IsBotDriven(target) || Mitigation.Required)
           && Unmitigated(action, target, count) > 0;

    // Holmgang and Living Dead cut nothing: they keep the last HP.
    private static readonly ushort[] KeepsLastHp = [409, LivingDead.Status, LivingDead.WalkingDead];

    public static bool HoldsOn(SimCharacter target) => KeepsLastHp.Any(target.HasStatus);

    // The profile's unmitigated hit for this action and target, 0 when the profile has none.
    public static int Unmitigated(EnemyAction action, SimCharacter target, int count)
        => UnmitigatedFor(action, target is ISimPartyMember { Role: { } role } ? RoleOf(role) : PartyRoleKind.Dps, count);

    public static int UnmitigatedFor(EnemyAction action, PartyRoleKind role, int count)
    {
        if (!FruP1Damage.Hits.TryGetValue(action.ActionId, out var roles) || roles.For(role).Unmitigated <= 0) return 0;
        // A shared hit is listed by the headcount it took; a count the table never saw (or a role it
        // left out at that count) falls back to the action's one-target hit rather than to nothing.
        if (FruP1Damage.Stacks.TryGetValue(action.ActionId, out var byCount)
            && byCount.GetValueOrDefault(count).For(role).Unmitigated is > 0 and var stacked)
            return stacked;
        return roles.For(role).Unmitigated;
    }

    public static PartyRoleKind RoleOf(PartyRole role) => role.IsTank() ? PartyRoleKind.Tank : role.IsDps() ? PartyRoleKind.Dps : PartyRoleKind.Healer;

    // What cuts a hit of `type` from this caster: the target's own statuses, and the debuffs on the caster (Reprisal, Feint).
    public static float Reductions(SimCharacter caster, SimCharacter target, DamageType type)
        => Reductions(target.ActiveStatuses.Concat(caster is SimEnemy enemy ? enemy.ActsFor.ActiveStatuses : []).Where(s => !KeepsLastHp.Contains(s.StatusId)).Select(Mitigation.Of), type);
}
