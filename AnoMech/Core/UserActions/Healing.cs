using System;
using System.Linq;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.SimObjects;

namespace AnoMech.Core.UserActions;

// One point of healing potency as HP: a healer's spell heals about this much at level 100.
internal static class HealModel
{
    public const float HpPerPotency = 66f;

    public static int Amount(float potency) => (int)(potency * HpPerPotency);
}

// Leaf: restore HP to the action's friendly recipients, by the same potency rule the game's heal uses.
// Harmless with RealHealth off: HealBy does nothing while there is no sim HP.
internal sealed class HealEffect(SupportEffects.Recipients who, float potency) : IActionEffect
{
    public void Apply(ActionContext ctx) => ctx.OnServer(() =>
    {
        var amount = HealModel.Amount(potency);
        foreach (var member in who(ctx).ToList())
        {
            member.HealBy(amount);
            member.ShowHeal(ctx.ActionId, amount, ctx.Caster);
        }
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
