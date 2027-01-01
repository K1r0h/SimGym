using AnoMech.Core.SimObjects;
using AnoMech.Scenarios.Fru.P2Usurper;

namespace AnoMech.Tests;

// The engine makes a spawned boss 2 to 10 frames after the packet. What shows her must not be sent before she is there.
public class SlowSpawnTests
{
    [Test]
    public void TheUsurperShowsHoweverLongHerSpawnTakes([Values(0, 2, 6, 10, 15)] int frames)
    {
        bool? shown = null;
        bool? targetable = null;
        ScenarioRun.Execute(typeof(FruP2FullScenario), 0, 7000, new ScenarioRunOptions
        {
            StopAt = 2f,
            WriteArtifactsOnFailure = false,
            Prepare = fake => fake.BattleCharas.PacketSpawnFrames = (frames, frames),
            Probe = p =>
            {
                if (!p.Crossed(1f)) return;
                var usurper = p.World.Children.OfType<SimEnemy>().Single(e => e.SpawnConfig.BNpcBaseId == 17823);
                shown = usurper.Proxy!.IsDrawObjectVisible;
                targetable = (usurper.Proxy!.TargetableStatus & 0x02) != 0;
            },
        });
        Assert.That(shown, Is.True);
        Assert.That(targetable, Is.True);
    }
}
