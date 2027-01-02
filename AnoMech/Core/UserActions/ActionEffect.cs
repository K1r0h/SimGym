using FFXIVClientStructs.FFXIV.Client.Game;
using System;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game;
using AnoMech.Core.Native.Implementations;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.SimObjects;
using AnoMech.Core.UserActions.Jobs;

namespace AnoMech.Core.UserActions;

// What a player action does client-side, standing in for the firewalled server response.
// Composable: leaf effects (Gauge / Status) do the work; wrappers (Combo / Random) gate
// them. Authored via the factory helpers in JobActions (Gauge(...), Status(...), etc.).
internal interface IActionEffect
{
    void Apply(ActionContext ctx);
}

// Per-dispatch state an effect may need. The caster is the local player for a real press, or
// a bot for SimPartyNpc.UseAction. link: the player's, for a press that has to reach the server.
internal sealed class ActionContext(uint actionId, ulong targetId, SimCharacter caster, Random rng, PlayerLink? link = null)
{
    public ulong TargetId { get; } = targetId;
    public uint ActionId { get; } = actionId;
    public SimCharacter Caster { get; } = caster;
    // The job gauge and combo state are the local player's alone.
    public bool CasterIsPlayer => Caster is SimPlayer;
    public Random Rng { get; } = rng;

    // What the server does with the action, once the press has reached it.
    public void OnServer(Action apply)
    {
        if (link is not { Ping: > 0f }) apply();
        else link.AfterOneWay(() => { if (Caster.IsAlive()) apply(); });
    }

    // From inside OnServer: counts there now, and shows when the player hears back. Listed as the caster's own, as in the
    // logs. UNVERIFIED: that the client turns the wings of Passage of Arms by it.
    // worth: what the status mitigates where it isn't its id's usual; a shield then opens its bucket
    // straight away, or once the press is heard back with a ping.
    public SimStatus Grant(SimCharacter who, ushort statusId, float duration, ushort? statusParam = null, Mitigation? worth = null)
    {
        var status = link is { Ping: > 0f }
            ? who.AddUnseenStatus(statusId, duration, statusParam)
            : who.AddStatus(statusId, duration, statusParam);
        if (link is { Ping: > 0f }) link.AfterOneWay(() => status.Reveal(announceGain: true));
        status.GrantedBy(Caster);
        // An earlier press's, where this one refreshed it.
        status.Broken = status.Struck = status.RanOut = null;
        status.Worth = worth;
        status.FromBot = Game.Ai.HealerBot.IsActing;
        var shield = Mitigation.Of(status);
        if (link is not { Ping: > 0f }) SupportEffects.GrantShield(who, statusId, shield);
        else
        {
            var bucket = SupportEffects.ShieldAmount(who, statusId, shield);
            if (bucket > 0) link.AfterOneWay(() => who.AddAbsorb(statusId, bucket));
        }
        return status;
    }

    // Where the action was placed, or its caster. Read it at the press: the next one overwrites it.
    public Vector3 PlacedAt()
        => CasterIsPlayer && Natives.PlayerInput.ActionLocation is { } at && Plugin.Game is { } game ? game.World.Coordinates.ToLocal(at) : Caster.Position;
}

// Leaf: add an amount to a job gauge (ResourceGauge.Add clamps to [0, Max]).
internal sealed unsafe class GaugeEffect(ResourceGauge gauge, int amount) : IActionEffect
{
    public void Apply(ActionContext ctx)
    {
        if (!ctx.CasterIsPlayer) return;
        using var edit = JobGaugeEdit.Begin();
        if (edit.Gauge != null) gauge.Add(edit.Gauge, amount);
    }
}

// Leaf: set a job gauge to an absolute value, clamped like Add.
internal sealed unsafe class SetGaugeEffect(ResourceGauge gauge, int value) : IActionEffect
{
    public void Apply(ActionContext ctx)
    {
        if (!ctx.CasterIsPlayer) return;
        using var edit = JobGaugeEdit.Begin();
        if (edit.Gauge != null) gauge.Add(edit.Gauge, value - gauge.Read(edit.Gauge));
    }
}

// Leaf: grant a status to the player for `duration` seconds; statusParam: see SimCharacter.AddStatus.
internal sealed class StatusEffect(ushort statusId, float duration, ushort? statusParam = null) : IActionEffect
{
    public void Apply(ActionContext ctx)
    {
        if (ctx.CasterIsPlayer && JobActions.IsAboveDutyLevel(statusId)) return;
        ctx.OnServer(() => ctx.Grant(ctx.Caster, statusId, duration, statusParam));
    }
}

// Leaf: a status of the caster's own that the server gives some time after the action.
internal sealed class LateStatusEffect(ushort statusId, float duration, float delay, ushort? statusParam = null) : IActionEffect
{
    public void Apply(ActionContext ctx) => ctx.OnServer(() =>
    {
        void Give()
        {
            if (ctx.Caster.IsAlive()) ctx.Grant(ctx.Caster, statusId, duration, statusParam);
        }
        if (Plugin.Game is { } game) game.Events.AddLasting(delay, Give);
        else Give();
    });
}

// Leaf: take up a tank stance, or drop it. Reuse ends it too.
internal sealed class StanceEffect(ushort statusId, bool release = false) : IActionEffect
{
    public void Apply(ActionContext ctx) => ctx.OnServer(() =>
    {
        var takesUp = !release && !ctx.Caster.HasStatus(statusId);
        if (takesUp) ctx.Grant(ctx.Caster, statusId, 0f, null);
        else ctx.Caster.RemoveStatus(statusId);
        if (ctx.Caster is SimPlayer player) player.Stance = takesUp ? statusId : null;
    });
}

// Leaf: remove the first dispellable status (Status sheet CanDispel) from each friendly recipient.
// The status is picked at the press and comes off 1.11s later, as the game's does.
internal sealed class DispelEffect : IActionEffect
{
    private const float Delay = 1.11f;

    public void Apply(ActionContext ctx) => ctx.OnServer(() =>
    {
        foreach (var member in ActionTargets.Friendly(ctx))
            Dispel(member);
    });

    public static void Dispel(SimCharacter member)
    {
        if (member.ActiveStatuses.FirstOrDefault(s => Natives.Data.Status(s.StatusId) is { CanDispel: true }) is not { } status) return;
        void Remove() => member.RemoveStatus(status.StatusId, sourceObject: status.SourceObject);
        if (Plugin.Game is { } game) game.Events.AddLasting(Delay, Remove);
        else Remove();
    }
}

// Leaf: grant a status to the action's friendly recipients (see ActionTargets).
internal sealed class TargetStatusEffect(ushort statusId, float duration, ushort? statusParam = null) : IActionEffect
{
    public void Apply(ActionContext ctx) => ctx.OnServer(() =>
    {
        foreach (var member in ActionTargets.Friendly(ctx))
            ctx.Grant(member, statusId, duration, statusParam);
    });
}

// When a staggered status lands: on the caster OnCaster seconds after the action, then on each other
// recipient EachNext seconds after the one before.
public readonly record struct StatusLanding(float OnCaster, float EachNext);

// Leaf: a tank LB3's status, at the press unless the zone staggers it (IZone.TankLimitBreakLanding).
internal sealed class LimitBreakStatusEffect(ushort statusId, float duration) : IActionEffect
{
    private readonly TargetStatusEffect atThePress = new(statusId, duration);

    public void Apply(ActionContext ctx)
    {
        if (Plugin.Game is not { Zone.TankLimitBreakLanding: { } landing } game)
        {
            atThePress.Apply(ctx);
            return;
        }
        ctx.OnServer(() =>
        {
            var members = ActionTargets.Friendly(ctx).OrderBy(m => !ReferenceEquals(m, ctx.Caster)).ToList();
            for (var k = 0; k < members.Count; k++)
            {
                var member = members[k];
                game.Events.AddLasting(landing.OnCaster + landing.EachNext * k, () =>
                {
                    if (member.IsAlive()) ctx.Grant(member, statusId, duration, null);
                });
            }
        });
    }
}

// Leaf: debuff the enemies the action hits (Reprisal), in place of another (one Thunder at a time), or only where it
// already is (Iron Jaws).
internal sealed class EnemyStatusEffect(ushort statusId, float duration, ushort? statusParam = null, ushort replaces = 0, bool onlyRefreshes = false) : IActionEffect
{
    public void Apply(ActionContext ctx) => ctx.OnServer(() =>
    {
        foreach (var enemy in ActionTargets.Hostile(ctx))
        {
            if (onlyRefreshes && !enemy.HasStatus(statusId)) continue;
            if (replaces != 0) enemy.RemoveStatus(replaces);
            ctx.Grant(enemy, statusId, duration, statusParam);
        }
    });
}

// Leaf: the enemy the action hits turns on the caster (Provoke).
internal sealed class ProvokeEffect : IActionEffect
{
    public void Apply(ActionContext ctx) => ctx.OnServer(() =>
    {
        foreach (var enemy in ActionTargets.Hostile(ctx)) enemy.Provoke(ctx.Caster);
    });
}

// Leaf: every enemy hears that the caster handed part of its enmity to the target (Shirk).
internal sealed class ShirkEffect : IActionEffect
{
    public void Apply(ActionContext ctx) => ctx.OnServer(() =>
    {
        if (ActionTargets.Friendly(ctx).FirstOrDefault() is not { } to || to == ctx.Caster) return;
        foreach (var enemy in Plugin.Game.World.Children.OfType<SimEnemy>().Where(e => e.IsActive).ToList()) enemy.Shirk(ctx.Caster, to);
    });
}

// Wrapper: apply the inner effects only when the action lands as a valid combo continuation.
internal sealed class ComboEffect(IActionEffect[] inner) : IActionEffect
{
    public void Apply(ActionContext ctx)
    {
        if (!ctx.CasterIsPlayer || !PlayerCombo.IsActiveContinuation(ctx.ActionId)) return;
        foreach (var e in inner) e.Apply(ctx);
    }
}

// Wrapper: apply the inner effects only once the player's level reaches the action they unlock. A
// trait's Ready status granted below it would turn a button into an action the player can't use yet.
internal sealed class UnlocksEffect(uint actionId, IActionEffect[] inner) : IActionEffect
{
    public void Apply(ActionContext ctx)
    {
        if (ctx.CasterIsPlayer && Plugin.ObjectTable.LocalPlayer?.Level < Natives.Data.Action(actionId)?.ClassJobLevel) return;
        foreach (var e in inner) e.Apply(ctx);
    }
}

// Wrapper: apply the inner effects with `chance` probability (procs, e.g. DNC feathers).
internal sealed class RandomEffect(float chance, IActionEffect[] inner) : IActionEffect
{
    public void Apply(ActionContext ctx)
    {
        if (ctx.Rng.NextSingle() >= chance) return;
        foreach (var e in inner) e.Apply(ctx);
    }
}

// Certain while one gauge is behind the other as the action goes off, by chance otherwise. Put it before what the action adds.
internal sealed unsafe class BehindEffect(ResourceGauge gauge, ResourceGauge other, float chance, IActionEffect inner) : IActionEffect
{
    public void Apply(ActionContext ctx)
    {
        if (!ctx.CasterIsPlayer) return;
        var jgm = JobGaugeManager.Instance();
        if (Goes(jgm == null ? 0 : gauge.Read(jgm), jgm == null ? 0 : other.Read(jgm), chance, ctx.Rng)) inner.Apply(ctx);
    }

    internal static bool Goes(int own, int other, float chance, Random rng) => own < other || rng.NextSingle() < chance;
}

// Leaf: whatever the ones above don't say (SupportEffects), once the press has reached the server.
internal sealed class DoEffect(Action<ActionContext> act) : IActionEffect
{
    public void Apply(ActionContext ctx) => ctx.OnServer(() => act(ctx));
}

// Wrapper: one set of effects while the caster holds a status, which `spend` then takes, and another without it.
internal sealed class HoldingEffect(ushort statusId, bool spend, IActionEffect[] held, IActionEffect[] otherwise) : IActionEffect
{
    public void Apply(ActionContext ctx)
    {
        var holds = ctx.Caster.HasStatus(statusId);
        if (holds && spend) ctx.Caster.RemoveStatus(statusId);
        foreach (var e in holds ? held : otherwise) e.Apply(ctx);
    }
}

// Wrapper: apply the inner effects only for a weaponskill Meikyo Shisui let out of its combo.
internal sealed class MeikyoEffect(IActionEffect[] inner) : IActionEffect
{
    public void Apply(ActionContext ctx)
    {
        if (!ctx.CasterIsPlayer || PlayerCombo.Meikyo != ctx.ActionId) return;
        foreach (var e in inner) e.Apply(ctx);
    }
}

// Wrapper: apply the inner effect only when the action brings Astral Fire or Umbral Ice the Black Mage didn't have. Reads
// the gauge before BlackMageStateHandler changes it.
internal sealed unsafe class NewAspectEffect(IActionEffect inner) : IActionEffect
{
    public void Apply(ActionContext ctx)
    {
        if (ctx.CasterIsPlayer)
        {
            using var edit = JobGaugeEdit.Begin();
            if (edit.Gauge == null || !ElementalGauge.GainsAspect(edit.Gauge->BlackMage.ElementStance, ctx.ActionId)) return;
        }
        inner.Apply(ctx);
    }
}
