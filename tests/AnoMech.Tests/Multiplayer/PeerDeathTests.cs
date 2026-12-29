using AnoMech.Core.Game.Party;
using AnoMech.Core.SimObjects;
using AnoMech.Scenarios.Tea.P3Wormhole;

namespace AnoMech.Tests;

// A peer whose seat dies on the host leaves the stay alive with full HP and MP.
public class PeerDeathTests
{
    private static readonly PlayerSeat Host = new(PartyRole.MeleeDpsA, BotControlled: false);
    private static readonly PlayerSeat Peer = new(PartyRole.MainTank, BotControlled: false);

    [Test]
    public void APeerWhoLeavesWhileDeadComesBackAliveWithFullHpAndMp()
    {
        bool? dead = null;
        uint? health = null, mana = null;
        var run = MultiplayerRun.Play(typeof(TeaP3WormholeScenario), 0, 1, Host, [Peer],
            configure: c =>
            {
                c.Fake.BattleCharas.Player.MaxMana = 10_000;
                c.Fake.BattleCharas.Player.Mana = 10_000;
            },
            inputs:
            [
                (1.5, 0, c => c.Game.Kill((ISimPartyMember)c.Game.World.Party.Get(Peer.Role)!, "test")),
                (1.8, 1, c =>
                {
                    dead = c.Game.World.Party.Player?.Dead;
                    health = c.Fake.BattleCharas.Player.Health;
                    mana = c.Fake.BattleCharas.Player.Mana;
                    c.Multiplayer.RequestLeaveInstance();
                }),
            ]);
        Assert.That(run.Failure, Is.Null);
        Assert.That(dead, Is.True, "the peer's own sim knows it died");
        Assert.That((health, mana), Is.EqualTo(((uint?)0, (uint?)0)));
        var peer = run.Peers[0];
        Assert.Multiple(() =>
        {
            Assert.That(peer.Game.World.Map.IsInInstance, Is.False, "peer left the stay");
            Assert.That(peer.Fake.BattleCharas.Player.Health, Is.EqualTo(peer.Fake.BattleCharas.Player.MaxHealth));
            Assert.That(peer.Fake.BattleCharas.Player.Mana, Is.EqualTo(peer.Fake.BattleCharas.Player.MaxMana));
        });
    }
}
