using System;
using System.Collections.Generic;
using System.Linq;
using AnoMech.Core.Native.Implementations;

namespace AnoMech.Core.UserActions;

// Somebody a button calls who fights for a while on their own: Machinist's Automaton Queen and Dark Knight's Living Shadow.
// Seconds from the press, from FRU kills of patch 7.5; the shares go by the tooltips' potencies.
// UNVERIFIED: when they appear and leave, and everything at level 80.
internal static class Helpers
{
    public const uint AutomatonQueen = 16501, QueenOverdrive = 16502, LivingShadow = 16472;

    // At: when the damage counts. WindUp: how long before it the action begins to show.
    public readonly record struct Hit(float At, float WindUp, uint ActionId, float Share);

    public sealed record Kind(uint BaseId, uint NameId, IReadOnlyList<Hit> Hits, float Leaves);

    private const uint ArmPunch = 16504, PileBunker = 16503, CrownedCollider = 25787;
    private const float PunchPotency = 120f, BunkerPotency = 340f, ColliderPotency = 390f;
    private const int ColliderLevel = 86;

    // The battery the average Queen of ActionDamage was called with: her damage goes straight with it.
    private const float AverageBattery = 79f;

    private static readonly Kind Queen = new(10490, 8230, Shared(
        (6.35f, 0.76f, ArmPunch, PunchPotency), (7.91f, 0.76f, ArmPunch, PunchPotency), (9.47f, 0.76f, ArmPunch, PunchPotency),
        (11.03f, 0.76f, ArmPunch, PunchPotency), (12.58f, 0.76f, ArmPunch, PunchPotency),
        (14.68f, 1.29f, PileBunker, BunkerPotency), (17.4f, 1.96f, CrownedCollider, ColliderPotency)), 19.5f);

    private static readonly Kind QueenAt80 = new(10490, 8230, Shared(
        (6.35f, 0.76f, ArmPunch, PunchPotency), (7.91f, 0.76f, ArmPunch, PunchPotency), (9.47f, 0.76f, ArmPunch, PunchPotency),
        (11.03f, 0.76f, ArmPunch, PunchPotency), (12.58f, 0.76f, ArmPunch, PunchPotency),
        (14.68f, 1.29f, PileBunker, BunkerPotency)), 17f);

    // Shadowstride (38512) brings Esteem back to the boss at 9.1 s and hits nobody.
    private static readonly Kind Esteem = new(10489, 8229, Shared(
        (7.85f, 0.98f, 17904, 420f), (11.93f, 0.67f, 25881, 570f), (14.07f, 0.63f, 17908, 420f),
        (16.43f, 0.80f, 17909, 420f), (19.46f, 1.65f, 36933, 620f)), 21.5f);

    private static readonly Kind EsteemAt80 = new(10489, 8229, Shared(
        (7.85f, 0.98f, 17904, 1f), (9.7f, 0.6f, 17905, 1f), (11.9f, 0.63f, 17908, 1f), (14.1f, 0.80f, 17909, 1f), (16.4f, 0.80f, 17915, 1f)), 18.5f);

    private static Hit[] Shared(params (float At, float WindUp, uint ActionId, float Potency)[] hits)
    {
        var whole = hits.Sum(h => h.Potency);
        return hits.Select(h => new Hit(h.At, h.WindUp, h.ActionId, h.Potency / whole)).ToArray();
    }

    public static Kind? CalledBy(uint actionId, int level) => actionId switch
    {
        AutomatonQueen => level >= ColliderLevel ? Queen : QueenAt80,
        LivingShadow => level >= 100 ? Esteem : EsteemAt80,
        _ => null,
    };

    // What Queen Overdrive makes of her: straight to the finish. UNVERIFIED: the seconds.
    public static IReadOnlyList<Hit> Finish(int level)
        => CalledBy(AutomatonQueen, level)!.Hits.Where(h => h.ActionId != ArmPunch).Select((h, i) => h with { At = 2f + 2.72f * i }).ToArray();

    // By how much more or less than the average one she hits.
    public static float Strength(uint actionId, int battery) => actionId == AutomatonQueen ? Math.Clamp(battery, 50, 100) / AverageBattery : 1f;

    // As the client shows it; the average where there is no gauge to read (the headless tests).
    public static unsafe int Battery()
    {
        using var edit = JobGaugeEdit.Begin();
        return edit.Gauge != null ? edit.Gauge->Machinist.Battery : (int)AverageBattery;
    }
}
