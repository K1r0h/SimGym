using AnoMech.Core.Game.Party;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Scenarios;
using AnoMech.Scenarios.Fru;
using static AnoMech.Scenarios.Fru.FruConstants;

namespace AnoMech.Tests;

public class FloatingFettersTests
{
    [Test]
    public void TheyHoldThePlayerForAsLongAsTheyLast()
    {
        var held = 0;
        for (var seed = 1; seed <= 6; seed++)
            ScenarioRun.Execute(typeof(FruFullPullScenario), 0, seed, new ScenarioRunOptions
            {
                StopAt = 115f,
                Probe = p =>
                {
                    var fettered = p.World.Party.Player is { Dead: false } player && player.ActiveStatuses.Any(s => s.StatusId == StatusId.FloatingFetters);
                    if (fettered) held++;
                    Assert.That(Natives.PlayerInput.HoldMovement, Is.EqualTo(fettered), $"{p.Time:F1}");
                    if (fettered) Assert.That(Natives.PlayerConditions.StatusAffliction, Is.False, "actions stay free");
                },
            });
        Assert.That(held, Is.GreaterThan(0));
        Assert.That(Natives.PlayerInput.HoldMovement, Is.False);
    }
}
