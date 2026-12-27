using AnoMech.Core.Game.Ai;
using AnoMech.Core.SimObjects;
using AnoMech.Scenarios;
using AnoMech.Scenarios.Fru;
using AnoMech.Windows.Menu;

namespace AnoMech.Tests.Windows;

public class ScenarioSettingsPanelTests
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

    private MenuModel model = null!;
    private ScenarioCatalog catalog = null!;
    private ScenarioSettingsPanel panel = null!;

    [SetUp]
    public void SetUp()
    {
        catalog = ScenarioCatalog.Create();
        model = new MenuModel(catalog, new Configuration(), () => { });
        panel = new ScenarioSettingsPanel(model);
    }

    private IScenario FullPull => catalog.Scenarios.OfType<FruFullPullScenario>().Single();
    private static string[] Tabs(PanelView view) => view.Items.Where(item => item.Kind == PanelKind.Tab).Select(item => item.Text).ToArray();

    private static IEnumerable<string> ListedScenarios()
    {
        var catalog = ScenarioCatalog.Create();
        return catalog.ListedZones.SelectMany(zone => catalog.MenuOf(zone).Entries).Select(entry => entry.Scenario.FullName());
    }

    [TestCaseSource(nameof(ListedScenarios))]
    public void EverySettingIsThereWithNothingCutOff(string name)
    {
        var scenario = catalog.Scenarios.Single(s => s.FullName() == name);
        model.Select(scenario);
        Assert.That(panel.Offered, Is.True);
        foreach (var forced in new[] { false, true })
        {
            foreach (var setting in scenario.Settings!.Pages.SelectMany(page => page.Settings)) setting.Selected = forced ? setting.Choices.Count - 1 : 0;
            for (var i = 0; i < scenario.Settings.Pages.Count; i++)
            {
                if (scenario.Settings.Pages.Count > 1) panel.View().Items.Where(item => item.Kind == PanelKind.Tab).ElementAt(i).Act!(0);
                var view = panel.View();
                PanelChecks.AssertLaidOut(view);
                Assert.That(view.Items.Where(item => item.Kind is PanelKind.Previous or PanelKind.Next), Is.Empty, "it all fits on one part");
                foreach (var setting in scenario.Settings.Pages[i].Settings)
                {
                    var shown = view.Items.Where(item => item.Kind is PanelKind.Heading or PanelKind.Title).Select(item => item.Text).ToList();
                    Assert.That(shown, Does.Contain(setting.Heading));
                    if (setting.Section.Length > 0 && scenario.Settings.Pages[i].Settings.Any(other => other.Section != setting.Section)) Assert.That(shown, Does.Contain(setting.Section));
                }
            }
        }
    }

    [Test]
    public void AFullPullShowsOnePhaseAndCountsWhatIsForcedInAll()
    {
        model.Select(FullPull);
        var view = panel.View();
        Assert.Multiple(() =>
        {
            Assert.That(view.Title, Is.EqualTo("Full pull settings"));
            Assert.That(view.Under("Start From").Single().Choices, Is.EqualTo(new[] { "Phase 1", "Phase 2", "Phase 3", "Phase 4", "Phase 5" }));
            Assert.That(view.Items.Any(item => item.Text == "Diamond Dust"), Is.False);
            Assert.That(view.Item(PanelKind.Text, "Nothing forced").Tooltip, Is.Empty);
            Assert.That(view.Item(PanelKind.Button, "Reset all").Enabled, Is.False);
        });

        view.Pick("Utopian Sky", "Fire (stacks)");
        view.Item(PanelKind.Tab, "Phase 2").Act!(0);
        panel.View().Pick("Gaze", "NW");
        panel.View().Pick("Aimed at", "H2");
        view = panel.View();
        Assert.Multiple(() =>
        {
            Assert.That(Tabs(view), Is.EqualTo(new[] { "Phase 1 (1)", "Phase 2 (2)", "Phase 3", "Phase 4", "Phase 5" }));
            Assert.That(view.Item(PanelKind.Tab, "Phase 2 (2)").Selected, Is.True);
            Assert.That(view.Item(PanelKind.Note, "3 settings forced").Tooltip,
                Is.EqualTo("Phase 1, Utopian Sky: Fire (stacks)\nPhase 2, Diamond Dust, Gaze: NW\nPhase 2, Hallowed Ray, Aimed at: H2"));
        });

        view.Item(PanelKind.Button, "Reset all").Act!(0);
        Assert.That(FullPull.Settings!.ForcedCount, Is.Zero);
        Assert.That(Tabs(panel.View()), Has.None.Contains("("));
    }

    [Test]
    public void StartFromSetsTheCheckpoint()
    {
        model.Select(FullPull);
        panel.View().Pick("Start From", "Phase 4");
        Assert.That(((ScenarioChain)FullPull).Checkpoint, Is.EqualTo(3));
        Assert.That(panel.View().Under("Start From").Single().Value, Is.EqualTo(3));
    }

    [Test]
    public void EveryFightPicksWhereToStartFromAList()
    {
        foreach (var chain in catalog.Scenarios.OfType<ScenarioChain>())
        {
            model.Select(chain);
            Assert.That(panel.View().Under("Start From").Select(item => item.Kind), Is.EqualTo(new[] { PanelKind.Dropdown }), chain.FullName());
        }
    }

    [Test]
    public void AnotherScenarioStartsOnItsFirstPageAndASingleMechanicHasNoTabs()
    {
        model.Select(FullPull);
        panel.View().Item(PanelKind.Tab, "Phase 5").Act!(0);
        model.Select(catalog.Scenarios.Single(s => s.FullName() == "Futures Rewritten — P2 Diamond Dust"));
        var view = panel.View();
        Assert.Multiple(() =>
        {
            Assert.That(view.Title, Is.EqualTo("P2 Diamond Dust settings"));
            Assert.That(Tabs(view), Is.Empty);
            Assert.That(view.Items.Any(item => item.Kind == PanelKind.Title), Is.False);
            Assert.That(view.Height, Is.LessThan(400));
        });
        model.Select(FullPull);
        Assert.That(panel.View().Item(PanelKind.Tab, "Phase 1").Selected, Is.True);
    }

    [Test]
    public void WithNothingSelectedItSaysSo()
    {
        Assert.That(panel.Offered, Is.True);
        PanelChecks.AssertLaidOut(panel.View());
    }

    [Test]
    public void AScenarioThatOnlyDrawsItsOwnIsNotOffered()
    {
        model.Select(catalog.Scenarios.First(s => s.Settings == null));
        Assert.That(panel.Offered, Is.False);
    }

    [Test]
    public void WhatIsTooLongForTheWindowComesInParts()
    {
        var values = new int[90];
        var settings = values.Select((_, i) => new ScenarioSetting($"Setting {i}", ["Random", "This", "That"], () => values[i], v => values[i] = v)
            { Section = i < 10 ? "Short" : i < 80 ? "Long" : "Last" }).ToList();
        model.Select(new DescribedScenario(new ScenarioSettings(settings)));

        var seen = new List<string>();
        var height = panel.View().Height;
        while (true)
        {
            var view = panel.View();
            PanelChecks.AssertLaidOut(view);
            Assert.That(view.Height, Is.EqualTo(height));
            seen.AddRange(view.Items.Where(item => item.Kind == PanelKind.Heading).Select(item => item.Text));
            var next = view.Items.Single(item => item.Kind == PanelKind.Next);
            if (!next.Enabled) break;
            next.Act!(0);
        }
        Assert.That(seen, Is.EqualTo(settings.Select(setting => setting.Heading)));
        Assert.That(panel.View().Items.Single(item => item.Kind == PanelKind.Previous).Enabled, Is.True);
    }

    private sealed class DescribedScenario(ScenarioSettings settings) : IScenario
    {
        public string Name => "Described";
        public IPhase Phase => FruZone.P1;
        public IReadOnlyList<IScenarioAi> AiStrats => [];
        public ScenarioSettings Settings => settings;
        public void Run(SimWorld world, int? selectedAi) { }
    }
}
