using System.Collections.Generic;
using System.Linq;
using AnoMech.Core.EnemyActions;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.SimObjects;

namespace AnoMech.Core.UserActions;

// What a hit does to its survivor's own statuses (SimStatus.Broken, Struck). The sim has no HP, so a barrier that
// brings something about once absorbed is gone with the first hit; an auto-attack is too weak for that.
internal static class StatusReactions
{
    private const uint AutoAttackCategory = 1;

    // held: what the target had up as it was hit; a barrier renewed by the hit itself takes the next one.
    // A shield is used up by whatever the hit left of its bucket, not by being touched; a reduction
    // with a Broken hook still goes with the first hit that wasn't a weak one. With the sim's HP
    // counting shields (RealHealth), the hit goes through it instead, and a bucket it empties is what
    // takes the status off (EnemyActionHandler.LandHit).
    public static void Hit(SimCharacter target, IReadOnlyList<SimStatus> held, uint actionId, bool profiled = false)
    {
        if (!Natives.UserActions.Enabled || target is not ISimPartyMember) return;
        var weak = Natives.Data.Action(actionId)?.ActionCategory == AutoAttackCategory;
        foreach (var status in held)
        {
            if (!status.IsActive) continue;
            status.Struck?.Invoke();
            if (weak || status.Broken is null) continue;
            if (!profiled || !Mitigation.Of(status).IsShield) Break(target, status);
        }
    }

    public static void Break(SimCharacter target, SimStatus status)
    {
        var broken = status.Broken;
        target.RemoveStatus(status.StatusId, sourceObject: status.SourceObject);
        broken?.Invoke();
    }

    // A shield the hit used up, which has already been taken off: only its broken hook runs.
    public static void BreakThrough(SimCharacter target, SimStatus status) => status.Broken?.Invoke();
}

// Living Dead turns into Walking Dead with the hit that would have killed. The healing it then asks for isn't simulated.
internal static class LivingDead
{
    public const ushort Status = 810, WalkingDead = 811;
    private const float WalkingSeconds = 10f;

    public static void Hold(SimCharacter target, DamageType type, float required)
    {
        if (!target.HasStatus(Status)) return;
        var without = target.ActiveStatuses.Where(s => s.StatusId != Status && !s.FromBot).Select(Mitigation.Of);
        if (Mitigation.Effective(without, type, DamageCheck.IsTank(target)) >= required) return;
        Turn(target);
    }

    // It has just kept the holder up.
    public static void Turn(SimCharacter target)
    {
        if (!target.HasStatus(Status)) return;
        target.RemoveStatus(Status);
        target.AddStatus(WalkingDead, WalkingSeconds);
    }
}
