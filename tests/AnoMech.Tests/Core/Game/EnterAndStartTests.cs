using AnoMech.Core.Game;
using AnoMech.Core.Game.Party;
using AnoMech.Scenarios;
using AnoMech.Scenarios.Fru.P1Fatebreaker;

namespace AnoMech.Tests;

// A first Start zones in and waits a little; whatever the player clicks meanwhile comes first.
public class EnterAndStartTests
{
    private const float Frame = 1 / 60f;

    private static void Play(Action<FakeGame, Game, List<IScenario>> act)
    {
        var fake = FakeGame.Install();
        DalamudServices.Install(nameof(Plugin.Config), new Configuration { PullCountdownSeconds = 0 });
        var game = new Game();
        DalamudServices.Install(nameof(Plugin.Game), game);
        var started = new List<IScenario>();
        game.RunStarted += (p, _) => started.Add(p.Scenario);
        try
        {
            act(fake, game, started);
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

    [Test]
    public void OneClickStartsOneRun() => Play((fake, game, started) =>
    {
        game.EnterAndStart(Params<FruP1FullScenario>(game), SessionMode.Local);
        Wait(fake, game, 5f);
        Assert.That(started, Has.Count.EqualTo(1));
    });

    [Test]
    public void ASecondStartReplacesTheOneThatWaits() => Play((fake, game, started) =>
    {
        game.EnterAndStart(Params<FruP1FullScenario>(game), SessionMode.Local);
        Wait(fake, game, 1f);
        var second = Params<FruP1TowersScenario>(game);
        game.EnterAndStart(second, SessionMode.Local);
        Wait(fake, game, 5f);
        Assert.That(started, Is.EqualTo(new[] { second.Scenario }));
        Assert.That(game.World.Events.Elapsed, Is.GreaterThan(4.5f), "never started over");
    });

    [Test]
    public void LeavingCallsItOff() => Play((fake, game, started) =>
    {
        game.EnterAndStart(Params<FruP1FullScenario>(game), SessionMode.Local);
        Wait(fake, game, 1f);
        game.LeaveNow();
        game.ZoneIn(game.Catalog.Scenarios.OfType<FruP1FullScenario>().Single().Phase.Zone, SessionMode.Local);
        Wait(fake, game, 5f);
        Assert.That(started, Is.Empty);
    });
}
