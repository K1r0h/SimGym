using System.Collections.Generic;
using System.Linq;
using static AnoMech.Scenarios.ScenarioSetting;

namespace AnoMech.Scenarios.Fru.P1Fatebreaker;

public static class FruP1FatebreakerSettings
{

    public static IEnumerable<ScenarioSetting> Describe(FruP1FatebreakerStateOverrides o, FruP1Parts parts) =>
    [
        .. If(parts, FruP1Parts.Opener, "Cyclonic Break",
            Of("Cyclonic Break", () => o.OpenerPairs, v => o.OpenerPairs = v, ("Fire (pairs)", true), ("Lightning (spread)", false))),
        .. If(parts, FruP1Parts.UtopianSky, "Utopian Sky",
            Of("Utopian Sky", () => o.UtopianStacks, v => o.UtopianStacks = v, ("Fire (stacks)", true), ("Lightning (spread)", false)),
            Of("Stacks on", () => o.StacksOnTanks, v => o.StacksOnTanks = v, ("Tanks", true), ("Healers", false)),
            Indexed("Safe line", () => o.SafeLine, v => o.SafeLine = v, "N/S", "NE/SW", "E/W", "SE/NW")),
        .. If(parts, FruP1Parts.ImageCyclonicBreak, "Image's Cyclonic Break",
            Of("Image's Cyclonic Break", () => o.ImagePairs, v => o.ImagePairs = v, ("Fire (pairs)", true), ("Lightning (spread)", false))),
        .. If(parts, FruP1Parts.TurnOfTheHeavens, "Turn of the Heavens",
            Of("Turn of the Heavens", () => o.TurnFire, v => o.TurnFire = v, ("Fire (lightning safe)", true), ("Lightning (fire safe)", false)),
            Of("Safe side", () => o.SafeSideWest, v => o.SafeSideWest = v, ("West", true), ("East", false)),
            Of("Tether on you", () => o.PlayerTether, v => o.PlayerTether = v,
                ("None", FruP1PlayerTether.None), ("Long", FruP1PlayerTether.Long), ("Short", FruP1PlayerTether.Short))),
        .. If(parts, FruP1Parts.FallOfFaith, "Fall of Faith",
            Faith("First tether", () => o.FaithFire1, v => o.FaithFire1 = v),
            Faith("Second tether", () => o.FaithFire2, v => o.FaithFire2 = v),
            Faith("Third tether", () => o.FaithFire3, v => o.FaithFire3 = v),
            Faith("Fourth tether", () => o.FaithFire4, v => o.FaithFire4 = v),
            Of("Your tether", () => o.PlayerFaithTether, v => o.PlayerFaithTether = v,
                ("None", FruP1PlayerFaithTether.None), ("First", FruP1PlayerFaithTether.First), ("Second", FruP1PlayerFaithTether.Second),
                ("Third", FruP1PlayerFaithTether.Third), ("Fourth", FruP1PlayerFaithTether.Fourth))),
        .. If(parts, FruP1Parts.Towers, "Towers",
            Of("Line before towers", () => o.TowersKnockback, v => o.TowersKnockback = v, ("Fire (knockback)", true), ("Lightning (out)", false)),
            Of("Tower side", () => o.TowersEast, v => o.TowersEast = v, ("East", true), ("West", false)),
            Indexed("Soakers, north to south", () => o.SoakPattern, v => o.SoakPattern = v,
                FruP1FatebreakerState.SoakPatterns.Select(soakers => string.Join("-", soakers)).ToArray())),
    ];

    private static ScenarioSetting Faith(string heading, System.Func<bool?> get, System.Action<bool?> set)
        => Of(heading, get, set, ("Fire", true), ("Lightning", false));

    private static IEnumerable<ScenarioSetting> If(FruP1Parts parts, FruP1Parts part, string section, params ScenarioSetting[] settings)
        => parts.HasFlag(part) ? settings.Under(section) : [];
}
