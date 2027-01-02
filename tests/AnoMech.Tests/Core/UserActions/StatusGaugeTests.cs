using AnoMech.Core.Native.Interfaces;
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

    private void Run(IUserActionHandler handler, float seconds, Action? eachFrame = null)
    {
        for (var t = 0f; t < seconds - Frame / 2f; t += Frame)
        {
            handler.OnTick(Frame);
            fake.Frame(Frame, game.Tick);
            eachFrame?.Invoke();
        }
    }

    private List<SimPet> Pets => game.World.Children.OfType<SimPet>().Where(p => p.IsActive).ToList();

    [TestCase(16501u, 16504u)]
    [TestCase(16472u, 17904u)]
    public void AHelperComesGoesForTheBossHitsItAndLeaves(uint button, uint firstHit)
    {
        game.GodMode = true;
        var handler = new HelperHandler();
        handler.OnScenarioStart();
        handler.OnAction(ActionType.Action, button);
        Run(handler, 5f);
        Assert.That(Pets, Has.Count.EqualTo(1));
        var hits = Helpers.CalledBy(button, level)!.Hits;
        Run(handler, 15f);
        var shown = fake.Timeline.Rows.Where(row => row["kind"] == "ability").Select(row => row["id"]).ToList();
        Assert.That(hits[0].ActionId, Is.EqualTo(firstHit));
        foreach (var hit in hits.DistinctBy(h => h.ActionId)) Assert.That(shown, Does.Contain(hit.ActionId.ToString()));
        Run(handler, 3f);
        Assert.That(Pets, Is.Empty);
        Assert.That(hits.Sum(h => h.Share), Is.EqualTo(1f).Within(0.001f));
        Assert.That(hits, Has.All.Matches<Helpers.Hit>(h => Natives.Data.Action(h.ActionId) is not null));
    }

    [Test]
    public void AHelperGoesWithThePlayersDeathAndTheRun([Values] bool death)
    {
        var handler = new HelperHandler();
        handler.OnAction(ActionType.Action, Helpers.AutomatonQueen);
        Run(handler, 1f);
        Assert.That(Pets, Has.Count.EqualTo(1));
        if (death) handler.OnDeath(); else handler.OnRunEnd();
        fake.Frame(Frame, game.Tick);
        Assert.That(Pets, Is.Empty);
    }

    [TestCase(3639u, GroundCircles.SaltedEarth, 15f)]
    [TestCase(2270u, GroundCircles.Doton, 18f)]
    [TestCase(24401u, GroundCircles.Hellsgate, 10f)]
    [TestCase(16014u, GroundCircles.Improvisation, 15f)]
    [TestCase(3613u, GroundCircles.CollectiveUnconscious, 18f)]
    public void ACircleStaysAsLongAsItsStatus(uint action, uint vfx, float seconds)
    {
        game.GodMode = true;
        var areas = new AuraHandler();
        areas.OnScenarioStart();
        List<SimEventObject> There() => game.World.Children.OfType<SimEventObject>().Where(o => o.IsActive && o.EObjRowId == vfx).ToList();
        Press(action);
        fake.Frame(Frame, game.Tick);
        Assert.That(There(), Has.Count.EqualTo(1));
        Run(areas, seconds - 0.5f);
        Assert.That(There(), Has.Count.EqualTo(1));
        Run(areas, 1f);
        Assert.That(There(), Is.Empty);
    }

    [Test]
    public void TheStarGoesOffWhereItStandsBySecondPressOrByItself([Values] bool pressed)
    {
        game.GodMode = true;
        var areas = new AuraHandler();
        areas.OnScenarioStart();
        bool Healed(uint action) => fake.Timeline.Rows.Any(row => row["kind"] == "ability" && row["id"] == action.ToString());
        Press(7439);
        Run(areas, 2f);
        Assert.That(Pets.Single().StandsStill, Is.True);
        if (pressed)
        {
            Press(8324);
            Run(areas, 0.2f);
            Assert.That(Healed(7440), Is.True);
        }
        else
        {
            Run(areas, 17f);
            Assert.That(Healed(7441), Is.False);
            Run(areas, 2f);
            Assert.That(Healed(7441), Is.True);
        }
        Run(areas, 2f);
        Assert.That(Pets, Is.Empty);
    }

    [Test]
    public void TheBellStandsRingsAndHealsForWhatIsLeft()
    {
        game.GodMode = true;
        var areas = new AuraHandler();
        areas.OnScenarioStart();
        int Times(uint action) => fake.Timeline.Rows.Count(row => row["kind"] == "ability" && row["id"] == action.ToString());
        Press(25862);
        Run(areas, 2f);
        Assert.That(Pets.Single().BNpcBaseId, Is.EqualTo(13961));
        StatusReactions.Hit(Player, Player.ActiveStatuses, 40000);
        Assert.That(Times(25863), Is.EqualTo(1));
        Run(areas, 1f);
        Press(28509);
        Assert.That(Times(25864), Is.EqualTo(1));
        Assert.That(Player.HasStatus(2709), Is.False);
        Run(areas, 2f);
        Assert.That(Pets, Is.Empty);
    }

    [Test]
    public void AStarLeavesTheFaerieWhereSheIs()
    {
        game.World.SpawnPet(PetHandler.Eos.BaseId, PetHandler.Eos.NameId);
        Press(7439);
        fake.Frame(Frame, game.Tick);
        Assert.That(Pets, Has.Count.EqualTo(2));
        game.World.DismissPet();
        fake.Frame(Frame, game.Tick);
        Assert.That(Pets.Single().StandsStill, Is.True);
    }

    [Test]
    public void AetherpactHealsUntilItIsDissolved()
    {
        game.GodMode = true;
        game.World.SpawnPet(PetHandler.Eos.BaseId, PetHandler.Eos.NameId);
        var handler = new FeyUnionHandler();
        var ally = game.World.Party.Get(PartyRole.MainTank)!;
        handler.OnAction(ActionType.Action, FeyUnionHandler.Aetherpact, (ulong)ally.GameObjectId);
        Assert.That(handler.AdjustActionId(FeyUnionHandler.Aetherpact), Is.EqualTo(FeyUnionHandler.DissolveUnion));
        Run(handler, 1f);
        Assert.That(ally.HasStatus(FeyUnionHandler.OnTheHealed), Is.False);
        Run(handler, 1f);
        Assert.That(ally.HasStatus(FeyUnionHandler.OnTheHealed), Is.True);
        Assert.That(Pets.Single().HasStatus(FeyUnionHandler.OnTheFaerie), Is.True);
        handler.OnAction(ActionType.Action, FeyUnionHandler.DissolveUnion, 0);
        Assert.That(ally.HasStatus(FeyUnionHandler.OnTheHealed), Is.False);
        Assert.That(Pets.Single().HasStatus(FeyUnionHandler.OnTheFaerie), Is.False);
        Assert.That(handler.AdjustActionId(FeyUnionHandler.Aetherpact), Is.Null);
    }

    [Test]
    public void TheWardensPaeanStopsOneDebuffThatCouldBeCleansed()
    {
        var ally = game.World.Party.Get(PartyRole.MainTank)!;
        var (cleansable, lasting) = ((ushort)17, (ushort)43);   // Paralysis, Weakness
        Assert.That((Natives.Data.Status(cleansable)!.CanDispel, Natives.Data.Status(lasting)!.CanDispel), Is.EqualTo((true, false)));
        ally.AddStatus(866, 30f);
        ally.AddStatus(lasting, 30f);
        fake.Frame(Frame, game.Tick);
        Assert.That((ally.HasStatus(866), ally.HasStatus(lasting)), Is.EqualTo((true, true)));
        ally.AddStatus(cleansable, 30f);
        fake.Frame(Frame, game.Tick);
        fake.Frame(Frame, game.Tick);
        Assert.That((ally.HasStatus(866), ally.HasStatus(cleansable)), Is.EqualTo((false, false)));
        ally.AddStatus(cleansable, 30f);
        fake.Frame(Frame, game.Tick);
        Assert.That(ally.HasStatus(cleansable), Is.True);
    }

    [Test]
    public void OverheatedRunsTheHeatTimer()
    {
        Player.AddStatus(2688, 10f, 5);
        Wait(0f, JobId.Machinist);
        Assert.That((gauge.Machinist.OverheatTimeRemaining, gauge.Machinist.TimerActive & 1), Is.EqualTo(((short)10000, 1)));
        Wait(10.1f, JobId.Machinist);
        Assert.That((gauge.Machinist.OverheatTimeRemaining, gauge.Machinist.TimerActive & 1), Is.EqualTo(((short)0, 0)));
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

    // Level 100: one for a critical hit, one for Brotherhood, none for Six-sided Star's critical hit.
    [TestCase(36946u, false, false, 0)]
    [TestCase(36946u, true, false, 1)]
    [TestCase(36946u, false, true, 1)]
    [TestCase(36946u, true, true, 2)]
    [TestCase(16476u, true, false, 0)]
    public void ACriticalWeaponskillOpensAChakra(uint action, bool critical, bool brotherhood, int opened)
        => Assert.That(PartyProcHandler.Opened(100, action, critical, brotherhood, new Random(1)), Is.EqualTo(opened));

    [Test]
    public void LeapingOpoIsCertainlyCriticalInItsForm()
    {
        const uint leapingOpo = 36945, risingRaptor = 36946;
        Assert.That(PartyProcHandler.CertainCritical(Player, leapingOpo), Is.False);
        Player.AddStatus(107, 30f);
        Assert.That(PartyProcHandler.CertainCritical(Player, leapingOpo), Is.True);
        Assert.That(PartyProcHandler.CertainCritical(Player, risingRaptor), Is.False);
    }

    [Test]
    public void AHitGoesByTheNumberShown()
    {
        NumberRolls.Showed(1, true);
        NumberRolls.Showed(1, false);
        Assert.That(NumberRolls.TakeShown(1), Is.True, "one of several enemies");
        Assert.That(NumberRolls.TakeShown(1), Is.Null);
        NumberRolls.Showed(1, true);
        Assert.That(NumberRolls.TakeShown(2), Is.Null);
    }

    // Seven others for 20 s are 56 weaponskills, one partner has 8 in them.
    [TestCase(JobId.Monk, 1182, 7, 11.2)]
    [TestCase(JobId.Dancer, 1822, 7, 11.2)]
    [TestCase(JobId.Dancer, 2105, 1, 1.6)]
    [TestCase(JobId.Dancer, 1182, 7, 0.0)]
    public void ThePartyFeedsTheGaugeUnderTheBuff(JobId job, int status, int members, double expected)
    {
        foreach (var enemy in game.World.Children.OfType<SimEnemy>()) enemy.SetTargetable(true);
        var others = Enumerable.Range(0, 8).Select(game.World.Party.Get).Where(m => m is not null && !ReferenceEquals(m, Player)).ToList();
        foreach (var member in others.Take(members)) member!.AddStatus((ushort)status, 0f);
        var handler = new PartyProcHandler();
        handler.OnScenarioStart();
        const int rounds = 200;
        var procs = 0;
        for (var t = 0f; t < 20f * rounds; t += 0.1f) procs += handler.PartyProcs(game, Player, job, 0.1f);
        Assert.That(procs / (double)rounds, Is.EqualTo(expected).Within(0.12 * expected));
    }

    [Test]
    public void VerflareIsCertainBehindWhiteMana()
    {
        int Of(int own, int other) { var rng = new Random(1); return Enumerable.Range(0, 1000).Count(_ => BehindEffect.Goes(own, other, 0.2f, rng)); }
        Assert.That(Of(40, 41), Is.EqualTo(1000));
        Assert.That(Of(41, 41), Is.EqualTo(200).Within(50));
        Assert.That(Of(50, 41), Is.EqualTo(200).Within(50));
    }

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
