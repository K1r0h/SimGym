using AnoMech.Core.Game;
using AnoMech.Scenarios;
using AnoMech.Scenarios.Fru;
using AnoMech.Windows.Menu;

namespace AnoMech.Tests.Windows;

public class MenuViewTests
{
    private static readonly MenuFacts Inn = new() { InInn = true };

    private ScenarioCatalog catalog = null!;
    private MenuModel model = null!;

    [SetUp]
    public void SetUp()
    {
        catalog = ScenarioCatalog.Create();
        model = new MenuModel(catalog, new Configuration(), () => { });
    }

    private IScenario Find(string fullName) => catalog.Scenarios.Single(scenario => scenario.FullName() == fullName);
    private IScenario DiamondDust => Find("Futures Rewritten — P2 Diamond Dust");
    private ScenarioChain FullPull => catalog.Scenarios.OfType<ScenarioChain>().First();

    private static string[] Lines(MenuView view) => view.Rows.Select(row => new string(' ', row.Depth * 2) + row.Label).ToArray();
    private static MenuFacts After(IScenario scenario, SessionStatus status, bool ended, params RunIssue[] issues)
        => new() { Status = ended ? SessionStatus.InZone : status, InInstance = true, ActiveScenario = ended ? null : scenario, LastRun = (status, ended, scenario, issues, []) };

    [Test]
    public void PauseShowsOnlyWhileARunPlays()
    {
        model.Select(FullPull);
        Assert.That(MenuView.Of(model, Inn).Pause, Is.Null);
        var running = After(FullPull, SessionStatus.Running, ended: false) with { CanPause = true };
        Assert.That(MenuView.Of(model, running).Pause, Is.EqualTo(MenuView.Of(model, running).Pause! with { Label = "Pause", Enabled = true }));
        var held = running with { Held = true, WasPaused = true };
        Assert.That(MenuView.Of(model, held).Pause!.Label, Is.EqualTo("Resume"));
        Assert.That(MenuView.Of(model, held).StatusLine, Does.EndWith("Paused"));
        Assert.That(MenuView.Of(model, held with { ResumesIn = 2.4f }).StatusLine, Does.EndWith("Back in 3"));
        Assert.That(MenuView.Of(model, running with { WasPaused = true }).StatusLine, Does.EndWith("Running (paused)"));
    }

    [Test]
    public void DamageChecksAreNoted()
    {
        model.Select(FullPull);
        var met = new CheckResult("Phase 1", true, 1.44f, "", 2_314_000, 0.104f, false);
        var missed = new CheckResult("Phase 2", false, 0f, "Usurper of Frost was at 23.2%, needed 20%", 0, 0f, true);
        IReadOnlyList<string> Notes(IReadOnlyList<RunIssue> issues, params CheckResult[] checks)
            => MenuView.Of(model, After(FullPull, SessionStatus.Running, ended: false) with { LastRun = (SessionStatus.Running, false, FullPull, issues, checks) }).Notes;

        const string first = "Phase 1 damage check met with 1.4% to spare. You did 2.31M (10%).";
        const string second = "Phase 2 damage check missed: Usurper of Frost was at 23.2%, needed 20%. You counted as an average player.";
        var died = new RunIssue(12f, "You died: Cyclonic Break");
        Assert.Multiple(() =>
        {
            Assert.That(Notes([], met), Is.EqualTo(new[] { first }));
            Assert.That(Notes([died], met), Is.EqualTo(new[] { "12.0s  You died: Cyclonic Break", first }));
            Assert.That(Notes([died], met, missed), Is.EqualTo(new[] { second, "12.0s  You died: Cyclonic Break", first }));
        });
    }

    [Test]
    public void PhasesOpenIntoTheirMechanics()
    {
        model.Select(FullPull);
        Assert.That(Lines(MenuView.Of(model, Inn)), Is.EqualTo(new[]
        {
            "Shadowbringers", "  The Epic of Alexander",
            "Dawntrail", "  Futures Rewritten", "    Full pull (P1 to P5)", "    Phase 1", "    Phase 2", "    Phase 3", "    Phase 4", "    Phase 5",
        }));

        var phase = MenuView.Of(model, Inn).Rows[6];
        Assert.That(phase.Info, Is.EqualTo("4 mechanics"));
        model.SetFolderOpen(phase.Folder!, true);
        Assert.That(Lines(MenuView.Of(model, Inn)).Skip(6).Take(5),
            Is.EqualTo(new[] { "    Phase 2", "      Diamond Dust", "      Mirror, Mirror", "      Light Rampant", "      Intermission" }));
    }

    private MenuRow Row(string label) => MenuView.Of(model, Inn).Rows.Single(row => row.Label == label);

    // Savage shows up with its first fight, and so on.
    [Test]
    public void OnlyCategoriesWithAFightAreOffered()
    {
        Assert.That(MenuView.Of(model, Inn).Categories, Is.EqualTo(new[] { new MenuCategory(DutyCategory.Ultimate, "Ultimate Raids", true, true) }));
        Assert.That(MenuView.Of(model, Inn).Rows.Where(row => row.Zone != null).Select(row => row.Zone), Is.EquivalentTo(catalog.ListedZones));
    }

    [Test]
    public void AnExpansionFoldsItsFightsAway()
    {
        Assert.That(Row("Shadowbringers"), Has.Property("Open").True.And.Property("Info").EqualTo("Lv. 80"));
        model.Pick(Row("Shadowbringers"));
        Assert.That(Lines(MenuView.Of(model, Inn)), Is.EqualTo(new[] { "Shadowbringers", "Dawntrail", "  Futures Rewritten" }));
        model.Pick(Row("Shadowbringers"));
        Assert.That(Lines(MenuView.Of(model, Inn)), Does.Contain("  The Epic of Alexander"));
    }

    [Test]
    public void AFightOpensAndFoldsOnAClickAndOnlyOneIsOpen()
    {
        model.Pick(Row("The Epic of Alexander"));
        Assert.That(model.Scenario!.Phase.Zone.Name, Is.EqualTo("The Epic of Alexander"));
        model.Pick(Row("Futures Rewritten"));
        Assert.Multiple(() =>
        {
            Assert.That(Row("Futures Rewritten").Open, Is.True);
            Assert.That(Row("The Epic of Alexander").Open, Is.False);
        });
        model.Pick(Row("Futures Rewritten"));
        Assert.That(Row("Futures Rewritten").Open, Is.False);
    }

    // What Start would run is never hidden.
    [Test]
    public void TheSelectedScenarioStaysInSightWhateverIsFolded()
    {
        model.Select(DiamondDust);
        model.Pick(Row("Futures Rewritten"));
        Assert.That(Lines(MenuView.Of(model, Inn)).Last(), Is.EqualTo("      Diamond Dust"));
        model.Pick(Row("Dawntrail"));
        Assert.That(Lines(MenuView.Of(model, Inn)).TakeLast(2), Is.EqualTo(new[] { "Dawntrail", "      Diamond Dust" }));
    }

    [Test]
    public void AClosedPhaseStillShowsTheSelectedMechanic()
    {
        model.Select(DiamondDust);
        var view = MenuView.Of(model, Inn);
        Assert.That(view.Rows[view.SelectedRow].Label, Is.EqualTo("Diamond Dust"));
    }

    [Test]
    public void EveryScenarioHasARowOnceItIsSelected()
    {
        foreach (var scenario in catalog.Scenarios)
        {
            model.Select(scenario);
            var view = MenuView.Of(model, Inn);
            Assert.That(view.SelectedRow, Is.GreaterThanOrEqualTo(0), scenario.FullName());
            Assert.That(view.Rows[view.SelectedRow].Scenario, Is.SameAs(scenario));
            Assert.That(view.Rows.Count(row => row.Scenario == scenario), Is.EqualTo(1), scenario.FullName());
            Assert.That(view.Rows.Single(row => row is { Kind: MenuRowKind.Fight, Open: true }).Zone, Is.SameAs(scenario.Phase.Zone));
        }
    }

    [Test]
    public void EveryOptionShownIsValidAndLabelled()
    {
        foreach (var scenario in catalog.Scenarios)
        {
            model.Select(scenario);
            var view = MenuView.Of(model, Inn);
            foreach (var group in view.Waymarks is { } waymarks ? view.Options.Append(waymarks) : view.Options)
            {
                Assert.That(group.Selected, Is.InRange(0, group.Choices.Count - 1), $"{scenario.FullName()} {group.Heading}");
                Assert.That(group.Choices, Is.Unique, $"{scenario.FullName()} {group.Heading}");
            }
            // As many as the window has room for under the list.
            Assert.That(view.Options, Has.Count.LessThanOrEqualTo(view.Countdown is null ? 3 : 2), scenario.FullName());
        }
    }

    [Test]
    public void OnlyAFullPullAsksWhereToStart()
    {
        model.Select(FullPull);
        FullPull.Checkpoint = 2;
        var view = MenuView.Of(model, Inn);
        var from = view.Options.Single(group => group.Option == MenuOption.StartFrom);
        Assert.Multiple(() =>
        {
            Assert.That(from.Selected, Is.EqualTo(2));
            Assert.That(from.AsDropdown, Is.True);
            Assert.That(view.Rows[view.SelectedRow].Info, Is.EqualTo("from Phase 3"));
        });
        model.Select(DiamondDust);
        Assert.That(MenuView.Of(model, Inn).Options.Select(group => group.Option), Is.EqualTo(new[] { MenuOption.Role }));
    }

    [Test]
    public void EveryRegionKeepsItsPlace()
    {
        Assert.Multiple(() =>
        {
            foreach (var scenario in catalog.Scenarios)
            {
                model.Select(scenario);
                var regions = MenuView.Of(model, Inn).Regions;
                var known = scenario.AiStrats.Select(ai => ai.Group).OfType<string>().ToHashSet();
                if (known.Count == 0)
                {
                    Assert.That(regions, Is.Empty, scenario.FullName());
                    continue;
                }
                Assert.That(regions.Select(region => region.Name), Is.EqualTo(new[] { "NA", "EU", "JP" }), scenario.FullName());
                Assert.That(regions.Where(region => region.Available).Select(region => region.Name), Is.EquivalentTo(known), scenario.FullName());
                Assert.That(regions.Single(region => region.Selected), Is.EqualTo(new MenuRegion(model.StratGroup!, true, true)), scenario.FullName());
            }
        });
    }

    [Test]
    public void ThePickedRegionIsLit()
    {
        model.Select(DiamondDust);
        var before = MenuView.Of(model, Inn).Signature();
        model.SelectStratGroup("JP");
        var view = MenuView.Of(model, Inn);
        Assert.That(view.Regions.Single(region => region.Selected).Name, Is.EqualTo("JP"));
        Assert.That(view.Signature(), Is.Not.EqualTo(before));
    }

    [Test]
    public void OnlyAFullPullHasACountdown()
    {
        Assert.That(MenuView.Of(Selected(DiamondDust), Inn).Countdown, Is.Null);
        var on = MenuView.Of(Selected(FullPull), Inn);
        model.CountdownOn = false;
        var off = MenuView.Of(model, Inn);
        Assert.Multiple(() =>
        {
            Assert.That(on.Countdown, Is.EqualTo(new MenuCountdown(true, 16)));
            Assert.That(off.Countdown, Is.EqualTo(new MenuCountdown(false, 16)));
            Assert.That(off.Signature(), Is.Not.EqualTo(on.Signature()));
        });
    }

    [Test]
    public void RolesFitSideBySide()
        => Assert.That(MenuView.Of(Selected(DiamondDust), Inn).Options.Single(group => group.Option == MenuOption.Role).AsDropdown, Is.False);

    private MenuModel Selected(IScenario scenario)
    {
        model.Select(scenario);
        return model;
    }

    [Test]
    public void AStayLocksTheFight()
    {
        model.Select(DiamondDust);
        model.OpenZone = catalog.Zones.First(zone => zone != FruZone.Instance);
        var view = MenuView.Of(model, new MenuFacts { InInstance = true });
        Assert.Multiple(() =>
        {
            Assert.That(view.Rows.Where(row => row.Zone != null).Select(row => row.Zone), Is.EqualTo(new[] { FruZone.Instance }));
            Assert.That(view.Rows[0].Label, Is.EqualTo("Dawntrail"));
            Assert.That(view.Rows[1].Open, Is.True);
        });
    }

    [Test]
    public void AReasonAgainstStartingTurnsStartOffAndComesFirst()
    {
        model.Select(DiamondDust);
        var view = MenuView.Of(model, new MenuFacts { StartRefusal = "Cannot start: not in an inn." });
        Assert.Multiple(() =>
        {
            Assert.That(view.Start.Enabled, Is.False);
            Assert.That(view.Notes[0], Is.EqualTo("Cannot start: not in an inn."));
            Assert.That(view.Stop, Is.EqualTo(new MenuButton("Leave", false)));
            Assert.That(view.CanMultiplayer, Is.False);
        });
    }

    [TestCase(SessionStatus.Running, "Stop", "Restart")]
    [TestCase(SessionStatus.Failed, "Stop", "Restart")]
    [TestCase(SessionStatus.Frozen, "Leave", "Restart")]
    [TestCase(SessionStatus.Succeeded, "Leave", "Restart")]
    public void TheButtonsFollowTheRun(SessionStatus status, string stop, string start)
    {
        var view = MenuView.Of(Selected(DiamondDust), After(DiamondDust, status, ended: false));
        Assert.Multiple(() =>
        {
            Assert.That(view.Stop, Is.EqualTo(new MenuButton(stop, true)));
            Assert.That(view.StopsRun, Is.EqualTo(stop == "Stop"));
            Assert.That(view.Start.Label, Is.EqualTo(start));
        });
    }

    [Test]
    public void WhatWentWrongIsListedForItsOwnScenarioOnly()
    {
        var facts = After(DiamondDust, SessionStatus.Failed, ended: true, new RunIssue(12.34f, "You died: Icicle Impact"));
        var view = MenuView.Of(Selected(DiamondDust), facts);
        Assert.Multiple(() =>
        {
            Assert.That(view.StatusLine, Is.EqualTo("P2 Diamond Dust: Failed"));
            Assert.That(view.Tone, Is.EqualTo(RunTone.Failed));
            Assert.That(view.Notes, Is.EqualTo(new[] { "12.3s  You died: Icicle Impact" }));
        });
        view = MenuView.Of(Selected(FullPull), facts);
        Assert.Multiple(() =>
        {
            Assert.That(view.StatusLine, Does.EndWith(": Idle"));
            Assert.That(view.Notes, Has.None.Contains("Icicle"));
        });
    }

    [Test]
    public void NothingSelectedStillDraws()
    {
        var view = MenuView.Of(model, Inn with { StartRefusal = "No scenario selected." });
        Assert.Multiple(() =>
        {
            Assert.That(view.Rows, Is.Not.Empty);
            Assert.That(view.SelectedRow, Is.EqualTo(-1));
            Assert.That(view.Options, Is.Empty);
            Assert.That(view.Regions, Is.Empty);
            Assert.That(view.Countdown, Is.Null);
            Assert.That(view.StatusLine, Is.EqualTo("Select a scenario"));
        });
    }

    [Test]
    public void TheSignatureTellsViewsApart()
    {
        model.Select(DiamondDust);
        var before = MenuView.Of(model, Inn).Signature();
        Assert.That(MenuView.Of(model, Inn).Signature(), Is.EqualTo(before));
        model.RoleIndex = 4;
        var role = MenuView.Of(model, Inn).Signature();
        Assert.That(role, Is.Not.EqualTo(before));
        Assert.That(MenuView.Of(model, Inn with { Streak = 1 }).Signature(), Is.Not.EqualTo(role));
    }

    [Test]
    public void NotesThatDontFitAreCounted()
    {
        string[] notes = ["one", "two", "three", "four"];
        Assert.Multiple(() =>
        {
            Assert.That(MenuView.FitNotes(notes, 4, 20), Is.EqualTo("one\ntwo\nthree\nfour"));
            Assert.That(MenuView.FitNotes(notes, 3, 20), Is.EqualTo("one\ntwo\n... and 2 more"));
            Assert.That(MenuView.FitNotes([new string('x', 50), "two"], 3, 20), Is.EqualTo(new string('x', 50) + "\n... and 1 more"));
            Assert.That(MenuView.FitNotes([], 3, 20), Is.Empty);
        });
    }
}
