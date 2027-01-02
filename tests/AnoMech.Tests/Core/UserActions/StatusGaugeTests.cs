using AnoMech.Core.Game;
using AnoMech.Core.Game.Party;
using AnoMech.Core.SimObjects;
using AnoMech.Core.UserActions;
using AnoMech.Core.UserActions.Jobs;
using AnoMech.Scenarios.Fru.P1Fatebreaker;
using AnoMech.Scenarios.Tea.P1LivingLiquid;
using FFXIVClientStructs.FFXIV.Client.Game;
using FFXIVClientStructs.FFXIV.Client.Game.Gauge;

namespace AnoMech.Tests;

// The gauge timers the client goes by, on a gauge of the test's own: the real one needs the client.
[TestFixture(typeof(TeaP1LivingLiquidScenario), 80)]
[TestFixture(typeof(FruP1FatebreakerScenario), 100)]
public unsafe class StatusGaugeTests(Type scenarioType, int level)
{
    private const float Frame = ScenarioRun.FrameSeconds;
    private const uint Geirskogul = 3555, Stardiver = 16480;
    private const ushort LifeOfTheDragon = 3177, NastrondReady = 3844, StarcrossReady = 3846, Darkside = 751, Enshrouded = 2593;

    private FakeGame fake = null!;
    private Game game = null!;
    private JobGaugeManager gauge;
    private SimPlayer Player => game.World.Party.Player!;

    [SetUp]
    public void Start()
    {
        fake = FakeGame.Install();
        DebugBotControl.Enabled = false;
        fake.UserActions.Enabled = true;
        fake.BattleCharas.Player.ClassJob = 22;
        DalamudServices.Install(nameof(Plugin.Log), TraceLog.Create(() => 0f));
        DalamudServices.Install(nameof(Plugin.Config), new Configuration { Ping = PingSetting.Off });
        game = new Game();
        DalamudServices.Install(nameof(Plugin.Game), game);
        game.ZoneIn(Scenario.Phase.Zone, SessionMode.Local);
        Run();
        for (var i = 0; i < 400 && !game.World.Children.OfType<SimEnemy>().Any(e => e.IsActive); i++) fake.Frame(Frame, game.Tick);
        Assert.That(game.World.DutyLevel, Is.EqualTo(level));
        gauge = default;
    }

    private AnoMech.Scenarios.IScenario Scenario => game.Catalog.Scenarios.Single(s => s.GetType() == scenarioType);

    private void Run() => game.StartScenario(new RunScenarioParams(Scenario, new LocalPartyProvider { RoleOverride = PartyRole.MeleeDpsA }, null, 0, 1));

    [TearDown]
    public void Stop() => game.Dispose();

    private void Press(uint action) => JobActions.ApplyEffects(Player, action, (ulong)Player.GameObjectId, new Random(1));

    private void Wait(float seconds, JobId job)
    {
        for (var t = 0f; t < seconds - Frame / 2f; t += Frame) Player.Tick(Frame);
        fixed (JobGaugeManager* jgm = &gauge) StatusGaugeHandler.Follow(jgm, job, Player);
    }

    private (int State, int Timer) Life => (gauge.Dragoon.LotdState, gauge.Dragoon.LotdTimer);

    [Test]
    public void GeirskogulOpensLifeOfTheDragonFor20Seconds()
    {
        Press(Geirskogul);
        Wait(0f, JobId.Dragoon);
        Assert.That(Life, Is.EqualTo((2, 20000)));
        Assert.That(Player.HasStatus(NastrondReady), Is.True);
        Wait(5f, JobId.Dragoon);
        Assert.That(Life.State, Is.EqualTo(2));
        Assert.That(Life.Timer, Is.EqualTo(15000).Within(20));
        Press(Stardiver);
        Assert.That(Player.HasStatus(StarcrossReady), Is.EqualTo(level == 100));
        Wait(14.9f, JobId.Dragoon);
        Assert.That(Life.State, Is.EqualTo(2));
        Assert.That(Player.HasStatus(StarcrossReady), Is.EqualTo(level == 100));
        Wait(0.2f, JobId.Dragoon);
        Assert.That(Life, Is.EqualTo((0, 0)));
        Assert.That(Player.HasStatus(StarcrossReady), Is.False, "it ends with Life of the Dragon");
    }

    [Test]
    public void DeathEndsLifeOfTheDragon()
    {
        Press(Geirskogul);
        Wait(1f, JobId.Dragoon);
        Player.Die(SimCharacterDeathExtensions.Environment, "test");
        Wait(0f, JobId.Dragoon);
        Assert.That(Life, Is.EqualTo((0, 0)));
    }

    [Test]
    public void ARestartEndsLifeOfTheDragon()
    {
        Press(Geirskogul);
        Wait(1f, JobId.Dragoon);
        Run();
        fake.Frame(Frame, game.Tick);
        Wait(0f, JobId.Dragoon);
        Assert.That(Life, Is.EqualTo((0, 0)));
    }

    [Test]
    public void CircleOfPowerEndsWithLeyLines()
    {
        const uint leyLines = 3573;
        const ushort lines = 737, circle = 738;
        var areas = new AuraHandler();
        areas.OnScenarioStart();
        Press(leyLines);
        for (var t = 0f; t < 21f; t += Frame)
        {
            Player.Tick(Frame);
            areas.OnTick(Frame);
            if (t > 0.1f && MathF.Abs(t - 20f) > 0.1f) Assert.That((Player.HasStatus(lines), Player.HasStatus(circle)), Is.EqualTo((t < 20f, t < 20f)), $"at {t:F2}s");
        }
    }

    // Ley Lines; Starry Muse is the same effect, but its press needs the client's sheets.
    [TestCase(3573u, 738, 3f)]
    public void ACirclesBuffComesAndGoesWithTheStep(uint action, int buff, float radius)
    {
        var areas = new AuraHandler();
        areas.OnScenarioStart();
        var home = Player.Position;
        Press(action);
        void Step(float away)
        {
            Player.SetPosition(home + new System.Numerics.Vector3(away, 0f, 0f));
            Player.Tick(Frame);
            areas.OnTick(Frame);
        }
        for (var t = 0f; t < 1f; t += Frame) Step(0f);
        Assert.That(Player.HasStatus((ushort)buff), Is.True);
        Step(radius + 2f);
        Assert.That(Player.HasStatus((ushort)buff), Is.False, "at once on the way out");
        for (var t = 0f; t < 4f; t += Frame) Step(radius + 2f);
        Assert.That(Player.HasStatus((ushort)buff), Is.False);
        Step(0f);
        Assert.That(Player.HasStatus((ushort)buff), Is.True, "at once on the way in");
        for (var t = 0f; t < 8f; t += Frame)
        {
            Step(0f);
            Assert.That(Player.HasStatus((ushort)buff), Is.True, "renewed while inside");
        }
    }

    [Test]
    public void LeyLinesAreDrawnUntilTheyEndAndRetraceMovesThem()
    {
        var areas = new AuraHandler();
        areas.OnScenarioStart();
        List<SimEventObject> Drawn() => game.World.Children.OfType<SimEventObject>().Where(o => o.IsActive && o.EObjRowId == GroundCircles.LeyLines).ToList();
        var first = Player.Position;
        Press(3573);
        Assert.That(Drawn().Single().Position, Is.EqualTo(first));
        Assert.That(Drawn().Single().SpawnConfig.Radius, Is.EqualTo(3f));
        Player.SetPosition(first + new System.Numerics.Vector3(7f, 0f, 0f));
        Press(36988);
        Assert.That(Drawn().Single().Position, Is.EqualTo(Player.Position), "moved, not doubled");
        for (var t = 0f; t < 20.2f; t += Frame)
        {
            Player.Tick(Frame);
            areas.OnTick(Frame);
        }
        Assert.That(Drawn(), Is.Empty);
    }

    [Test]
    public void APetArrivesFollowsAndMakesWayForTheNext()
    {
        var carbuncle = game.World.SpawnPet(PetHandler.Carbuncle.BaseId, PetHandler.Carbuncle.NameId);
        Assert.That(carbuncle, Is.Not.Null);
        for (var i = 0; i < 30; i++) fake.Frame(Frame, game.Tick);
        Player.SetPosition(Player.Position + new System.Numerics.Vector3(8f, 0f, 0f));
        for (var t = 0f; t < 4f; t += Frame) fake.Frame(Frame, game.Tick);
        Assert.That(System.Numerics.Vector3.Distance(carbuncle!.Position, Player.Position), Is.LessThan(4f));
        Assert.That(game.World.Party.ActiveMembers().Count(), Is.EqualTo(8), "no party member");
        var seraph = game.World.SpawnPet(PetHandler.Seraph.BaseId, PetHandler.Seraph.NameId);
        fake.Frame(Frame, game.Tick);
        Assert.That(game.World.Children.OfType<SimPet>().Where(p => p.IsActive), Is.EqualTo(new[] { seraph }));
        game.World.DismissPet();
        fake.Frame(Frame, game.Tick);
        Assert.That(game.World.Children.OfType<SimPet>(), Is.Empty);
    }

    // The ids the client's own checks for the trance buttons want.
    [TestCase(7427u, 10)]
    [TestCase(25831u, 14)]
    [TestCase(36992u, 46)]
    [TestCase(16545u, 15)]
    public void ASummonChangesThePetsEntry(uint action, int pet) => Assert.That(PetHandler.CalledBy(action)?.Id, Is.EqualTo((byte)pet));

    [Test]
    public void SpeedBuffsMultiply()
    {
        Assert.That(HasteHandler.Of(_ => false), Is.EqualTo(100));
        Assert.That(HasteHandler.Of(s => s == 738), Is.EqualTo(85));
        Assert.That(HasteHandler.Of(s => s == 157), Is.EqualTo(80));
        Assert.That(HasteHandler.Of(s => s == 3669), Is.EqualTo(85), "Swiftscaled");
        Assert.That(HasteHandler.Of(s => s == 3689), Is.EqualTo(100), "the client does Inspiration itself");
    }

    [Test]
    public void ABardSpeedsUpWithThePaeonAndItsMuse()
    {
        static int Recast(int paeon, int muse) => HasteHandler.Of(_ => false, BardStateHandler.SpeedOff(paeon, muse));
        Assert.That(Enumerable.Range(0, 5).Select(stacks => Recast(stacks, 0)), Is.EqualTo(new[] { 100, 96, 92, 88, 84 }));
        Assert.That(Enumerable.Range(0, 5).Select(stacks => Recast(0, stacks)), Is.EqualTo(new[] { 100, 99, 98, 96, 88 }));
    }

    [TestCase(100, false, 2.56f)]
    [TestCase(80, false, 2.048f)]
    [TestCase(80, true, 1.024f)]
    [TestCase(0, false, 2.56f)]
    public void SwingsSpeedUpWithHasteAndRiddleOfWind(int haste, bool riddleOfWind, float delay)
        => Assert.That(AutoAttackHandler.DelayOf(2.56f, haste, riddleOfWind), Is.EqualTo(delay).Within(0.001f));

    [Test]
    public void DemiSummonsComeInTurn()
    {
        const AetherFlags bahamut = AetherFlags.None, phoenix = AetherFlags.PhoenixPrimed;
        static string Name(AetherFlags f) => (f & AetherFlags.SolarBahamutFirstPrimed) != 0 ? "Solar" : f == phoenix ? "Phoenix" : f == bahamut ? "Bahamut" : "?";
        string Turns(int at)
        {
            var state = SummonerStateHandler.First(at);
            var names = new List<string>();
            for (var i = 0; i < 5; i++) { names.Add(Name(state)); state = SummonerStateHandler.After(state, at); }
            return string.Join(" ", names);
        }
        Assert.That(Turns(100), Is.EqualTo("Solar Bahamut Solar Phoenix Solar"));
        Assert.That(Turns(80), Is.EqualTo("Bahamut Phoenix Bahamut Phoenix Bahamut"));
        Assert.That(Turns(70), Is.EqualTo("Bahamut Bahamut Bahamut Bahamut Bahamut"));
    }

    [Test]
    public void DarksideAndEnshroudedRunInTheGaugeToo()
    {
        Player.AddStatus(Darkside, 60f);
        Player.AddStatus(Enshrouded, 30f);
        Wait(0f, JobId.DarkKnight);
        Assert.That(gauge.DarkKnight.DarksideTimer, Is.EqualTo(60000));
        gauge = default;
        Wait(0f, JobId.Reaper);
        Assert.That(gauge.Reaper.EnshroudedTimeRemaining, Is.EqualTo(30000));
        Player.RemoveStatus(Enshrouded);
        Wait(0f, JobId.Reaper);
        Assert.That(gauge.Reaper.EnshroudedTimeRemaining, Is.Zero);
    }
}
