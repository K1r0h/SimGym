using System.Numerics;
using AnoMech.Core.Game.Party;
using AnoMech.Core.SimObjects;
using AnoMech.Core.Game.Ai;
using AnoMech.Scenarios;
using AnoMech.Scenarios.Fru.P4CrystallizeTime;
using static AnoMech.Scenarios.Fru.FruConstants;

namespace AnoMech.Tests;

// A blue player who is late to their puddle: the bots take one each and leave the last one alone.
public class FruP4CrystallizeTimePuddleTests
{
    // Which bots stepped into a puddle, and whether they still needed it.
    private static List<(PartyRole Role, bool Needed, float At, Vector3 Where)> Steps(int strat, int seed, CrystallizeDebuff debuff, CrystallizeCorner corner, bool slowNorthwest, PartyRole player, BotMovement level)
    {
        var steps = new List<(PartyRole, bool, float, Vector3)>();
        var puddles = new HashSet<SimEventObject>();
        var frames = new List<(float Time, Dictionary<PartyRole, (Vector3 At, bool Fang)> Members)>();
        ScenarioRun.Execute(typeof(FruP4CrystallizeTimeScenario), strat, seed, new ScenarioRunOptions
        {
            PlayerRole = player,
            StopAt = 44.1f,
            Configure = c => c.BotMovement = level,
            WriteArtifactsOnFailure = false,
            Takeovers = [new Takeover(32.5f, new Vector2(0f, 0f))],
            Overrides = o =>
            {
                var overrides = (FruP4CrystallizeTimeStateOverrides)o;
                overrides.PlayerDebuffs = [debuff];
                overrides.Corner = corner;
                overrides.SlowNorthwest = slowNorthwest;
            },
            Probe = p =>
            {
                p.Game.GodMode = true;
                frames.Add((p.Time, PerRole.All.Where(r => p.Member(r) is not null).ToDictionary(r => r, r => (p.Member(r)!.Position, p.Member(r)!.HasStatus(StatusId.Wyrmfang)))));
                var there = p.World.Children.OfType<SimEventObject>().Where(o => o.EObjRowId == EObjId.DragonPuddle && o.IsAlive).ToHashSet();
                foreach (var gone in puddles.Except(there))
                {
                    // It fades for 3.3s once spent.
                    var spent = frames.FindIndex(f => f.Time >= p.Time - 3.3f - 0.02f);
                    var near = frames[spent].Members.MinBy(m => Vector3.Distance(m.Value.At, gone.Position));
                    steps.Add((near.Key, frames[Math.Max(0, spent - 3)].Members[near.Key].Fang, frames[spent].Time, gone.Position));
                }
                puddles = there;
            },
        });
        return steps;
    }

    [Test]
    public void TheBotsTakeOneEachAndLeaveThePlayers([Values(0, 1)] int strat, [Values] BotMovement level,
        [Values(CrystallizeCorner.SW, CrystallizeCorner.SE, CrystallizeCorner.NW, CrystallizeCorner.NE)] CrystallizeCorner corner,
        [Values(CrystallizeDebuff.BlueEruption, CrystallizeDebuff.BlueIce, CrystallizeDebuff.BlueDarkness, CrystallizeDebuff.BlueWater)] CrystallizeDebuff debuff)
    {
        foreach (var (seed, player) in new[] { (1, PartyRole.OffTank), (2, PartyRole.RegenHealer), (3, PartyRole.CasterDps) })
        {
            var steps = Steps(strat, seed, debuff, corner, slowNorthwest: seed == 2, player, level);
            Assert.That(steps, Has.Count.EqualTo(3), $"{player}: {string.Join("; ", steps)}");
            Assert.That(steps.Where(step => !step.Needed), Is.Empty, $"{player}");
        }
    }
}
