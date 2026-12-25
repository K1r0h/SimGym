using System.Numerics;
using AnoMech.Core.Game.Party;
using AnoMech.Scenarios;
using AnoMech.Scenarios.Fru.P4CrystallizeTime;
using AnoMech.Scenarios.Fru.P4DarklitDragonsong;
using static AnoMech.Core.Game.Party.PartyRole;

namespace AnoMech.Tests;

public class FruP4AkhMornTests
{
    [Test]
    public void SixTwoPassesWithTheTanksTogetherAwayFromTheOthers(
        [Values(typeof(FruP4DarklitDragonsongScenario), typeof(FruP4CrystallizeTimeScenario))] Type scenario,
        [Values(0, 1)] int strat, [Range(1, 10)] int seed)
    {
        var at = scenario == typeof(FruP4DarklitDragonsongScenario) ? 58f : 69.2f;
        var spots = new Dictionary<PartyRole, Vector3>();
        var run = ScenarioRun.Execute(scenario, strat, seed, new ScenarioRunOptions
        {
            Overrides = o =>
            {
                if (o is FruP4DarklitDragonsongStateOverrides darklit) darklit.SixTwoAkhMorn = null;
                if (o is FruP4CrystallizeTimeStateOverrides crystallize) crystallize.SixTwoAkhMorn = null;
            },
            Probe = p =>
            {
                if (!p.Crossed(at)) return;
                foreach (var role in PerRole.All)
                    if (p.Member(role) is { } member) spots[role] = member.Position;
            },
        });
        Assert.Multiple(() =>
        {
            Assert.That(run.Passed, Is.True, run.ToString);
            foreach (var tank in new[] { MainTank, OffTank }) Assert.That(Vector3.Distance(spots[tank], new(0, 0, 10f)), Is.LessThan(1.2f), $"{tank} on C");
            foreach (var role in PerRole.All.Where(r => !r.IsTank()))
                Assert.That(Vector3.Distance(spots[role], spots[MainTank]), Is.GreaterThan(5f), role.ToString());
        });
    }
}
