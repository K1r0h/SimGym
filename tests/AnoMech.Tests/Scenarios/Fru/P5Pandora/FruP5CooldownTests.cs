using AnoMech.Core.Native.Interfaces;
using AnoMech.Scenarios;
using AnoMech.Scenarios.Fru;

namespace AnoMech.Tests;

public class FruP5CooldownTests
{
    [Test]
    public void PhaseFiveGivesTheCooldownsBackOnce()
    {
        int? before = null;
        var after = 0;
        var bars = 0;
        ScenarioRun.Execute(typeof(FruFullPullScenario), 0, 1, new ScenarioRunOptions
        {
            StopAt = 8f,
            Overrides = o => ((ScenarioChainSettings)o).Checkpoint = 4,
            Probe = p =>
            {
                var resets = ((FakeUserActions)Natives.UserActions).CooldownResets;
                before ??= resets;
                after = resets;
                bars = p.World.Party.LimitBreak.FilledBars;
            },
        });
        Assert.That(after, Is.EqualTo(1));
        Assert.That(before, Is.LessThanOrEqualTo(1));
        Assert.That(bars, Is.EqualTo(3));
    }

    [Test]
    public void NoOtherPhaseDoes()
    {
        var resets = 0;
        ScenarioRun.Execute(typeof(FruFullPullScenario), 0, 1, new ScenarioRunOptions
        {
            StopAt = 700f, Probe = _ => resets = ((FakeUserActions)Natives.UserActions).CooldownResets,
        });
        Assert.That(resets, Is.Zero);
    }
}
