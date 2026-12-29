using AnoMech.Core.Game;
using AnoMech.Core.Game.Party;
using AnoMech.Core.SimObjects;
using AnoMech.Scenarios;
using AnoMech.Scenarios.Fru.P1Fatebreaker;
using System.Numerics;
using static AnoMech.Scenarios.Fru.FruConstants;

namespace AnoMech.Tests;

// Leaving restores the player and unloads the stay even when a teardown step throws.
public class LeaveTests
{
    private const float Frame = 1 / 60f;
    // Locks actions, so the player is in the status list as afflicted.
    private const ushort Stun = 2;

    private static void Play(Action<FakeGame, Game> act)
    {
        var fake = FakeGame.Install();
        DalamudServices.Install(nameof(Plugin.Config), new Configuration { PullCountdownSeconds = 0 });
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

    private static RunScenarioParams Params<T>(Game game) where T : IScenario
        => new(game.Catalog.Scenarios.OfType<T>().Single(), new LocalPartyProvider { RoleOverride = PartyRole.OffTank }, 0, 0, 1);

    private static void Wait(FakeGame fake, Game game, float seconds)
    {
        for (var t = 0f; t < seconds; t += Frame) fake.Frame(Frame, game.Tick);
    }

    private static IZone ZoneOf(Game game) => game.Catalog.Scenarios.OfType<FruP1FullScenario>().Single().Phase.Zone;

    private static void AssertLeftCleanly(FakeGame fake, Game game, int exits)
    {
        Assert.Multiple(() =>
        {
            Assert.That(fake.UserActions.SessionCalls, Is.EqualTo(new[] { "start", "end" }));
            Assert.That(fake.Zone.IsActive, Is.False);
            Assert.That(game.Zone, Is.Null);
            Assert.That(exits, Is.EqualTo(1));
        });
    }

    private static void AssertCanEnterAgain(FakeGame fake, Game game, IZone zone)
    {
        string? refusal = null;
        game.ZoneIn(zone, SessionMode.Local, r => refusal = r);
        Wait(fake, game, 0.1f);
        Assert.Multiple(() =>
        {
            Assert.That(refusal, Is.Null);
            Assert.That(fake.Zone.IsActive, Is.True);
            Assert.That(game.Zone, Is.EqualTo(zone));
        });
    }

    [Test]
    public void AThrowingPartyDespawnStillRestoresThePlayerAndLetsAStayBeEnteredAgain() => Play((fake, game) =>
    {
        var zone = ZoneOf(game);
        game.EnterAndStart(Params<FruP1FullScenario>(game), SessionMode.Local);
        Wait(fake, game, 5f);
        Assert.That(game.ActiveScenario, Is.Not.Null);
        var exits = 0;
        game.InstanceExited += () => exits++;
        game.Reset();
        Wait(fake, game, 0.1f);
        fake.BattleCharas.ThrowOnNextStatusList = true;
        game.LeaveNow();
        AssertLeftCleanly(fake, game, exits);
        AssertCanEnterAgain(fake, game, zone);
    });

    [Test]
    public void AThrowingRunEndStillRestoresThePlayerAndLetsAStayBeEnteredAgain() => Play((fake, game) =>
    {
        var zone = ZoneOf(game);
        game.EnterAndStart(Params<FruP1FullScenario>(game), SessionMode.Local);
        Wait(fake, game, 5f);
        Assert.That(game.ActiveScenario, Is.Not.Null);
        var exits = 0;
        game.InstanceExited += () => exits++;
        fake.BattleCharas.ThrowOnNextStatusList = true;
        game.LeaveNow();
        AssertLeftCleanly(fake, game, exits);
        AssertCanEnterAgain(fake, game, zone);
    });

    [Test]
    public void AThrowingEntranceBarrierUndoesTheEntryAndLetsAStayBeEnteredAgain() => Play((fake, game) =>
    {
        var zone = ZoneOf(game);
        var exits = 0;
        game.InstanceExited += () => exits++;
        fake.EventObjects.ThrowOnNextSpawn = true;
        string? refusal = null;
        game.ZoneIn(zone, SessionMode.Local, r => refusal = r);
        Wait(fake, game, 0.1f);
        Assert.Multiple(() =>
        {
            Assert.That(refusal, Is.Not.Null);
            Assert.That(fake.UserActions.SessionCalls, Is.EqualTo(new[] { "start", "end" }));
            Assert.That(fake.Zone.IsActive, Is.False);
            Assert.That(game.Zone, Is.Null);
            Assert.That(exits, Is.Zero, "no stay was entered");
        });
        AssertCanEnterAgain(fake, game, zone);
    });

    [Test]
    public void AChildThatThrowsOnDespawnStillLeavesNothingBehind() => Play((fake, game) =>
    {
        var zone = ZoneOf(game);
        game.EnterAndStart(Params<FruP1FullScenario>(game), SessionMode.Local);
        Wait(fake, game, 5f);
        Assert.That(game.ActiveScenario, Is.Not.Null);
        var world = game.World;
        world.SpawnEventObject(new EventObjectSpawnConfig { EObjId = 1 });
        world.SpawnEventObject(new EventObjectSpawnConfig { EObjId = 1 });
        Assert.That(world.Children.Count(), Is.GreaterThan(2));
        var exits = 0;
        game.InstanceExited += () => exits++;
        fake.EventObjects.ThrowOnNextDespawn = true;
        game.LeaveNow();
        AssertLeftCleanly(fake, game, exits);
        Assert.Multiple(() =>
        {
            Assert.That(world.Children, Is.Empty);
            Assert.That(world.Events.IsEmpty, Is.True);
        });
        AssertCanEnterAgain(fake, game, zone);
    });

    [Test]
    public void AFailedReviveAtLeaveIsRetriedByDespawn() => Play((fake, game) =>
    {
        var zone = ZoneOf(game);
        fake.BattleCharas.Player.MaxMana = 10_000;
        fake.BattleCharas.Player.Mana = 10_000;
        game.EnterAndStart(Params<FruP1FullScenario>(game), SessionMode.Local);
        Wait(fake, game, 5f);
        Assert.That(game.Player, Is.Not.Null);
        var player = game.Player!;
        game.Kill(player, "test");
        Assert.That(player.Dead, Is.True);
        var exits = 0;
        game.InstanceExited += () => exits++;
        fake.BattleCharas.ThrowOnNextStatusList = true;
        game.LeaveNow();
        AssertLeftCleanly(fake, game, exits);
        Assert.Multiple(() =>
        {
            Assert.That(player.Dead, Is.False);
            Assert.That(fake.BattleCharas.Player.Health, Is.EqualTo(fake.BattleCharas.Player.MaxHealth));
            Assert.That(fake.BattleCharas.Player.Mana, Is.EqualTo(fake.BattleCharas.Player.MaxMana));
        });
        AssertCanEnterAgain(fake, game, zone);
    });

    [Test]
    public void AStatusThatThrowsOnLeaveStillEndsTheOthersAndRevives() => Play((fake, game) =>
    {
        game.EnterAndStart(Params<FruP1FullScenario>(game), SessionMode.Local);
        Wait(fake, game, 5f);
        Assert.That(game.Player, Is.Not.Null);
        var player = game.Player!;
        player.MoveTo(new Vector3(100f, 0f, 100f));
        game.Kill(player, "test");
        Wait(fake, game, 0.1f);
        Assert.That(player.Dead, Is.True);
        player.AddStatus(StatusId.FloatingFetters);
        player.AddStatus(Stun);
        fake.BattleCharas.ThrowOnNextLoseEffect = true;
        game.Reset();
        Wait(fake, game, 0.1f);
        Assert.Multiple(() =>
        {
            Assert.That(player.ActiveStatuses, Is.Empty);
            Assert.That(player.Dead, Is.False);
            Assert.That(player.MoveDestination, Is.Null);
        });
    });

    [Test]
    public void AKeptMemberLeftDeadByAFailedReviveIsRevivedAtTheNextStart() => Play((fake, game) =>
    {
        var zone = ZoneOf(game);
        game.EnterAndStart(Params<FruP1FullScenario>(game), SessionMode.Local);
        Wait(fake, game, 5f);
        Assert.That(game.Player, Is.Not.Null);
        var player = game.Player!;
        game.Kill(player, "test");
        Wait(fake, game, 0.1f);
        fake.BattleCharas.ThrowOnNextStatusList = true;
        game.Reset();
        Wait(fake, game, 0.1f);
        Assert.That(player.Dead, Is.True, "the failed revive left it down");
        game.StartScenario(Params<FruP1FullScenario>(game));
        Wait(fake, game, 0.1f);
        Assert.Multiple(() =>
        {
            Assert.That(game.ActiveScenario, Is.Not.Null);
            Assert.That(player.Dead, Is.False);
            Assert.That(fake.Zone.IsActive, Is.True);
        });
        Assert.That(game.Zone, Is.EqualTo(zone));
    });

    [Test]
    public void AStatusListFailureOnLeaveStillReleasesTheHeldMovementAndAfflictions() => Play((fake, game) =>
    {
        var zone = ZoneOf(game);
        game.EnterAndStart(Params<FruP1FullScenario>(game), SessionMode.Local);
        Wait(fake, game, 5f);
        game.Reset();
        Wait(fake, game, 0.1f);
        Assert.That(game.Player, Is.Not.Null);
        game.Player!.AddStatus(StatusId.FloatingFetters);
        game.Player!.AddStatus(Stun);
        Wait(fake, game, 0.1f);
        Assert.Multiple(() =>
        {
            Assert.That(fake.PlayerInput.HoldMovement, Is.True);
            Assert.That(fake.PlayerConditions.StatusAffliction, Is.True);
        });
        var exits = 0;
        game.InstanceExited += () => exits++;
        fake.BattleCharas.ThrowOnNextStatusList = true;
        game.LeaveNow();
        AssertLeftCleanly(fake, game, exits);
        Assert.Multiple(() =>
        {
            Assert.That(fake.PlayerInput.HoldMovement, Is.False);
            Assert.That(fake.PlayerConditions.StatusAffliction, Is.False);
            Assert.That(fake.PlayerConditions.ControlAffliction, Is.False);
        });
        AssertCanEnterAgain(fake, game, zone);
    });
}
