using AnoMech.Scenarios;
using AnoMech.Scenarios.Fru;
using AnoMech.Scenarios.Tea;

namespace AnoMech.Tests;

public class ScenarioMenuTests
{
    private static readonly ScenarioCatalog Catalog = ScenarioCatalog.Create();

    private static IZone Fru => Catalog.Zones.Single(zone => zone == FruZone.P1.Zone);

    private static IEnumerable<TestCaseData> OtherFights()
        => Catalog.Zones.Where(zone => zone is not (FruZone or TeaZone)).Select(zone => new TestCaseData(zone).SetArgDisplayNames(zone.Name));

    [Test]
    public void AFightWithFullPhasesIsLaidOutByPhase()
    {
        var menu = Catalog.MenuOf(Fru);
        var lines = menu.Flat.Select(entry => entry.Label)
            .Concat(menu.Phases.SelectMany(phase => phase.Mechanics.Select(entry => "    " + entry.Label).Prepend(phase.Full?.Label ?? phase.Title)));
        TestContext.Out.WriteLine(string.Join(Environment.NewLine, lines));
        Assert.Multiple(() =>
        {
            Assert.That(menu.Flat.Select(entry => entry.Label), Is.EqualTo(new[] { "Duty Completion (P1 to P5)" }));
            Assert.That(menu.Phases.Select(phase => phase.Title), Is.EqualTo(new[] { "Phase 1", "Phase 2", "Phase 3", "Phase 4", "Phase 5" }));
            Assert.That(menu.Phases.Select(phase => phase.Full?.Label), Is.EqualTo(new[] { "Phase 1", "Phase 2", "Phase 3", "Phase 4", "Phase 5" }));
            Assert.That(menu.Phases[1].Mechanics.Select(entry => entry.Label),
                Is.EqualTo(new[] { "Diamond Dust", "Mirror, Mirror", "Light Rampant", "Intermission" }));
            Assert.That(menu.Phases[2].Mechanics.Select(entry => entry.Label), Is.EqualTo(new[] { "Ultimate Relativity", "Apocalypse" }));
            Assert.That(menu.Phases[3].Mechanics.Select(entry => entry.Label), Is.EqualTo(new[] { "Darklit Dragonsong", "Crystallize Time" }));
        });
    }

    [Test]
    public void TheEpicOfAlexanderIsLaidOutByPhaseToo()
    {
        var menu = Catalog.MenuOf(TeaZone.P1.Zone);
        Assert.Multiple(() =>
        {
            Assert.That(menu.Flat.Select(entry => entry.Label), Is.EqualTo(new[] { "Duty Completion (P1 to P4)" }));
            Assert.That(menu.Phases.Select(phase => phase.Full?.Label),
                Is.EqualTo(new[] { "Phase 1", "Limit Cut", "Phase 2", "Temporal Stasis", "Phase 3", "Phase 4" }));
            Assert.That(menu.Phases.Where(phase => phase.Mechanics.Count > 0).Select(phase => phase.Title), Is.EqualTo(new[] { "Phase 3" }));
            Assert.That(menu.Phases.Single(phase => phase.Title == "Phase 3").Mechanics.Select(entry => entry.Label), Is.EqualTo(new[] { "Wormhole" }));
            Assert.That(Catalog.ListedZones, Has.One.InstanceOf<TeaZone>());
        });
    }

    [TestCaseSource(nameof(OtherFights))]
    public void AFightWithoutOneStaysAFlatList(IZone zone)
    {
        var menu = Catalog.MenuOf(zone);
        Assert.Multiple(() =>
        {
            Assert.That(menu.Phases, Is.Empty);
            Assert.That(menu.Flat.Select(entry => entry.Label),
                Is.EqualTo(Catalog.PhasesOf(zone).SelectMany(Catalog.ScenariosOf).Select(scenario => scenario.DisplayName())));
        });
    }

    [Test]
    public void EveryScenarioIsInTheMenuOnce()
        => Assert.That(Catalog.Zones.SelectMany(zone => Catalog.MenuOf(zone).Entries).Select(entry => entry.Scenario), Is.EquivalentTo(Catalog.Scenarios));

    // A saved selection is found again by its FullName.
    [Test]
    public void SavedSelectionsAreUnambiguous()
        => Assert.That(Catalog.Scenarios.Select(scenario => scenario.FullName()), Is.Unique);
}
