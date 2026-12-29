using AnoMech.Core.Game.Ai;
using AnoMech.Core.Game.Party;
using AnoMech.Scenarios.Tea.P3Wormhole;

namespace AnoMech.Tests;

// Only the host runs the bots, so only the host can tell what one did.
public class BotFaultTests
{
    [Test]
    public void OnlyTheHostIsToldAndNoPlayerIsCalledABot()
    {
        var told = 0;
        for (var seed = 1; seed <= 20; seed++)
        {
            var run = MultiplayerRun.Play(typeof(TeaP3WormholeScenario), 0, seed, new PlayerSeat(PartyRole.MeleeDpsA), [new PlayerSeat(PartyRole.CasterDps)],
                inputs: [(0, 0, host => host.Game.World.BotHabits.MistakeShare = 40f)],
                configure: client => client.Config.BotMovement = BotMovement.Messy);
            Assert.That(run.Failure, Is.Null);
            var faults = Faults(run.Host);
            told += faults.Count;
            Assert.That(faults.Where(line => PartyPresets.Standard.Where((_, i) => (PartyRole)i is not (PartyRole.MeleeDpsA or PartyRole.CasterDps)).All(bot => !line.StartsWith($"{bot.Name} (bot)"))), Is.Empty);
            Assert.That(Faults(run.Peers[0]), Is.Empty);
        }
        Assert.That(told, Is.Positive);
    }

    private static List<string> Faults(TestClient client)
        => client.Game.LastRun!.Issues.Select(issue => issue.Description).Where(line => line.Contains("(bot)")).ToList();
}
