using System.Reflection;
using AnoMech.Core.Game.Ai;
using AnoMech.Scenarios;
using AnoMech.Scenarios.Fru.P5FulgentBlade;
using AnoMech.Scenarios.Tea.P3Wormhole;

namespace AnoMech.Tests;

// A region picked in a full pull or a full phase plays that region's strat in every piece of it. A new fight,
// phase or mechanic is checked without being added here.
public class RegionTests
{
    // A piece one region plays with a strat that isn't its own, on purpose. Say why: "not written yet" is no reason.
    private sealed record Shared(Type Scenario, string Region, string Why);

    private const string OneWormhole = "one strat for everyone: the EU and JP guides play the same formation, 09STOP";

    private static readonly Shared[] OnPurpose =
    [
        new(typeof(TeaP3WormholeScenario), "EU", OneWormhole),
        new(typeof(TeaP3WormholeScenario), "JP", OneWormhole),
        new(typeof(TeaP3WormholeScenario), "NA", OneWormhole),
    ];

    private static IReadOnlyList<IScenario> Catalog => ScenarioCatalog.Create().Scenarios;

    private static IEnumerable<IScenario> Whole => Catalog.Where(s => s.Scope != ScenarioScope.Mechanic);

    private static IEnumerable<TestCaseData> WholeScenarios() => Whole.Select(s => new TestCaseData(s).SetArgDisplayNames(s.FullName()));

    private static IEnumerable<string> Fallbacks(IScenarioAi strat, string? region, string path)
        => strat.Parts.SelectMany(part =>
        {
            var at = $"{path} > {part.GetType().Name}";
            return (part.Group == region ? [] : new[] { $"{at} is {part.Group ?? "no region"}" }).Concat(Fallbacks(part, region, at));
        });

    private static List<string> Fallbacks(IScenario scenario)
        => scenario.AiStrats.Where(ai => ai.Group is not null).SelectMany(ai => Fallbacks(ai, ai.Group, $"{scenario.Name} [{ai.Group}]")).ToList();

    [TestCaseSource(nameof(WholeScenarios))]
    public void EveryPieceIsOfTheRegionPicked(IScenario scenario) => Assert.That(Fallbacks(scenario), Is.Empty);

    // What a phase offers, each of its mechanics must offer alone; one that can't is most likely played as another region's.
    [TestCaseSource(nameof(WholeScenarios))]
    public void EveryMechanicOfThePhaseHasItsRegions(IScenario scenario)
    {
        var regions = scenario.AiStrats.Select(ai => ai.Group).OfType<string>().Distinct();
        var missing = from region in regions
                      from mechanic in Catalog
                      where scenario.Scope == ScenarioScope.FullPull ? mechanic.Phase.Zone == scenario.Phase.Zone : mechanic.Phase == scenario.Phase
                      where mechanic.AiStrats.All(ai => ai.Group != region) && !OnPurpose.Any(s => s.Scenario == mechanic.GetType() && s.Region == region)
                      select $"{mechanic.FullName()} has no {region}";
        Assert.That(missing, Is.Empty);
    }

    [TestCaseSource(nameof(WholeScenarios))]
    public void AStratNamesTheStratsItHolds(IScenario scenario)
    {
        foreach (var ai in scenario.AiStrats)
            Assert.That(ai.Parts, Has.Count.GreaterThanOrEqualTo(HeldBy(ai)), $"{ai.GetType().Name}.Parts leaves some out");
    }

    private static int HeldBy(IScenarioAi ai)
        => ai.GetType().GetFields(BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)
            .Count(field => typeof(IScenarioAi).IsAssignableFrom(field.FieldType)
                            || typeof(Delegate).IsAssignableFrom(field.FieldType) && typeof(IScenarioAi).IsAssignableFrom(field.FieldType.GetMethod("Invoke")!.ReturnType));

    [Test]
    public void EveryExceptionIsStillNeededAndSaysWhy()
    {
        Assert.That(OnPurpose.Where(s => string.IsNullOrWhiteSpace(s.Why)), Is.Empty);
        var stale = OnPurpose.Where(s => Catalog.Single(c => c.GetType() == s.Scenario).AiStrats.Any(ai => ai.Group == s.Region));
        Assert.That(stale, Is.Empty);
    }

    private sealed class HalfRegional() : ScenarioChain("Half regional", new FruP5FulgentBladeScenario().Phase,
        new ChainLeg("Has regions", new FruP5FulgentBladeScenario()), new ChainLeg("Has none", new TeaP3WormholeScenario()));

    [Test]
    public void ALegWithoutTheRegionIsCaught()
        => Assert.That(Fallbacks(new HalfRegional()), Has.Count.EqualTo(3).And.All.Contains(nameof(TeaP3WormholeAi)));
}
