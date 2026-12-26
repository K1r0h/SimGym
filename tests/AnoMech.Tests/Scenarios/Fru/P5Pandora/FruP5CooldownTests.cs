using AnoMech.Core.Native.Interfaces;
using AnoMech.Scenarios;
using AnoMech.Scenarios.Fru;
using AnoMech.Scenarios.Fru.P5Pandora;

namespace AnoMech.Tests;

public class FruP5CooldownTests
{
    private static float Advanced => ((FakeUserActions)Natives.UserActions).CooldownsAdvanced;

    [TestCase(4, 8f, FruP5FullScenario.CutsceneSeconds)]
    [TestCase(3, 100f, 0f)]
    [TestCase(0, 700f, 0f)]
    public void OnlyTheCutsceneRunsTheCooldownsOn(int startsFrom, float until, float expected)
    {
        var advanced = -1f;
        ScenarioRun.Execute(typeof(FruFullPullScenario), 0, 1, new ScenarioRunOptions
        {
            StopAt = until,
            Overrides = o => ((ScenarioChainSettings)o).Checkpoint = startsFrom,
            Probe = _ => advanced = Advanced,
        });
        Assert.That(advanced, Is.EqualTo(expected).Within(0.01f));
    }

    [Test]
    public void ComingFromPhaseFourRunsThemOnOnce()
    {
        var advanced = -1f;
        ScenarioRun.Execute(typeof(FruFullPullScenario), 0, 1, new ScenarioRunOptions
        {
            StopAt = 230f,
            Overrides = o => ((ScenarioChainSettings)o).Checkpoint = 3,
            Probe = _ => advanced = Advanced,
        });
        Assert.That(advanced, Is.EqualTo(FruP5FullScenario.CutsceneSeconds).Within(0.01f));
    }
}
