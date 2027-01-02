using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game;
using AnoMech.Core.SimObjects;

namespace AnoMech.Core.UserActions;

// Astrologian's Earthly Star and White Mage's Liturgy of the Bell: somebody stands where it was put and heals the party
// around it. Ids from his own logs, potencies from the tooltips.
internal static class PlacedHealers
{
    private const ushort EarthlyDominance = 1224, GiantDominance = 1248, LiturgyOfTheBell = 2709;
    private const uint StellarBurst = 7440, StellarExplosion = 7441, BellRings = 25863, BellEnds = 25864;
    private const float Range = 20f, Lingers = 1.5f;
    private const float BurstPotency = 540f, ExplosionPotency = 720f, RingPotency = 400f, PotencyPerStackLeft = 200f;

    private sealed class Standing
    {
        public required Vector3 At { get; init; }
        public required SimPet? Body { get; init; }
        public bool Giant { get; set; }
    }

    private static readonly Dictionary<(SimCharacter Healer, ushort What), Standing> standing = [];

    public static void Clear() => standing.Clear();

    private static Standing Put(ActionContext ctx, ushort what, uint baseId, uint nameId)
    {
        Remove(ctx.Caster, what)?.Body?.Despawn();
        var at = ctx.PlacedAt();
        return standing[(ctx.Caster, what)] = new Standing { At = at, Body = ctx.CasterIsPlayer ? Plugin.Game.World.SpawnStandingPet(baseId, nameId, at) : null };
    }

    private static Standing? Remove(SimCharacter healer, ushort what) => standing.Remove((healer, what), out var was) ? was : null;

    private static void Heal(SimCharacter healer, Standing from, float potency, uint actionId)
    {
        if (from.Body is { IsActive: true } body) body.PlayAction(actionId);
        var amount = HealModel.Amount(potency, healer);
        foreach (var member in ActionTargets.PartyWithin(from.At, Range).Where(m => m.IsAlive())) HealModel.Give(member, amount, actionId, healer);
    }

    private static void Leave(Standing who)
    {
        if (who.Body is { } body) AuraHandler.After(Lingers, body.Despawn);
    }

    // 10 s of Earthly, 10 s of Giant Dominance, and it goes off by itself.
    public static IActionEffect EarthlyStar() => new DoEffect(ctx =>
    {
        var star = Put(ctx, EarthlyDominance, 7245, 6565);
        ctx.Grant(ctx.Caster, EarthlyDominance, 10f).RanOut = () =>
        {
            star.Giant = true;
            ctx.Caster.AddStatus(GiantDominance, 10f).GrantedBy(ctx.Caster).RanOut = () => GoOff(ctx.Caster);
        };
    });

    public static IActionEffect Detonate() => new DoEffect(ctx => GoOff(ctx.Caster));

    private static void GoOff(SimCharacter healer)
    {
        if (Remove(healer, EarthlyDominance) is not { } star) return;
        Heal(healer, star, star.Giant ? ExplosionPotency : BurstPotency, star.Giant ? StellarExplosion : StellarBurst);
        Leave(star);
    }

    // It rings for a hit on the White Mage, at most once a second, and heals once more for what is left at the end.
    public static IActionEffect Bell() => new DoEffect(ctx =>
    {
        var healer = ctx.Caster;
        var put = Put(ctx, LiturgyOfTheBell, 13961, 10349);
        var bell = ctx.Grant(healer, LiturgyOfTheBell, 20f, 5);
        var rungAt = float.PositiveInfinity;
        bell.Struck = () =>
        {
            if (rungAt - bell.RemainingTime < 1f) return;
            rungAt = bell.RemainingTime;
            Heal(healer, put, RingPotency, BellRings);
            healer.RemoveStatus(LiturgyOfTheBell, stacks: 1);
            if (!healer.HasStatus(LiturgyOfTheBell) && Remove(healer, LiturgyOfTheBell) is { } done) Leave(done);
        };
        bell.RanOut = () => EndsWith(healer, bell.Stacks);
    });

    public static IActionEffect EndBell() => new DoEffect(ctx =>
    {
        var left = ctx.Caster.FindStatus(LiturgyOfTheBell)?.Stacks ?? 0;
        ctx.Caster.RemoveStatus(LiturgyOfTheBell);
        EndsWith(ctx.Caster, left);
    });

    private static void EndsWith(SimCharacter healer, int stacks)
    {
        if (Remove(healer, LiturgyOfTheBell) is not { } bell) return;
        if (stacks > 0) Heal(healer, bell, PotencyPerStackLeft * stacks, BellEnds);
        Leave(bell);
    }
}
