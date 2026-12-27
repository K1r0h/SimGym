using System;
using System.Collections.Generic;
using System.Linq;
using AnoMech.Core.UserActions;

namespace AnoMech.Core.Game.Party;

// Hardcoded preset for the standard 8-job party of stand-ins
// dressed in their respective level-50 artifact (AF1) gear, holding FRU's weapons unless the fight has its own here.
//
// Standard is laid out in PartyRole order — index N == (PartyRole)N.
public static class PartyPresets
{
    // Tanks default to skipping Warrior (PLD player swaps to skipping Paladin).
    // Melee defaults to skipping Monk (MNK player skips Dragoon instead).
    // Casters and unknown jobs fall through to skipping Black Mage.
    public static PartyRole SkipRoleForJob(uint job) => (JobId)job switch
    {
        JobId.Paladin => PartyRole.OffTank,
        JobId.Warrior or JobId.DarkKnight or JobId.Gunbreaker => PartyRole.MainTank,
        JobId.WhiteMage or JobId.Astrologian => PartyRole.RegenHealer,
        JobId.Scholar or JobId.Sage => PartyRole.ShieldHealer,
        JobId.Monk => PartyRole.MeleeDpsA,
        JobId.Dragoon or JobId.Ninja or JobId.Samurai or JobId.Reaper or JobId.Viper => PartyRole.MeleeDpsB,
        JobId.Bard or JobId.Machinist or JobId.Dancer => PartyRole.PhysRangedDps,
        _ => PartyRole.CasterDps,
    };

    public static readonly PartyMemberPreset[] Standard =
    [
        new("Warrior", ClassJob: (byte)JobId.Warrior,
            Head: 2899, Body: 3222, Hands: 3684, Legs: 3460, Feet: 3891, Weapon: 44723), // Fighter's
        new("Paladin", ClassJob: (byte)JobId.Paladin,
            Head: 2897, Body: 3220, Hands: 3682, Legs: 3458, Feet: 3889, Weapon: 44721, Shield: 44742), // Gallant
        new("White Mage", ClassJob: (byte)JobId.WhiteMage,
            Head: 2902, Body: 3225, Hands: 3687, Legs: 3463, Feet: 3894, Weapon: 44726), // Healer's
        new("Scholar", ClassJob: (byte)JobId.Scholar,
            Head: 2905, Body: 3228, Hands: 3689, Legs: 3466, Feet: 3897, Weapon: 44729), // Scholar's
        new("Dragoon", ClassJob: (byte)JobId.Dragoon,
            Head: 2900, Body: 3223, Hands: 3685, Legs: 3461, Feet: 3892, Weapon: 44724), // Drachen
        new("Monk", ClassJob: (byte)JobId.Monk,
            Head: 2898, Body: 3221, Hands: 3683, Legs: 3459, Feet: 3890, Weapon: 44722), // Temple
        new("Bard", ClassJob: (byte)JobId.Bard,
            Head: 2901, Body: 3224, Hands: 3686, Legs: 3462, Feet: 3893, Weapon: 44725), // Choral
        new("Black Mage", ClassJob: (byte)JobId.BlackMage,
            Head: 2903, Body: 3226, Hands: 3690, Legs: 3464, Feet: 3895, Weapon: 44727), // Wizard's
    ];

    private const uint TheEpicOfAlexander = 887;

    // Each fight's own reward, by territory and in Standard's order.
    private static readonly Dictionary<uint, (uint Weapon, uint Shield)[]> WeaponsOf = new()
    {
        [TheEpicOfAlexander] =
        [
            (28291, 0),     // Ultimate Ukonvasara
            (28289, 28306), // Ultimate Almace and Ancile
            (28297, 0),     // Ultimate Majestas
            (28300, 0),     // Ultimate Tetrabiblos
            (28292, 0),     // Ultimate Rhongomiant
            (28290, 0),     // Ultimate Verethragna
            (28293, 0),     // Ultimate Gandiva
            (28298, 0),     // Ultimate Hvergelmir
        ],
    };

    // The same on entering the zone and as a run starts, or the start respawns every bot.
    public static IReadOnlyList<PartySlot?> ArmedRoster(this IPartyProvider party, uint territoryId, uint playerJob)
        => party.Roster(playerJob).Select(slot => ArmedFor(territoryId, slot)).ToList();

    // A seat with no weapon belongs to a job the presets don't have, and keeps none.
    public static PartySlot? ArmedFor(uint territoryId, PartySlot? slot) => slot switch
    {
        BotSlot bot => new BotSlot(Armed(territoryId, bot.Preset)),
        PuppetSlot puppet => new PuppetSlot(Armed(territoryId, puppet.Preset)),
        _ => slot,
    };

    private static PartyMemberPreset Armed(uint territoryId, PartyMemberPreset preset)
    {
        var role = Array.FindIndex(Standard, standard => standard.ClassJob == preset.ClassJob);
        if (preset.Weapon == 0 || role < 0 || !WeaponsOf.TryGetValue(territoryId, out var weapons)) return preset;
        return preset with { Weapon = weapons[role].Weapon, Shield = weapons[role].Shield };
    }
}

// A seat a real player holds over the network; both override the role preset's, and ClassJob 0
// leaves the preset's job.
public sealed record NetworkSeat(string Name, byte ClassJob)
{
    public PartyMemberPreset Dress(PartyMemberPreset preset) => preset with
    {
        Name = Name.Length > 0 ? Name : preset.Name,
        ClassJob = ClassJob != 0 ? ClassJob : preset.ClassJob,
        Weapon = ClassJob == 0 || ClassJob == preset.ClassJob ? preset.Weapon : 0,
        Shield = ClassJob == 0 || ClassJob == preset.ClassJob ? preset.Shield : 0,
    };
}

public sealed record PartyMemberPreset(
    string Name,
    byte ClassJob,
    uint Head,
    uint Body,
    uint Hands,
    uint Legs,
    uint Feet,
    uint Weapon = 0,
    uint Shield = 0,
    BotLook? Look = null);
