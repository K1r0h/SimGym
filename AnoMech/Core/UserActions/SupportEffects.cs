using System;
using System.Collections.Generic;
using System.Linq;
using AnoMech.Core.EnemyActions;
using AnoMech.Core.Native.Implementations;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.SimObjects;
using AnoMech.Core.UserActions.Jobs;

namespace AnoMech.Core.UserActions;

// The defensive, healing and utility effects a plain status grant can't express, for the JobActions table. Whom a
// status goes to is a Recipients; what follows from it later hangs on the SimStatus (Broken, Struck, RanOut).
internal static class SupportEffects
{
    public delegate IEnumerable<SimCharacter> Recipients(ActionContext ctx);

    public static readonly Recipients Self = ctx => [ctx.Caster];
    public static readonly Recipients Target = ActionTargets.Friendly;
    public static Recipients Party(float range) => ctx => ActionTargets.PartyWithin(ctx.Caster.Position, range);
    public static Recipients Others(float range) => ctx => ActionTargets.PartyWithin(ctx.Caster.Position, range).Where(m => m != ctx.Caster);
    public static Recipients Holding(Recipients who, ushort statusId) => ctx => who(ctx).Where(m => m.HasStatus(statusId)).ToList();

    // then: what else comes with each grant, by the status and who holds it.
    public static IActionEffect Give(Recipients who, ushort statusId, float duration, ushort? param = null, Action<ActionContext, SimCharacter, SimStatus>? then = null)
        => new DoEffect(ctx =>
        {
            foreach (var member in who(ctx).ToList())
            {
                var status = ctx.Grant(member, statusId, duration, param);
                then?.Invoke(ctx, member, status);
            }
        });

    public static IActionEffect Give(Recipients who, ushort statusId, float duration, Mitigation worth, ushort? param = null)
        => new DoEffect(ctx =>
        {
            foreach (var member in who(ctx).ToList())
                ctx.Grant(member, statusId, duration, param, worth);
        });

    // The bucket a shield status just granted, as RealHealth counts it: the share its mitigation is
    // worth against the holder's own max HP.
    public static void GrantShield(SimCharacter member, ushort statusId, Mitigation worth)
    {
        var amount = ShieldAmount(member, statusId, worth);
        if (amount > 0) member.AddAbsorb(statusId, amount);
    }

    public static int ShieldAmount(SimCharacter member, ushort statusId, Mitigation worth)
        => worth.IsShield && member.Health is { } health ? DamageModel.AbsorbAmount(worth, health.MaxHp, DamageCheck.IsTank(member)) : 0;

    public static IActionEffect Take(Recipients who, params ushort[] statusIds) => new DoEffect(ctx =>
    {
        foreach (var member in who(ctx).ToList())
            foreach (var id in statusIds) member.RemoveStatus(id);
    });

    // Direct healing at the spell's potency, on the same recipients a grant would go to.
    public static IActionEffect Heal(Recipients who, float potency) => new HealEffect(who, potency);

    // Registers the holders of a heal-over-time status so its ticks land; the table carries the potency.
    public static IActionEffect Hot(Recipients who) => new HealOverTime(who);

    // Adds to the time left of the caster's own, up to `max` seconds; `grants`: also when it isn't up.
    public static IActionEffect Extend(ushort statusId, float seconds, float max, bool grants) => new DoEffect(ctx =>
    {
        var left = ctx.Caster.FindStatus(statusId)?.RemainingTime ?? 0f;
        if (left > 0f || grants) ctx.Grant(ctx.Caster, statusId, MathF.Min(left + seconds, max));
    });

    // A stack; the last one turns them all into another status.
    public static IActionEffect BuildUp(ushort statusId, float duration, int stacks, ushort into, float intoDuration) => new DoEffect(ctx =>
    {
        if (ctx.Grant(ctx.Caster, statusId, duration, 1).Stacks < stacks) return;
        ctx.Caster.RemoveStatus(statusId);
        ctx.Grant(ctx.Caster, into, intoDuration);
    });

    public static IActionEffect Recast(uint actionId, float seconds) => new DoEffect(ctx => Hasten(ctx, actionId, seconds));

    private static void Hasten(ActionContext ctx, uint actionId, float seconds)
    {
        if (ctx.CasterIsPlayer) RecastTimes.Advance(actionId, seconds);
    }

    private static void Add(ActionContext ctx, ResourceGauge gauge, int amount) => new GaugeEffect(gauge, amount).Apply(ctx);

    // The caster's own status keeps up an area that gives another every few seconds to the party inside.
    // endsTogether: the given one goes as the caster's own runs out, not some seconds later.
    public static IActionEffect Area(ushort ownStatus, float duration, ushort givenStatus, float range, bool follows = false, bool selfOnly = false, ushort? param = null, bool endsTogether = false, uint circle = 0)
        => new AreaEffect(ownStatus, duration, givenStatus, range, follows, selfOnly, param, endsTogether, circle);

    private sealed class AreaEffect(ushort ownStatus, float duration, ushort givenStatus, float range, bool follows, bool selfOnly, ushort? param, bool endsTogether, uint circle) : IActionEffect
    {
        private const float GivenSeconds = 5f;

        public void Apply(ActionContext ctx)
        {
            var at = ctx.PlacedAt();
            ctx.OnServer(() =>
            {
                var own = duration > 0f ? ctx.Grant(ctx.Caster, ownStatus, duration, param) : ctx.Caster.FindStatus(ownStatus);
                if (own is null) return;
                void GiveTo(SimCharacter member) => member.AddStatus(givenStatus, endsTogether ? MathF.Min(GivenSeconds, own.RemainingTime) : GivenSeconds);
                bool Inside() => ActionTargets.PartyWithin(follows ? ctx.Caster.Position : at, range).Contains(ctx.Caster);
                // Circle of Power and Inspiration come on the way in and go on the way out (from logs), renewed in between.
                var inside = ctx.Caster.HasStatus(givenStatus);
                var drawn = circle != 0 ? GroundCircles.Place(circle, at, range, ctx.Caster) : null;
                AuraHandler.Start(own, () =>
                {
                    foreach (var member in ActionTargets.PartyWithin(follows ? ctx.Caster.Position : at, range))
                        if (!selfOnly || member == ctx.Caster) GiveTo(member);
                }, !selfOnly ? null : () =>
                {
                    var now = Inside();
                    if (now && !inside) GiveTo(ctx.Caster);
                    else if (!now && inside) ctx.Caster.RemoveStatus(givenStatus);
                    inside = now;
                }, ended: () => drawn?.Despawn());
            });
        }
    }

    // Its picture where it was placed, or around the caster, for as long as the caster has the status.
    public static IActionEffect Drawn(uint vfx, ushort whileStatus, float radius) => new DoEffect(ctx =>
    {
        if (ctx.Caster.FindStatus(whileStatus) is not { } status || GroundCircles.Place(vfx, ctx.PlacedAt(), radius, ctx.Caster) is not { } drawn) return;
        AuraHandler.Start(status, () => { }, ended: drawn.Despawn);
    });

    // Under the enemy it hits.
    public static IActionEffect DrawnUnderTarget(uint vfx, float seconds, float radius) => new DoEffect(ctx =>
    {
        if (ActionTargets.Hostile(ctx).FirstOrDefault() is not { } enemy || GroundCircles.Place(vfx, enemy.Position, radius, ctx.Caster) is not { } drawn) return;
        AuraHandler.After(seconds, drawn.Despawn);
    });

    // -- tanks --

    // Weaker than Holy Sheltron's, though Knight's Resolve is one status for both.
    public static IActionEffect Intervention() => new DoEffect(ctx =>
    {
        const ushort intervention = 1174, resolve = 2675, benediction = 2676;
        var boosted = ctx.Caster.HasStatus(Rampart) || Guardians.Any(ctx.Caster.HasStatus);
        foreach (var member in Target(ctx))
        {
            ctx.Grant(member, intervention, 8f).Worth = new Mitigation(Damage: boosted ? 0.20f : 0.10f);
            ctx.Grant(member, resolve, 4f).Worth = new Mitigation(Damage: 0.10f);
            ctx.Grant(member, benediction, 12f);
        }
    });

    private const ushort Rampart = 1191;
    private static readonly ushort[] Guardians = [74, 3829];

    public static IActionEffect ShakeItOff() => new DoEffect(ctx =>
    {
        ushort[] dispelled = [87, 89, 3832, 735, 2678];   // Thrill of Battle, Vengeance, Damnation, Raw Intuition, Bloodwhetting
        var count = dispelled.Count(ctx.Caster.HasStatus);
        foreach (var id in dispelled) ctx.Caster.RemoveStatus(id);
        foreach (var member in Target(ctx))
        {
            var worth = new Mitigation(ShieldHp: 0.15f + 0.02f * count);
            ctx.Grant(member, 1457, 30f, worth: worth);
            ctx.Grant(member, 2108, 15f);
        }
    });

    // The healing over time comes with the first hit, or as it ends.
    public static void Primeval(ActionContext ctx, SimCharacter warrior, SimStatus damnation)
        => damnation.Struck = damnation.RanOut = () =>
        {
            damnation.Struck = damnation.RanOut = null;
            warrior.AddStatus(3900, 15f);
        };

    public static void DarkArts(ActionContext ctx, SimCharacter holder, SimStatus night)
        => night.Broken = () => Add(ctx, JobActions.DrkDarkArts, 1);

    // Passed on with Heart of Stone or Corundum to somebody else.
    public static IActionEffect ShareBrutalShell() => new DoEffect(ctx =>
    {
        const ushort brutalShell = 1898;
        if (!ctx.Caster.HasStatus(brutalShell)) return;
        foreach (var member in Target(ctx).Where(m => m != ctx.Caster)) ctx.Grant(member, brutalShell, 30f);
    });

    // -- healers --

    public static void Next(SimStatus status, SimCharacter holder, ushort followedBy, float seconds)
        => status.Broken = status.RanOut = () => holder.AddStatus(followedBy, seconds);

    public static void ThenDivineAura(ActionContext ctx, SimCharacter holder, SimStatus caress) => Next(caress, holder, 3904, 15f);
    public static void ThenUndyingFlame(ActionContext ctx, SimCharacter holder, SimStatus rekindle) => rekindle.RanOut = () => holder.AddStatus(2705, 15f);

    // Emergency Tactics turns the barrier into healing.
    public static IActionEffect Galvanize(Recipients who, float potency) => new HoldingEffect(792, spend: true, [], [Give(who, 297, 30f, new Mitigation(HealerPotency: potency))]);

    // Critical under Recitation, which adds a second barrier. Only Adloquium (185), Succor (186)
    // and Concitation (37013) take Recitation: Manifestation (37015) and Accession (37016) are the
    // Seraphism buttons, which Recitation does not name, so they get Galvanize alone.
    public static IActionEffect[] Adloquium(float potency) =>
    [
        new HoldingEffect(1896, spend: true,
            [new HoldingEffect(792, spend: true, [], [Give(Target, 297, 30f, new Mitigation(HealerPotency: potency)), Give(Target, 1918, 30f, new Mitigation(HealerPotency: potency))])],
            [Galvanize(Target, potency)]),
    ];

    // Recitation makes Succor and Concitation critical too, but only a critical Adloquium grants
    // Catalyze (1918): the party gets one larger Galvanize. Potency is the non-critical barrier.
    public static IActionEffect[] Succor(float potency) =>
    [
        new HoldingEffect(1896, spend: true,
            [new HoldingEffect(792, spend: true, [], [Give(Target, 297, 30f, new Mitigation(HealerPotency: potency * CriticalBarrier))])],
            [Galvanize(Target, potency)]),
    ];

    // A critical barrier is 1.4x the non-critical one (the crit multiplier is at least 1.4; its
    // upper end depends on the job and gear).
    private const float CriticalBarrier = 1.4f;

    // The target's barrier, for the time it has left, on everybody around them.
    public static IActionEffect Deploy() => new DoEffect(ctx =>
    {
        var target = Plugin.Game?.World.Party.ActiveMembers().FirstOrDefault(m => (ulong)m.GameObjectId == ctx.TargetId) ?? ctx.Caster;
        if (target.FindStatus(297) is not { } galvanize) return;
        foreach (var member in ActionTargets.PartyWithin(target.Position, 30f).Where(m => m != target))
        {
            ctx.Grant(member, 297, galvanize.RemainingTime, worth: Mitigation.Of(galvanize));
        }
    });

    // The pet's own buff, given around the Scholar: no pet is simulated. Seraph has her own version.
    public static IActionEffect Fairy(ushort eos, ushort seraph, float duration, float range) => new DoEffect(ctx =>
    {
        var status = ctx.CasterIsPlayer && ScholarStateHandler.SeraphIsOut ? seraph : eos;
        foreach (var member in ActionTargets.PartyWithin(ctx.Caster.Position, range)) ctx.Grant(member, status, duration);
    });

    // A barrier that comes back while its stacks last; each new one gets a fresh bucket.
    public static IActionEffect Renewing(Recipients who, ushort barrier, ushort stacks) => new DoEffect(ctx =>
    {
        const float lasts = 15f;
        foreach (var member in who(ctx).ToList())
        {
            ctx.Grant(member, stacks, lasts, 5);
            Renew(ctx.Grant(member, barrier, lasts), member, stacks);
        }
    });

    private static void Renew(SimStatus barrier, SimCharacter member, ushort stacks)
    {
        GrantShield(member, barrier.StatusId, Mitigation.Of(barrier));
        barrier.Broken = () =>
        {
            if (member.FindStatus(stacks) is not { RemainingTime: > 0f and var left }) return;
            member.RemoveStatus(stacks, stacks: 1);
            Renew(member.AddStatus(barrier.StatusId, left), member, stacks);
        };
    }

    // Addersting when the hit uses up Eukrasian Diagnosis on anyone, or Eukrasian Prognosis on the Sage.
    public static void Stings(ActionContext ctx, SimCharacter holder, SimStatus barrier)
    {
        if (barrier.StatusId == 2607 || holder == ctx.Caster) barrier.Broken = () => Add(ctx, JobActions.SgeAddersting, 1);
    }

    public static IActionEffect Kardia() => new DoEffect(ctx =>
    {
        const ushort kardia = 2604, kardion = 2605;
        if (Target(ctx).FirstOrDefault() is not { } on) return;
        foreach (var member in Party(float.MaxValue)(ctx)) member.RemoveStatus(kardion);
        ctx.Grant(ctx.Caster, kardia, 0f);
        ctx.Grant(on, kardion, 0f);
    });

    // -- damage dealers --

    public static void EarthsResolve(ActionContext ctx, SimCharacter monk, SimStatus riddle) => riddle.Struck = () => monk.AddStatus(1180, 15f);

    // Third Eye and Tengentsu take one hit.
    public static void TakesOne(ActionContext ctx, SimCharacter samurai, SimStatus eye) => eye.Struck = () =>
    {
        samurai.RemoveStatus(eye.StatusId);
        Add(ctx, JobActions.SamKenki, 10);
        if (eye.StatusId == 3853) samurai.AddStatus(3854, 9f, unchecked((ushort)-10));
    };

    public static void CrestReturns(ActionContext ctx, SimCharacter reaper, SimStatus crest) => crest.Broken = () =>
    {
        foreach (var member in ActionTargets.PartyWithin(reaper.Position, 15f)) member.AddStatus(2598, 15f);
    };

    // A stack from everyone in the circle, as each lands their next action: spread as it is in real pulls.
    public static IActionEffect ImmortalSacrifices() => new DoEffect(ctx =>
    {
        // Each member gives one with their next weaponskill or spell: the median of twelve real ones, give or take.
        float[] comes = [1.15f, 1.35f, 1.6f, 1.9f, 2.1f, 2.4f, 2.8f, 3.3f];
        var party = ActionTargets.PartyWithin(ctx.Caster.Position, 30f).Where(m => m.IsAlive()).ToList();
        for (var i = 0; i < party.Count; i++)
        {
            var giver = party[i];
            AuraHandler.After(comes[i] + 0.2f * (ctx.Rng.NextSingle() - 0.5f), () =>
            {
                if (ctx.Caster.IsAlive() && giver.IsAlive()) ctx.Caster.AddStatus(2592, 30f, 1);
            });
        }
    });

    // By how long the Dancer has kept Improvisation up.
    public static IActionEffect ImprovisedFinish() => new DoEffect(ctx =>
    {
        const ushort improvisation = 1827, rhythm = 2696;
        float[] shield = [0.05f, 0.06f, 0.07f, 0.08f, 0.10f];
        var stacks = Math.Min(ctx.Caster.FindStatus(rhythm)?.Stacks ?? 0, shield.Length - 1);
        ctx.Caster.RemoveStatus(rhythm);
        ctx.Caster.RemoveStatus(improvisation);
        foreach (var member in Party(8f)(ctx))
        {
            ctx.Grant(member, 2697, 30f, worth: new Mitigation(ShieldHp: shield[stacks]));
        }
    });

    private const ushort DancePartner = 1824;
    public static readonly Recipients Partner = Holding(Party(float.MaxValue), DancePartner);

    public static void HastensTempera(ActionContext ctx, SimCharacter holder, SimStatus coat)
    {
        const uint temperaCoat = 34685;
        const ushort grassa = 3687;
        if (holder == ctx.Caster) coat.Broken = () => Hasten(ctx, temperaCoat, coat.StatusId == grassa ? 30f : 60f);
    }

    // Aetherhue spells and the like, inside the landscape; the last stack earns Rainbow Bright.
    public static IActionEffect Hyperphantasia() => new DoEffect(ctx =>
    {
        const ushort stacks = 3688, inspiration = 3689, rainbowBright = 3679;
        if (!ctx.Caster.HasStatus(inspiration) || ctx.Caster.FindStatus(stacks) is not { } held) return;
        ctx.Caster.RemoveStatus(stacks, stacks: 1);
        if (held.IsActive) return;
        ctx.Caster.RemoveStatus(inspiration);
        ctx.Grant(ctx.Caster, rainbowBright, 30f);
    });

    // The barrier The Warden's Paean leaves when there is nothing to cleanse.
    public static IActionEffect PaeanBarrier() => new DoEffect(ctx =>
    {
        foreach (var member in Target(ctx).ToList())
            if (!member.ActiveStatuses.Any(s => Natives.Data.Status(s.StatusId) is { CanDispel: true })) ctx.Grant(member, 866, 30f);
    });
}
