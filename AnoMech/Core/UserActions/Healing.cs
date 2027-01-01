using System;
using System.Linq;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.SimObjects;

namespace AnoMech.Core.UserActions;

// Healing potency as HP, from the plain (not critical, not raised by a buff) heals of 12 FRU kills.
internal static class HealModel
{
    public const float HealerHpPerPotency = 57.4f;
    // Tanks, melee, ranged and Pictomancer alike.
    public const float OtherHpPerPotency = 43.5f;
    private const float RedMageHpPerPotency = 38.5f;

    // Level 80 against 100: 12.65 HP a potency for healers and about 9.7 for the rest, from the plain heals of 8 TEA kills.
    private const float AtLevel80 = 12.65f / HealerHpPerPotency;
    public static float LevelFactor => Plugin.Game?.World.DutyLevel == Game.Party.DoppelHealth.Level80 ? AtLevel80 : 1f;

    private const ushort Rampart = 1191, ThrillOfBattle = 87;

    public static int Amount(float potency, SimCharacter caster) => (int)(potency * ((JobId)((caster as ISimPartyMember)?.ClassJob ?? 0) switch
    {
        JobId.WhiteMage or JobId.Scholar or JobId.Astrologian or JobId.Sage => HealerHpPerPotency,
        JobId.RedMage => RedMageHpPerPotency,
        _ => OtherHpPerPotency,
    }) * LevelFactor);

    // Heals the holder by what they get out of it: all of it shows, over the max or not. rolls: not for a share of max HP or
    // of damage dealt.
    public static void Give(SimCharacter holder, int amount, uint actionId, SimCharacter? source, bool rolls = true)
    {
        var (factor, critical) = rolls ? NumberRolls.Heal() : (1f, false);
        amount = (int)(amount * factor);
        if (holder.HasStatus(Rampart)) amount = (int)(amount * 1.15f);
        if (holder.HasStatus(ThrillOfBattle)) amount = (int)(amount * 1.20f);
        var before = holder.Health?.Hp ?? 0;
        holder.HealBy(amount);
        if (source is not null && holder.Health is { } health && health.Hp > before && Plugin.Game is { } game)
        {
            var enemies = game.World.Children.OfType<SimEnemy>().Where(e => e is { IsActive: true, Dead: false, Enmity: not null }).ToList();
            foreach (var enemy in enemies) enemy.Enmity!.AddHealing(source, health.Hp - before, enemies.Count);
        }
        holder.ShowHeal(actionId, amount, source, critical);
    }
}

// Leaf: restore HP to the action's friendly recipients, by the same potency rule the game's heal uses.
// Harmless with RealHealth off: HealBy does nothing while there is no sim HP.
internal sealed class HealEffect(SupportEffects.Recipients who, float potency) : IActionEffect
{
    public void Apply(ActionContext ctx) => ctx.OnServer(() =>
    {
        var amount = HealModel.Amount(potency, ctx.Caster);
        foreach (var member in who(ctx).ToList()) HealModel.Give(member, amount, ctx.ActionId, ctx.Caster);
    });
}

// Leaf: a share of the recipient's own max HP.
internal sealed class HealShareEffect(SupportEffects.Recipients who, float share) : IActionEffect
{
    public void Apply(ActionContext ctx) => ctx.OnServer(() =>
    {
        foreach (var member in who(ctx).ToList())
            if (member.Health is { } health) HealModel.Give(member, (int)(health.MaxHp * share), ctx.ActionId, ctx.Caster, rolls: false);
    });
}

// Registers the holders a heal-over-time just went on; the table carries the potency per tick.
internal sealed class HealOverTime(SupportEffects.Recipients who) : IActionEffect
{
    public void Apply(ActionContext ctx) => ctx.OnServer(() =>
    {
        foreach (var member in who(ctx).ToList()) HealTicker.Watch(member);
    });
}
