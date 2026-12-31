using AnoMech.Core.Game;
using AnoMech.Core.Game.Party;
using AnoMech.Core.SimObjects;
using AnoMech.Scenarios;
using AnoMech.Scenarios.Fru;
using AnoMech.Scenarios.Fru.P1Fatebreaker;

namespace AnoMech.Tests;

// RealHealth on: the sim's own HP is what the status list carries, a leave gives the client back its
// full HP, and each seat's doppel spawns with its role's max HP. Off (the default) none of it runs.
public class RealHealthTests
{
    private const float Frame = 1 / 60f;
    private const ushort Stun = 2;

    private static void Play(Action<FakeGame, Game> act, bool realHealth = true)
    {
        var fake = FakeGame.Install();
        fake.UserActions.Enabled = true;
        DalamudServices.Install(nameof(Plugin.Config), new Configuration { PullCountdownSeconds = 0, RealHealth = realHealth });
        var game = new Game();
        DalamudServices.Install(nameof(Plugin.Game), game);
        try
        {
            act(fake, game);
        }
        finally
        {
            game.Dispose();
        }
    }

    private static RunScenarioParams Params(Game game, PartyRole role)
        => new(game.Catalog.Scenarios.OfType<FruP1FatebreakerScenario>().Single(), new LocalPartyProvider { RoleOverride = role }, 0, 0, 1);

    private static void Wait(FakeGame fake, Game game, float seconds)
    {
        for (var t = 0f; t < seconds; t += Frame) fake.Frame(Frame, game.Tick);
    }

    [Test]
    public void StatusListGoesOutWithTheSimsHpOnceHit() => Play((fake, game) =>
    {
        game.EnterAndStart(Params(game, PartyRole.OffTank), SessionMode.Local);
        Wait(fake, game, 5f);
        var player = game.Player!;
        Assert.That(player.Health, Is.Not.Null);
        Assert.That(player.TakeDamage(20_000).HpLoss, Is.EqualTo(20_000));
        Wait(fake, game, 0.05f);
        Assert.That(fake.BattleCharas.Player.Health, Is.EqualTo(80_000));
    });

    [Test]
    public void DamageWithoutAStatusChangeStillMovesTheClientsHp() => Play((fake, game) =>
    {
        game.EnterAndStart(Params(game, PartyRole.OffTank), SessionMode.Local);
        Wait(fake, game, 5f);
        var player = game.Player!;
        player.AddStatus(Stun);
        Wait(fake, game, 0.05f);
        player.TakeDamage(30_000);
        Wait(fake, game, 0.05f);
        Assert.That(fake.BattleCharas.Player.Health, Is.EqualTo(70_000));
    });

    [Test]
    public void LeaveGivesTheClientItsFullHpBack() => Play((fake, game) =>
    {
        game.EnterAndStart(Params(game, PartyRole.OffTank), SessionMode.Local);
        Wait(fake, game, 5f);
        game.Player!.TakeDamage(60_000);
        Wait(fake, game, 0.05f);
        Assert.That(fake.BattleCharas.Player.Health, Is.EqualTo(40_000));
        game.LeaveNow();
        Assert.That(fake.BattleCharas.Player.Health, Is.EqualTo(fake.BattleCharas.Player.MaxHealth));
    });

    [Test]
    public void RevivePutsThePlayerBackAtFullHp() => Play((fake, game) =>
    {
        game.EnterAndStart(Params(game, PartyRole.OffTank), SessionMode.Local);
        Wait(fake, game, 5f);
        var player = game.Player!;
        player.TakeDamage(90_000);
        Wait(fake, game, 0.05f);
        game.Kill(player, "test");
        Wait(fake, game, 0.05f);
        Assert.That(player.Health!.Hp, Is.Zero);
        game.Reset();
        Wait(fake, game, 0.1f);
        Assert.That(player.Health!.Hp, Is.EqualTo(player.Health.MaxHp));
        Assert.That(fake.BattleCharas.Player.Health, Is.EqualTo(fake.BattleCharas.Player.MaxHealth));
    });

    [Test]
    public void DoppelsSpawnWithTheirRolesMaxHp() => Play((fake, game) =>
    {
        game.EnterAndStart(Params(game, PartyRole.OffTank), SessionMode.Local);
        Wait(fake, game, 5f);
        var world = game.World;
        foreach (var role in PerRole.All)
        {
            if (role == PartyRole.OffTank) continue;
            var member = world.Party.Get(role);
            if (member?.Proxy is not { Exists: true } proxy) continue;
            Assert.That(proxy.MaxHealth, Is.EqualTo(DoppelHealth.MaxHealthFor(role)), role.ToString());
        }
        Assert.That(world.Party.Get(PartyRole.MainTank)!.Proxy!.MaxHealth, Is.EqualTo(DoppelHealth.TankMaxHealth));
        Assert.That(world.Party.Get(PartyRole.RegenHealer)!.Proxy!.MaxHealth, Is.EqualTo(DoppelHealth.HealerMaxHealth));
        Assert.That(world.Party.Get(PartyRole.MeleeDpsA)!.Proxy!.MaxHealth, Is.EqualTo(DoppelHealth.DpsMaxHealth));
    });

    [Test]
    public void OffEverythingStaysOnTheClientsOwnHp() => Play((fake, game) =>
    {
        game.EnterAndStart(Params(game, PartyRole.OffTank), SessionMode.Local);
        Wait(fake, game, 5f);
        var player = game.Player!;
        Assert.That(player.Health, Is.Null);
        Assert.That(player.TakeDamage(20_000).HpLoss, Is.Zero);
        Assert.That(fake.BattleCharas.Player.Health, Is.EqualTo(100_000));
        Assert.That(game.World.Party.Get(PartyRole.MainTank)!.Proxy!.MaxHealth, Is.EqualTo(100_000));
    }, realHealth: false);
}
