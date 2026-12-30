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

    public static uint MaxHealthFor(PartyRole role) => role switch
    {
        PartyRole.MainTank or PartyRole.OffTank => TankMaxHealth,
        PartyRole.RegenHealer or PartyRole.ShieldHealer => HealerMaxHealth,
        _ => DpsMaxHealth,
    };

    public static uint MaxHealthFor(uint classJob) => MaxHealthFor(PartyPresets.SkipRoleForJob(classJob));
}
