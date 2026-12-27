using System.Collections;
using System.Reflection;
using System.Text.Json;
using AnoMech.Scenarios;
using AnoMech.Scenarios.Fru;
using AnoMech.Scenarios.Tea;

namespace AnoMech.Tests;

public class ScenarioSettingsTests
{
    // A multiplayer test may have left this client hosting, where the player's own picks go per seat instead.
    [SetUp]
    public void PlaySolo()
    {
        DalamudServices.Install(nameof(Plugin.Multiplayer), null!);
        PerRole.ForceSeats = false;
    }

    [TearDown]
    public void LeaveSeats() => PerRole.ForceSeats = false;

    // Overrides nothing in the settings ever set: they are for tests, or follow from another setting.
    private static readonly HashSet<string> NotOffered =
    [
        "FruP2LightRampantStateOverrides.SupportPairs", "FruP2LightRampantStateOverrides.InitiallySteeped",
        "FruP2LightRampantStateOverrides.WeightSlot", "FruP2LightRampantStateOverrides.ChainStartsBeside",
        "FruP3UltimateRelativityStateOverrides.Debuffs", "FruP3UltimateRelativityStateOverrides.North",
        "FruP3UltimateRelativityStateOverrides.ClockwiseMask", "FruP3UltimateRelativityStateOverrides.Darkness",
        "FruP3UltimateRelativityStateOverrides.ShellCrusherTarget",
        "FruP3ApocalypseStateOverrides.WaterDurations",
        "FruP4DarklitDragonsongStateOverrides.ChainedTank", "FruP4DarklitDragonsongStateOverrides.ChainedHealer",
        "FruP4DarklitDragonsongStateOverrides.DpsOrder", "FruP4DarklitDragonsongStateOverrides.Shape",
        "FruP4DarklitDragonsongStateOverrides.TetherWaterIndex", "FruP4DarklitDragonsongStateOverrides.FreeWaterIndex",
        "FruP4DarklitDragonsongStateOverrides.SpiritTakerTarget",
        "FruP4CrystallizeTimeStateOverrides.Debuffs", "FruP4CrystallizeTimeStateOverrides.Quietus",
        "FruP4CrystallizeTimeStateOverrides.SpiritTakerTarget",
        "FruP4StateOverrides.UsurperArrivesNorth",
        "FruP5FulgentBladeStateOverrides.RotationIndex", "FruP5FulgentBladeStateOverrides.CardinalDarkInward",
        "FruP5FulgentBladeStateOverrides.AkhMornLeftPick", "FruP5FulgentBladeStateOverrides.AkhMornRightPick",
        "FruP5ParadiseRegainedStateOverrides.Rotation",
    ];

    private static IEnumerable<TestCaseData> TeaScenarios()
        => ScenarioCatalog.Create().Scenarios.Where(s => s.Phase.Zone is TeaZone).Select(s => new TestCaseData(s).SetName($"{{m}}({s.DisplayName()})"));

    [TestCaseSource(nameof(TeaScenarios))]
    public void EveryTeaChoiceSetsItsOwnOverrideAndGoesBack(IScenario scenario)
    {
        var clean = Read(scenario.SettingsOverrides!);
        var covered = new HashSet<string>();
        foreach (var setting in scenario.Settings!.Pages.SelectMany(page => page.Settings))
        {
            var values = new HashSet<string>();
            string? own = null;
            for (var i = 1; i < setting.Choices.Count; i++)
            {
                setting.Selected = i;
                Assert.That(setting.Selected, Is.EqualTo(i), setting.Heading);
                var changed = Read(scenario.SettingsOverrides!).Where(leaf => leaf.Value != clean[leaf.Key]).ToList();
                Assert.That(changed, Has.Count.EqualTo(1), $"{setting.Heading}: {setting.Choices[i]}");
                Assert.That(own ??= changed[0].Key, Is.EqualTo(changed[0].Key), setting.Heading);
                Assert.That(values.Add(changed[0].Value.Value), $"{setting.Heading}: {setting.Choices[i]} is what another choice is");
            }
            Assert.That(covered.Add(own!), $"{setting.Heading} sets what another setting does");
            setting.Selected = 0;
            Assert.That(Read(scenario.SettingsOverrides!), Is.EqualTo(clean), setting.Heading);
        }
        // A full pull always plays its phases whole.
        Assert.That(clean.Keys.Where(path => !covered.Contains(path) && !(scenario is TeaFullPullScenario && path.EndsWith(".Practice"))), Is.Empty);
    }

    private static IEnumerable<TestCaseData> FruScenarios()
        => ScenarioCatalog.Create().Scenarios.Where(s => s.Phase.Zone is FruZone || s.FullName().StartsWith("Futures Rewritten"))
            .Select(s => new TestCaseData(s).SetName($"{{m}}({s.DisplayName()})"));

    // Path to (Type.Property, value) of every override, those of nested mechanics included.
    private static Dictionary<string, (string Name, string Value)> Read(object overrides, string path = "")
    {
        var found = new Dictionary<string, (string, string)>();
        foreach (var property in overrides.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance))
        {
            if (property.DeclaringType == typeof(ScenarioChainSettings) && property.Name == nameof(ScenarioChainSettings.Checkpoint)) continue;
            var value = property.GetValue(overrides);
            var at = $"{path}{property.Name}";
            var nested = value is IEnumerable list and not string ? list.Cast<object?>().Where(IsOverrides).ToList() : IsOverrides(value) ? [value] : [];
            if (nested.Count == 0) found[at] = ($"{overrides.GetType().Name}.{property.Name}", JsonSerializer.Serialize(value));
            for (var i = 0; i < nested.Count; i++)
                foreach (var (key, leaf) in Read(nested[i]!, $"{at}[{i}].")) found[key] = leaf;
        }
        return found;

        static bool IsOverrides(object? value) => value?.GetType().Name.EndsWith("StateOverrides") == true;
    }

    [TestCaseSource(nameof(FruScenarios))]
    public void EveryChoiceSetsItsOwnOverrideAndRandomFreesIt(IScenario scenario)
    {
        var clean = Read(scenario.SettingsOverrides!);
        var covered = new HashSet<string>();
        foreach (var setting in scenario.Settings!.Pages.SelectMany(page => page.Settings))
        {
            var name = $"{setting.Section} / {setting.Heading}";
            Assert.That(setting.Selected, Is.Zero, name);
            if (setting.Heading is not ("Akh Morn" or "Swaps (NA)")) Assert.That(setting.Choices[0], Is.EqualTo("Random"), name);
            Assert.That(setting.Choices, Is.Unique, name);
            string? own = null;
            for (var i = 1; i < setting.Choices.Count; i++)
            {
                setting.Selected = i;
                Assert.That((setting.Selected, setting.Forced), Is.EqualTo((i, true)), name);
                var changed = Read(scenario.SettingsOverrides!).Where(leaf => leaf.Value != clean[leaf.Key]).Select(leaf => leaf.Key).ToList();
                Assert.That(changed, Has.Count.EqualTo(1), $"{name}: {setting.Choices[i]}");
                Assert.That(own ??= changed[0], Is.EqualTo(changed[0]), name);
            }
            Assert.That(covered.Add(own!), Is.True, $"{name} sets what another setting does");
            setting.Selected = 0;
            Assert.That(Read(scenario.SettingsOverrides!), Is.EqualTo(clean), name);
        }

        if (scenario.Phase == FruZone.P1 && scenario.Scope == ScenarioScope.Mechanic) return;
        var missing = clean.Where(leaf => !covered.Contains(leaf.Key) && !NotOffered.Contains(leaf.Value.Name)).Select(leaf => leaf.Key)
            // The phase has one for both of its Akh Morns.
            .Where(path => !path.EndsWith("Darklit[0].SixTwoAkhMorn") && !path.EndsWith("Crystallize[0].SixTwoAkhMorn"));
        Assert.That(missing, Is.Empty);
        Assert.That(covered.Select(path => clean[path].Name).Intersect(NotOffered), Is.Empty);
    }

    [Test]
    public void EveryFruScenarioIsDescribed() => Assert.That(FruScenarios().Select(test => (IScenario)test.Arguments[0]!), Is.Not.Empty.And.All.Matches<IScenario>(s => s.Settings != null));

    [Test]
    public void ResetFreesEveryPhaseButKeepsTheStart()
    {
        var pull = new FruFullPullScenario { Checkpoint = 3 };
        var clean = Read(pull.SettingsOverrides);
        foreach (var page in pull.Settings!.Pages) page.Settings[^1].Selected = 1;
        Assert.That((pull.Settings.ForcedCount, pull.Settings.Pages.Count), Is.EqualTo((5, 5)));
        pull.Settings.Reset();
        Assert.Multiple(() =>
        {
            Assert.That(pull.Settings.ForcedCount, Is.Zero);
            Assert.That(Read(pull.SettingsOverrides), Is.EqualTo(clean));
            Assert.That(pull.Checkpoint, Is.EqualTo(3));
        });
    }

    [Test]
    public void AHostSetsDutiesPerSeatInsteadOfHere()
    {
        var page = ScenarioCatalog.Create().Scenarios.Single(s => s.Name == "Light Rampant").Settings!.Pages[0];
        page.Settings[0].Selected = 1;
        Assert.That(page.Forced, Has.Count.EqualTo(1));
        PerRole.ForceSeats = true;
        Assert.That((page.Shown.Count, page.Forced.Count), Is.EqualTo((2, 0)));
    }
}
