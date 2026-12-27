using System;
using System.Collections.Generic;
using System.Linq;
using AnoMech.Scenarios.Tea.I1LimitCut;
using AnoMech.Scenarios.Tea.I2TemporalStasis;
using AnoMech.Scenarios.Tea.P1LivingLiquid;
using AnoMech.Scenarios.Tea.P2BjCc;
using AnoMech.Scenarios.Tea.P3AlexanderPrime;
using AnoMech.Scenarios.Tea.P3Wormhole;
using AnoMech.Scenarios.Tea.P4PerfectAlexander;
using static AnoMech.Core.Game.Party.PartyRole;
using static AnoMech.Scenarios.ScenarioSetting;
using static AnoMech.Scenarios.Tea.TeaConstants;

namespace AnoMech.Scenarios.Tea;

public static class TeaSettings
{
    private static readonly string[] Numbers = ["1", "2", "3", "4", "5", "6", "7", "8"];

    public static ScenarioSettings Of(TeaP1LivingLiquidStateOverrides o) => new(
    [
        OpenSide("First tornadoes open to", () => o.FirstTornadoesOpenSide, v => o.FirstTornadoesOpenSide = v),
        OpenSide("Second tornadoes open to", () => o.SecondTornadoesOpenSide, v => o.SecondTornadoesOpenSide = v),
    ]);

    public static ScenarioSettings Of(TeaI1LimitCutStateOverrides o) => new(
    [
        Indexed("First Hawk Blasters", () => o.FirstBlasterAxis, v => o.FirstBlasterAxis = v, "N/S", "NE/SW", "E/W", "SE/NW"),
        Number("Your number", o.Number),
    ]);

    public static ScenarioSettings Of(TeaP2BjCcStateOverrides o) => new(
    [
        ScenarioSetting.Of("Judgment Nisi on", () => o.NisiOnDps, v => o.NisiOnDps = v, ("Supports", false), ("DPS", true)),
        ScenarioSetting.Of("First Compressed Water", () => o.FirstWaterHealer, v => o.FirstWaterHealer = v, ("H1", RegenHealer), ("H2", ShieldHealer)),
        Indexed("Steam Chakrams", () => o.ChakramAxis, v => o.ChakramAxis = v, "N/S", "NE/SW", "E/W", "SE/NW"),
        ScenarioSetting.Of("Ice on", () => o.IceTank, v => o.IceTank = v, ("MT", MainTank), ("OT", OffTank)),
        Letter("Your starting nisi", o.Nisi),
        Letter("Your Final Judgment", o.Judgment),
        YesNo("Your first lightning (DPS)", o.FirstLightning),
        YesNo("Your Enumeration (DPS)", o.Enumeration),
    ]);

    public static ScenarioSettings Of(TeaI2TemporalStasisStateOverrides o) => new(
    [
        ScenarioSetting.Of("Brute Justice on", () => o.BruteJusticeEast, v => o.BruteJusticeEast = v, ("West", false), ("East", true)),
        Mine("Your debuff", o.Debuff, ("Nothing", StasisDebuff.None), ("Aggravated Assault", StasisDebuff.AggravatedAssault),
            ("House Arrest", StasisDebuff.HouseArrest), ("Restraining Order", StasisDebuff.RestrainingOrder)),
    ]);

    public static ScenarioSettings Of(TeaP3AlexanderPrimeStateOverrides o, bool inFullPull) => new(
    [
        .. inFullPull ? [] : new[] { new ScenarioSetting("Play", TeaP3AlexanderPrimePractice.All.Select(e => e.Label).ToList(), () => (int)o.Practice, v => o.Practice = (P3Practice)v) },
        ScenarioSetting.Of("Restraining Order tank", () => o.RestrainingOrderTank, v => o.RestrainingOrderTank = v, ("MT", MainTank), ("OT", OffTank)),
        ScenarioSetting.Of("Inception Alexander Prime", () => o.AlexanderPrimeNorth, v => o.AlexanderPrimeNorth = v, ("South", false), ("North", true)),
        Indexed("Inception Sacrament", () => o.SacramentSpot, v => o.SacramentSpot = v, "NNE", "ENE", "ESE", "SSE", "SSW", "WSW", "WNW", "NNW"),
        .. Wormhole(() => o.BruteJusticeNorthWest, v => o.BruteJusticeNorthWest = v, () => o.PuddlesMirrored, v => o.PuddlesMirrored = v),
        Mine("Your Inception role", o.Orb, ("Plasmasphere", true), ("Judgment Crystal", false)),
        Mine("Your Inception debuff (DPS)", o.Debuff, ("Restraining Order", InceptionDebuff.RestrainingOrder),
            ("Shared Sentence", InceptionDebuff.SharedSentence), ("Aggravated Assault", InceptionDebuff.AggravatedAssault)),
        Number("Your Wormhole number", o.Number),
        YesNo("Your Enumeration (DPS)", o.Enumeration),
    ]);

    public static ScenarioSettings Of(TeaP3WormholeStateOverrides o) => new(
    [
        .. Wormhole(() => o.BruteJusticeNorthWest, v => o.BruteJusticeNorthWest = v, () => o.PuddlesMirrored, v => o.PuddlesMirrored = v),
        Number("Your number", o.Number),
        YesNo("Your Enumeration (DPS)", o.Enumeration),
    ]);

    public static ScenarioSettings Of(TeaP4PerfectAlexanderStateOverrides o, bool inFullPull) => new(
    [
        .. inFullPull ? [] : new[] { new ScenarioSetting("Play", TeaP4PerfectAlexanderPractice.All.Select(e => e.Label).ToList(), () => (int)o.Practice, v => o.Practice = (P4Practice)v) },
        ScenarioSetting.Of("The Final Word", () => o.FinalWordMotionFirst, v => o.FinalWordMotionFirst = v, ("Motion first", true), ("Stillness first", false)),
        ScenarioSetting.Of("Optical Sight", () => o.OpticalSpreadFirst, v => o.OpticalSpreadFirst = v, ("Spread first", true), ("Stack first", false)),
        ScenarioSetting.Of("Fate Calibration α safe", () => o.AlphaSafeClone, v => o.AlphaSafeClone = v, ("Second Alexander", 1), ("Third Alexander", 2)),
        ScenarioSetting.Of("Fate Calibration α first", () => o.AlphaFirstMotion, v => o.AlphaFirstMotion = v, ("Motion", true), ("Stillness", false)),
        ScenarioSetting.Of("Fate Calibration α second", () => o.AlphaSecondMotion, v => o.AlphaSecondMotion = v, ("Motion", true), ("Stillness", false)),
        ScenarioSetting.Of("Fate Calibration β Optical", () => o.BetaOpticalStack, v => o.BetaOpticalStack = v, ("Stack", true), ("Spread", false)),
        ScenarioSetting.Of("Fate Calibration β Optical on", () => o.BetaOpticalClone, v => o.BetaOpticalClone = v, ("Second Alexander", 1), ("Third Alexander", 2)),
        ScenarioSetting.Of("Radiant Sacrament", () => o.BetaDonutClone, v => o.BetaDonutClone = v, ("East", 0), ("South", 1), ("West", 3)),
        Mine("Your Final Word debuff", o.FinalWord, ("Light beacon", FinalWordDebuff.LightBeacon), ("Light follower", FinalWordDebuff.LightFollower),
            ("Dark beacon", FinalWordDebuff.DarkBeacon), ("Dark follower", FinalWordDebuff.DarkFollower)),
        YesNo("Your Optical Sight stack", o.OpticalStack),
        Mine("Your Fate Calibration α", o.Alpha, ("Shared Sentence", AlphaSentence.SharedSentence), ("Defamation", AlphaSentence.Defamation),
            ("Aggravated Assault", AlphaSentence.AggravatedAssault), ("Nothing", AlphaSentence.Nothing)),
        Mine("Your Fate Calibration β", o.Beta, ("Light, far tether", BetaRole.LightFar), ("Dark, far tether", BetaRole.DarkFar), ("Light, near tether", BetaRole.LightNear),
            ("Dark, near tether", BetaRole.DarkNear), ("Light, shared", BetaRole.LightShared), ("Dark, no tether", BetaRole.DarkUntethered),
            ("Light beacon", BetaRole.LightBeacon), ("Dark beacon", BetaRole.DarkBeacon)),
    ]);

    private static ScenarioSetting OpenSide(string heading, Func<int?> get, Action<int?> set)
        => ScenarioSetting.Of(heading, get, set, ("N", 0), ("NE", 45), ("E", 90), ("SE", 135), ("S", 180), ("SW", 225), ("W", 270), ("NW", 315));

    private static IEnumerable<ScenarioSetting> Wormhole(Func<bool?> northWest, Action<bool?> setNorthWest, Func<bool?> mirrored, Action<bool?> setMirrored) =>
    [
        ScenarioSetting.Of("Wormhole Brute Justice", northWest, setNorthWest, ("NW (4/1)", true), ("NE (3/2)", false)),
        ScenarioSetting.Of("Wormholes", mirrored, setMirrored, ("WNW + ESE", false), ("WSW + ENE", true)),
    ];

    // The player's own; a host gives them out per seat instead.
    private static ScenarioSetting Mine<T>(string heading, PerRoleSetting<T> setting, params (string Label, T Value)[] choices) where T : struct
        => ScenarioSetting.Of(heading, () => setting.Mine, v => setting.Mine = v, choices) with { IsShown = () => !PerRole.SeatsActive };

    private static ScenarioSetting Number(string heading, PerRoleSetting<int> setting) => Mine(heading, setting, Numbers.Select((label, k) => (label, k + 1)).ToArray());

    private static ScenarioSetting YesNo(string heading, PerRoleSetting<bool> setting) => Mine(heading, setting, ("Yes", true), ("No", false));

    private static ScenarioSetting Letter(string heading, PerRoleSetting<NisiLetter> setting)
        => Mine(heading, setting, ("α (blue)", NisiLetter.Alpha), ("β (orange)", NisiLetter.Beta), ("γ (purple)", NisiLetter.Gamma), ("δ (green)", NisiLetter.Delta));
}
