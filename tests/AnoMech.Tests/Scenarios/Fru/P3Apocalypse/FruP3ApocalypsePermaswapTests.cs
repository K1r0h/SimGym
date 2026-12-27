using System.Numerics;
using AnoMech.Core.Game.Party;
using AnoMech.Scenarios;
using AnoMech.Scenarios.Fru.P3Apocalypse;
using static AnoMech.Core.Game.Party.PartyRole;

namespace AnoMech.Tests;

public class FruP3ApocalypsePermaswapTests
{
    // Both tanks hold the first water and both melee none: the main tank and the first melee swap.
    private static Dictionary<PartyRole, Vector3> SpreadWith(bool permaswap)
    {
        var at = new Dictionary<PartyRole, Vector3>();
        var run = ScenarioRun.Execute(typeof(FruP3ApocalypseScenario), 0, 1, new ScenarioRunOptions
        {
            PlayerRole = OffTank,
            Overrides = o =>
            {
                var overrides = (FruP3ApocalypseStateOverrides)o;
                overrides.Permaswap = permaswap;
                overrides.Rotation = 0;
                overrides.Clockwise = false;
                overrides.WaterDurations = [1, 1, 2, 3, 0, 0, 2, 3];
                overrides.SpiritTakerTarget = OffTank;
            },
            Probe = p =>
            {
                if (!p.Crossed(FruP3ApocalypseState.WaveAt(0) - 0.1f)) return;
                foreach (var role in PerRole.All) at[role] = p.Member(role)!.Position;
            },
        });
        Assert.That(run.Passed, Is.True, run.ToString);
        return at;
    }

    [Test]
    public void SwappersTakeEachOthersSpreads()
    {
        var kept = SpreadWith(false);
        var swapped = SpreadWith(true);
        Assert.Multiple(() =>
        {
            foreach (var role in PerRole.All)
            {
                var from = role switch { MainTank => MeleeDpsA, MeleeDpsA => MainTank, _ => role };
                Assert.That(Vector3.Distance(swapped[role], kept[from]), Is.LessThan(1f), $"{role}");
            }
            Assert.That(Vector3.Distance(kept[MainTank], kept[MeleeDpsA]), Is.GreaterThan(5f));
        });
    }

    [Test]
    public void EverySwapPasses([Range(1, 12)] int seed)
        => Assert.That(ScenarioRun.Execute(typeof(FruP3ApocalypseScenario), 0, seed, new ScenarioRunOptions
        {
            Overrides = o => ((FruP3ApocalypseStateOverrides)o).Permaswap = true,
        }).Passed, Is.True);
}
