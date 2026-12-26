using System.Collections.Generic;
using static AnoMech.Scenarios.ScenarioSetting;

namespace AnoMech.Scenarios.Fru.P2LightRampant;

public static class FruP2LightRampantSettings
{
    // Solo, the player's own duty is one of these; a host assigns seats in FruP2LightRampantSeats.
    public static IEnumerable<ScenarioSetting> Describe(FruP2LightRampantStateOverrides o) =>
    [
        Of("Your duty", () => o.Duty.Mine, v => o.Duty.Mine = v, ("Tether", LightRampantDuty.Tether), ("Bait", LightRampantDuty.Bait))
            with { IsShown = () => !PerRole.SeatsActive },
        Of("First orbs", () => o.NorthOrbsFirst, v => o.NorthOrbsFirst = v, ("North", true), ("South", false)),
        Of("Banish III", () => o.Pairs, v => o.Pairs = v, ("Pairs", true), ("Spread", false)),
    ];
}
