using System.Collections.Generic;
using System.Linq;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.SimObjects;
using static AnoMech.Core.UserActions.SupportEffects;

namespace AnoMech.Core.UserActions;

// What actions heal on top of what JobActions has them do: the tanks' and damage dealers' own heals, and what healers'
// shields and statuses heal besides. Potencies from the job guide of patch 7.5, checked against FRU kills. Only with real HP.
// Not in here: Life Surge, Kardia, Exaltation's and Excogitation's late heals, Macrocosmos, Haima's leftovers, and the
// second circle of Curing Waltz.
internal static class JobHeals
{
    private const uint Spell = 2, Weaponskill = 3;
    private const ushort Bloodbath = 84, Bloodwhetting = 2678, NascentFlash = 1857, NascentGlint = 1858, LivingDead = 810, WalkingDead = 811;
    private const float Everywhere = 100f;

    private static readonly Dictionary<uint, IActionEffect[]> Actions = new()
    {
        // PLD
        [3541]  = [Clemency()],
        [3540]  = [Heal(Party(30f), 400f)],   // Divine Veil
        [7384]  = [Heal(Self, 400f)], [16458] = [Heal(Self, 400f)],   // Holy Spirit, Holy Circle
        [16459] = [Heal(Self, 400f)], [25748] = [Heal(Self, 400f)], [25749] = [Heal(Self, 400f)], [25750] = [Heal(Self, 400f)],   // Confiteor and the Blades
        [3542]  = [Hot(Self)], [25746] = [Hot(Self)], [7382] = [Hot(Target)],   // Sheltron, Holy Sheltron, Intervention: Knight's Benediction

        // WAR
        [42]    = [Combo(Heal(Self, 250f))],   // Storm's Path
        [40]    = [new HealShareEffect(Self, 0.20f)],   // Thrill of Battle
        [7388]  = [Heal(Party(30f), 300f), Hot(Party(30f))],   // Shake It Off
        [3552]  = [Heal(Self, 1200f), Hot(Self)],   // Equilibrium
        [44]    = [Hot(Self)], [36923] = [Hot(Self)],   // Damnation: Primeval Impulse

        // DRK
        [3632]  = [Combo(Heal(Self, 300f))],   // Souleater
        [3643]  = [Heal(Self, 500f)], [3641] = [Heal(Self, 500f)],   // Carve and Spit, Abyssal Drain
        [3636]  = [Late(Self, 3902, 1200f)], [36927] = [Late(Self, 3902, 1200f)],   // Shadowed Vigil: Vigilant

        // GNB
        [16139] = [Combo(Heal(Self, 200f))],   // Brutal Shell
        [16151] = [Hot(Target)],   // Aurora
        [16148] = [new HealShareEffect(Self, 0.20f)], [36935] = [new HealShareEffect(Self, 0.20f)],   // Great Nebula
        [16161] = [Late(Target, 2685, 900f)], [25758] = [Late(Target, 2685, 900f)],   // Heart of Corundum: Catharsis

        // Damage dealers
        [7541]  = [Heal(Self, 800f)],   // Second Wind
        [7394]  = [Hot(Self)], [36944] = [Heal(Party(5f), 500f)],   // Riddle of Earth: Earth's Resolve; Earth's Reply
        [36962] = [Hot(Self)],   // Tengentsu
        [24404] = [Hot(Party(Everywhere))],   // Arcane Crest
        [16015] = [Heal(Party(5f), 300f)], [16014] = [Hot(Party(Everywhere))],   // Curing Waltz, Improvisation
        [7514]  = [Heal(Target, 500f)],   // Vercure
        [34682] = [Heal(Party(30f), 400f)],   // Star Prism

        // Healers
        [37011] = [Hot(Target)],   // Divine Caress: Divine Aura
        [188]   = [Hot(Party(Everywhere))],   // Sacred Soil
        [16543] = [Heal(Party(20f), 300f)], [16546] = [Heal(Party(30f), 250f)],   // Fey Blessing, Consolation
        [3601]  = [Heal(Party(30f), 250f)], [37030] = [Heal(Party(30f), 250f)],   // Aspected Helios, Helios Conjunction
        [16556] = [Heal(Target, 200f)], [7445] = [Heal(Party(20f), 400f)],   // Celestial Intersection, Lady of Crowns
        [37034] = [Heal(Party(30f), 100f)], [24310] = [Heal(Party(30f), 300f)], [24318] = [Heal(Party(20f), 600f)],   // Eukrasian Prognosis II, Holos, Pneuma
    };

    public static void Apply(ActionContext ctx)
    {
        if (ctx.Caster.Health is null) return;
        if (Actions.TryGetValue(ctx.ActionId, out var effects))
            foreach (var effect in effects) effect.Apply(ctx);
        Struck(ctx);
    }

    // What the caster's own statuses heal with every hit they land.
    public static void Struck(ActionContext ctx)
    {
        if (ctx.Caster.Health is null || Natives.Data.Action(ctx.ActionId) is not { } action) return;
        var caster = ctx.Caster;
        if (caster.HasStatus(Bloodbath) && Damage(ctx) is > 0f and var damage)
            ctx.OnServer(() => HealModel.Give(caster, (int)(damage * 0.20f), 0, caster, rolls: false));
        if (action.ActionCategory == Weaponskill && caster.HasStatus(Bloodwhetting))
            new HealEffect(Self, 400f).Apply(ctx);
        if (action.ActionCategory == Weaponskill && caster.HasStatus(NascentFlash))
            new HealEffect(c => ActionTargets.PartyWithin(c.Caster.Position, Everywhere).Where(m => m == c.Caster || m.HasStatus(NascentGlint)), 400f).Apply(ctx);
        if (action.ActionCategory is Weaponskill or Spell && (caster.HasStatus(LivingDead) || caster.HasStatus(WalkingDead)))
            new HealEffect(Self, 1500f).Apply(ctx);
    }

    private static float Damage(ActionContext ctx)
        => ctx.Caster is ISimPartyMember member && ActionDamage.Of(member.ClassJob) is { } job && job.Actions.TryGetValue(ctx.ActionId, out var hit) ? hit.Damage : 0f;

    private static IActionEffect Combo(params IActionEffect[] inner) => new ComboEffect(inner);

    // Half of it comes back to its caster, unless it went to them.
    private static IActionEffect Clemency() => new DoEffect(ctx =>
    {
        foreach (var member in Target(ctx).ToList())
        {
            new HealEffect(_ => [member], 1000f).Apply(ctx);
            if (member != ctx.Caster) new HealEffect(Self, 500f).Apply(ctx);
        }
    });

    // Heals once: as the status runs out, or before that as its holder is at half their HP.
    private static IActionEffect Late(Recipients who, ushort statusId, float potency) => new DoEffect(ctx =>
    {
        var amount = HealModel.Amount(potency, ctx.Caster);
        foreach (var member in who(ctx).ToList())
        {
            if (member.FindStatus(statusId) is not { } status) continue;
            status.RanOut = () => HealModel.Give(member, amount, 0, ctx.Caster);
            HealTicker.WatchForHalf(member, status, amount, ctx.Caster);
        }
    });
}
