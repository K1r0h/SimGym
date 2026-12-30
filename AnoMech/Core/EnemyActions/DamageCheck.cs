using System;
using System.Linq;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.SimObjects;
using AnoMech.Core.UserActions;

namespace AnoMech.Core.EnemyActions;

internal static class DamageCheck
{
    // A hit the sim decides by a rule rather than by a number, whether it kills or the target has the
    // mitigation to live: the action's severity (Lethal, InstantDeath, a tank buster), a vuln that
    // names a mitigation threshold, or a vuln the target carries that names none (the hit with the
    // wrong debuff). Such a hit stays on the legacy rule/flytext path; the rest of a profiled fight
    // takes its number off HP.
    public static bool IsRuleKill(VulnSpec spec, Severity severity, SimCharacter? target)
        => severity.Kind is SeverityKind.Lethal or SeverityKind.InstantDeath or SeverityKind.TankBuster
           || severity.MinMitigation > 0f
           || spec.Vulnerabilities.Any(v => v.RequiredMitigation is not null || v.TankMitigation is not null)
           || target is not null && spec.Vulnerabilities.Any(v => v.RequiredMitigation is null && v.TankMitigation is null
               && target.FindStatus(v.StatusId) is { } carried && carried.Stacks >= v.MinStacks);

    // Null when the hit is survivable, otherwise why it kills ("" when it simply does). shortOfMitigation: for want of
    // mitigation alone.
    public static string? LethalCause(SimCharacter target, VulnSpec spec, Severity severity, DamageType type, SimParty party, out bool shortOfMitigation)
    {
        shortOfMitigation = false;
        if (spec.Protections.Any(id => target.FindStatus(id) != null)) return null;
        if (severity.Kind is SeverityKind.Lethal or SeverityKind.InstantDeath) return MissingProtection(spec) ?? "";
        var vuln = CarriedVulnerability(target, spec);
        var required = vuln?.RequiredMitigation ?? (IsTank(target) && ChecksMitigation(target, party) ? vuln?.TankMitigation : null);
        if (vuln != null && required == null) return "had vuln up debuff";
        if (severity.Kind == SeverityKind.TankBuster && !IsTank(target)) return "tank buster";
        if (Survives(target, party, MathF.Max(severity.MinMitigation, required ?? 0f), type)) return null;
        shortOfMitigation = true;
        return vuln != null ? "not enough mitigation for a hit with vuln up" : "not enough mitigation";
    }

    private static string? MissingProtection(VulnSpec spec)
        => spec.Protections.Count > 0 ? $"no {Natives.Data.StatusName(spec.Protections[0])}" : null;

    public static bool IsTank(SimCharacter target) => target is ISimPartyMember { Role: PartyRole.OffTank or PartyRole.MainTank };

    private static Vulnerability? CarriedVulnerability(SimCharacter target, VulnSpec spec)
    {
        foreach (var vuln in spec.Vulnerabilities)
        {
            if (target.FindStatus(vuln.StatusId) is not { } status || status.Stacks < vuln.MinStacks) continue;
            DiagnosticLog.Info($"[EnemyAction] {(target as ISimPartyMember)?.Role} is hit carrying vuln up {vuln.StatusId}: needs {(vuln.RequiredMitigation is { } required ? $"{required:P0} mitigation" : vuln.TankMitigation is { } tank ? $"{tank:P0} mitigation from a tank, lethal otherwise" : "nothing, always lethal")}.");
            return vuln;
        }
        return null;
    }

    // Only a human's own statuses (and non-HealerBot party buffs) are checked: a bot always passes. Spends the target's shields.
    private static bool Survives(SimCharacter target, SimParty party, float requiredMitigation, DamageType type)
    {
        if (requiredMitigation <= 0f || !ChecksMitigation(target, party)) return true;
        var held = target.ActiveStatuses.Where(s => !s.FromHealerBot).Select(Mitigation.Of);
        var effective = Mitigation.Effective(held, type, IsTank(target));
        var survives = effective >= requiredMitigation - 0.0005f;
        if (survives) LivingDead.Hold(target, type, requiredMitigation);
        Mitigation.SpendShields(target);
        DiagnosticLog.Info($"[EnemyAction] Mitigation check: {(target as ISimPartyMember)?.Role} has {effective:P1} against {type}, needs {requiredMitigation:P1} -- {(survives ? "survives" : "dies")}.");
        return survives;
    }

    private static bool ChecksMitigation(SimCharacter target, SimParty party)
        => Mitigation.Required && target is ISimPartyMember && !party.IsBotDriven(target);
}
