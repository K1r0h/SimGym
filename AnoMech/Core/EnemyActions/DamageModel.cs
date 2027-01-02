using System;
using System.Collections.Generic;
using System.Linq;
using AnoMech.Core.Game.Party;
using AnoMech.Core.SimObjects;
using AnoMech.Core.UserActions;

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
        if (hpLoss <= 0) return;
        Macrocosmos.Compile(target, hpLoss);
        Damaged?.Invoke(target, hpLoss);
    }

    // Whether a hit a tank is asked to mitigate goes by its number instead of by a threshold. Not for a human who has
    // mitigation switched off.
    public static bool DecidesFor(EnemyAction action, SimCharacter target, VulnSpec spec, Severity severity, SimParty party, int count)
        => Active && DamageCheck.IsTank(target)
           && (severity.Kind == SeverityKind.TankBuster || severity.MinMitigation > 0f)
           && (spec.Vulnerabilities.All(v => v.RequiredMitigation is not null || !target.HasStatus(v.StatusId)) || Profile?.Places.ContainsKey(action.ActionId) == true
               || Profile?.Vulnerable.ContainsKey(action.ActionId) == true)
           && (party.IsBotDriven(target) || Mitigation.Required)
           && Unmitigated(action, target, count) > 0;

    // Holmgang and Living Dead cut nothing: they keep the last HP.
    private static readonly ushort[] KeepsLastHp = [409, LivingDead.Status, LivingDead.WalkingDead, LivingDead.UndeadRebirth];

    public static bool HoldsOn(SimCharacter target) => KeepsLastHp.Any(target.HasStatus);

    public static bool LeavesOneHp(EnemyAction action) => Active && Profile?.LeavesOneHp.Contains(action.ActionId) == true;

    public static void TakeAllButOne(SimCharacter target)
    {
        if (!target.IsAlive() || target.Health is not { Hp: > 1 } health || target is not ISimPartyMember) return;
        var loss = (int)health.Hp - 1;
        health.SetHp(1);
        target.HealthChanged();
        NotifyDamaged(target, loss);
    }

    // The profile's unmitigated hit for this action and target, 0 when the profile has none.
    public static int Unmitigated(EnemyAction action, SimCharacter target, int count)
    {
        if (Profile is not { } profile) return 0;
        var amount = profile.Unmitigated(action.ActionId, KindOf(target), count);
        return profile.Vulnerable.TryGetValue(action.ActionId, out var more) && target.HasStatus(more.StatusId) ? (int)(amount * more.Factor) : amount;
    }

    // The same for a hit that also goes by the target's place in it, front first.
    public static int Unmitigated(EnemyAction action, SimCharacter target, int count, int place)
    {
        if (Profile?.Places.TryGetValue(action.ActionId, out var placed) != true || placed is null || place < 0) return Unmitigated(action, target, count);
        var amount = placed.At(place).For(KindOf(target)).Unmitigated;
        return DamageCheck.IsTank(target) && target.HasStatus(placed.Vulnerability) ? (int)(amount * placed.TankFactor) : amount;
    }

    public static bool SurvivorsTakeIt(EnemyAction action) => Active && Profile?.SurvivorsTakeIt.Contains(action.ActionId) == true;

    private static DamageProfile? Profile => Plugin.Game?.World.Health.Profile;

    private static PartyRoleKind KindOf(SimCharacter who) => who is ISimPartyMember { Role: var role } ? RoleOf(role) : PartyRoleKind.Dps;

    // A damage over time just put on a party member: the mitigation up now holds for all its ticks.
    public static void StartTicks(SimCharacter caster, SimCharacter target, ushort statusId, DamageType type)
    {
        if (!Active || target is not ISimPartyMember || Profile?.Ticks.TryGetValue(statusId, out var roles) != true) return;
        var amount = (int)(roles.For(KindOf(target)).Unmitigated * (1f - Reductions(caster, target, type)));
        if (amount > 0) HealTicker.WatchDamage(target, statusId, amount, caster);
    }

    public static PartyRoleKind RoleOf(PartyRole role) => role.IsTank() ? PartyRoleKind.Tank : role.IsDps() ? PartyRoleKind.Dps : PartyRoleKind.Healer;

    // What cuts a hit of `type` from this caster: the target's own statuses, and the debuffs on the caster (Reprisal, Feint).
    public static float Reductions(SimCharacter caster, SimCharacter target, DamageType type)
        => Reductions(target.ActiveStatuses.Concat(caster is SimEnemy enemy ? enemy.ActsFor.ActiveStatuses : []).Where(s => !KeepsLastHp.Contains(s.StatusId)).Select(Mitigation.Of), type);
}
