using System;

namespace AnoMech.Core.Game.Party;

// Max HP a level 100 doppel is spawned with, by role: a tank's full-HP pool, or a healer's and DPS's.
// A doppel spawn carries one fixed max HP for every job, so without this every seat would stand at the
// same number and a tank would die to the first buster a healer shrugged off.
public static class DoppelHealth
{
    // Median full HP across level 100 FRU kills: a tank's pool, a healer's, a DPS's.
    public const uint TankMaxHealth = 233_000;
    public const uint HealerMaxHealth = 146_000;
    public const uint DpsMaxHealth = 162_000;

    // The same synced to level 80, from 8 TEA kills: within 1% for everyone but the lightest jobs.
    public const byte Level80 = 80;
    public const uint TankMaxHealth80 = 46_400;
    public const uint HealerMaxHealth80 = 29_350;
    public const uint DpsMaxHealth80 = 32_200;

    // UNVERIFIED for duties synced to 70 and 90, which nothing was read for: they get level 100's.
    public static uint MaxHealthFor(PartyRole role, byte level = 100) => role switch
    {
        PartyRole.MainTank or PartyRole.OffTank => level == Level80 ? TankMaxHealth80 : TankMaxHealth,
        PartyRole.RegenHealer or PartyRole.ShieldHealer => level == Level80 ? HealerMaxHealth80 : HealerMaxHealth,
        _ => level == Level80 ? DpsMaxHealth80 : DpsMaxHealth,
    };

    public static uint MaxHealthFor(uint classJob, byte level = 100) => MaxHealthFor(PartyPresets.SkipRoleForJob(classJob), level);
}
