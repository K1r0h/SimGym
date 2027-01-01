using AnoMech.Core.Game.Party;
using AnoMech.Scenarios;
using AnoMech.Scenarios.Fru;
using AnoMech.Windows.Menu;

namespace AnoMech.Tests.Windows;

public class MenuModelTests
{
    private ScenarioCatalog catalog = null!;
    private Configuration config = null!;
    private MenuModel model = null!;
    private int saves;

    [SetUp]
    public void SetUp()
    {
        catalog = ScenarioCatalog.Create();
        config = new Configuration();
        saves = 0;
        model = new MenuModel(catalog, config, () => saves++);
    }

    private IScenario Find(string fullName) => catalog.Scenarios.Single(scenario => scenario.FullName() == fullName);
    private IScenario DiamondDust => Find("Futures Rewritten — P2 Diamond Dust");
    private IZone Fru => FruZone.Instance;
    private IZone Other => catalog.Zones.First(zone => zone != Fru);

    [Test]
    public void TheLastSelectionComesBackWithoutBeingSavedAgain()
    {
        config.LastSelectedScenario = DiamondDust.FullName();
        model.Restore();
        Assert.Multiple(() =>
        {
            Assert.That(model.Scenario, Is.SameAs(DiamondDust));
            Assert.That(model.OpenZone, Is.SameAs(Fru));
            Assert.That(saves, Is.Zero);
        });
    }

    [Test]
    public void ASelectionSavedAsFullPullStillComesBack()
    {
        config.LastSelectedScenario = "Futures Rewritten — Full pull";
        model.Restore();
        Assert.That(model.Scenario?.FullName(), Is.EqualTo("Futures Rewritten — Duty Completion"));
    }

    [Test]
    public void AnUnknownSavedSelectionLeavesNothingSelected()
    {
        config.LastSelectedScenario = "gone";
        model.Restore();
        Assert.That(model.Selection, Is.Null);
    }

    [Test]
    public void SelectingSaves()
    {
        model.Select(DiamondDust);
        Assert.Multiple(() =>
        {
            Assert.That(config.LastSelectedScenario, Is.EqualTo(DiamondDust.FullName()));
            Assert.That(saves, Is.EqualTo(1));
        });
    }

    [Test]
    public void EveryScenarioIsStartableAsSelected()
    {
        foreach (var scenario in catalog.Scenarios)
        {
            model.Select(scenario);
            var strat = model.Selection!.Strat;
            Assert.That(strat, Is.Not.Null.And.InRange(0, Math.Max(0, scenario.AiStrats.Count - 1)), scenario.FullName());
        }
    }

    // A new ultimate's too.
    [Test]
    public void EveryFightListsItsRegionsInTheSameOrder()
    {
        string[] order = ["NA", "EU", "JP"];
        Assert.Multiple(() =>
        {
            foreach (var scenario in catalog.Scenarios)
            {
                model.Select(scenario);
                Assert.That(model.StratGroups, Is.EqualTo(order.Where(model.StratGroups.Contains)), scenario.FullName());
            }
        });
    }

    [Test]
    public void ARegionBringsOneOfItsOwnStratsAndIsRememberedPerScenario()
    {
        model.Select(DiamondDust);
        model.SelectStratGroup("JP");
        Assert.That(DiamondDust.AiStrats[model.Selection!.Strat!.Value].Group, Is.EqualTo("JP"));

        model.Select(Find("Futures Rewritten — P2 Light Rampant"));
        Assert.That(model.StratGroup, Is.EqualTo(model.StratGroups[0]));
        model.Select(DiamondDust);
        Assert.That(model.StratGroup, Is.EqualTo("JP"));
    }

    [Test]
    public void ARegionWithoutStratsIsNotTaken()
    {
        var scenario = catalog.Scenarios.First(s => s.AiStrats.Any(ai => ai.Group == "NA"));
        model.Select(scenario);
        model.SelectStratGroup("NA");
        var strat = model.Strat;
        model.SelectStratGroup("KR");
        Assert.That((model.StratGroup, model.Strat), Is.EqualTo(("NA", strat)));
    }

    [TestCase(1, 5)]
    [TestCase(5, 5)]
    [TestCase(23, 23)]
    [TestCase(30, 30)]
    [TestCase(int.MaxValue, 30)]
    public void TheCountdownStaysWithinItsLimits(int seconds, int expected)
    {
        model.CountdownLength = seconds;
        Assert.That(model.CountdownLength, Is.EqualTo(expected));
    }

    [Test]
    public void TurningTheCountdownOffKeepsItsLength()
    {
        model.CountdownLength = 23;
        model.CountdownOn = false;
        model.CountdownLength = 7;
        Assert.That(model.CountdownLength, Is.EqualTo(23));
        model.CountdownOn = true;
        Assert.That((model.CountdownOn, model.CountdownLength), Is.EqualTo((true, 23)));
    }

    [Test]
    public void AStratOutsideTheRegionIsNotTaken()
    {
        model.Select(DiamondDust);
        model.SelectStratGroup("JP");
        var jp = model.Strat;
        model.SelectStrat(DiamondDust.AiStrats.ToList().FindIndex(ai => ai.Group != "JP"));
        Assert.That(model.Strat, Is.EqualTo(jp));
    }

    [Test]
    public void WaymarksAreRememberedPerFight()
    {
        model.Select(DiamondDust);
        model.SelectWaymark(1);
        model.SelectFight(Other);
        Assert.That(model.Scenario!.Phase.Zone, Is.SameAs(Other));
        model.SelectFight(Fru);
        Assert.Multiple(() =>
        {
            Assert.That(model.Scenario, Is.SameAs(DiamondDust));
            Assert.That(model.Waymark, Is.EqualTo(1));
        });
    }

    [Test]
    public void RolesMatchTheirLabels()
    {
        Assert.That(model.RoleIndex, Is.Zero);
        model.RoleIndex = Array.IndexOf(MenuModel.RoleLabels, "R2");
        Assert.That(model.RoleOverride, Is.EqualTo(PartyRole.CasterDps));
        model.RoleIndex = 0;
        Assert.That(model.RoleOverride, Is.Null);
    }

    [Test]
    public void ASessionTakesTheRoleAndAGuestTheStratToo()
    {
        model.Select(DiamondDust);
        model.RoleIndex = 3;
        model.SelectStratGroup("JP");
        model.Reconcile(inSession: true, guest: true);
        Assert.Multiple(() =>
        {
            Assert.That(model.RoleOverride, Is.Null);
            Assert.That(model.StratGroup, Is.EqualTo(model.StratGroups[0]));
        });
    }
}
