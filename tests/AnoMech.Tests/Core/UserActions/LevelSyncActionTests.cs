using AnoMech.Core.Game;
using AnoMech.Core.Game.Party;
using AnoMech.Core.SimObjects;
using AnoMech.Core.UserActions;
using AnoMech.Core.UserActions.Jobs;
using AnoMech.Scenarios.Fru.P1Fatebreaker;
using AnoMech.Scenarios.Tea.P1LivingLiquid;
using FFXIVClientStructs.FFXIV.Client.Game.Gauge;

namespace AnoMech.Tests;

// The buttons whose follow-ups are learned after level 80: The Epic of Alexander gives none of those, Futures Rewritten all.
[TestFixture(typeof(TeaP1LivingLiquidScenario), 80)]
[TestFixture(typeof(FruP1FatebreakerScenario), 100)]
public class LevelSyncActionTests(Type scenarioType, int level)
{
    private Game game = null!;
    private SimPlayer Player => game.World.Party.Player!;

    [OneTimeSetUp]
    public void Start()
    {
        var fake = FakeGame.Install();
        DebugBotControl.Enabled = false;
        fake.UserActions.Enabled = true;
        fake.BattleCharas.Player.ClassJob = 19;
        DalamudServices.Install(nameof(Plugin.Log), TraceLog.Create(() => 0f));
        DalamudServices.Install(nameof(Plugin.Config), new Configuration { Ping = PingSetting.Off });
        game = new Game();
        DalamudServices.Install(nameof(Plugin.Game), game);
        game.GodMode = true;
        var scenario = game.Catalog.Scenarios.Single(s => s.GetType() == scenarioType);
        game.ZoneIn(scenario.Phase.Zone, SessionMode.Local);
        game.StartScenario(new RunScenarioParams(scenario, new LocalPartyProvider { RoleOverride = PartyRole.OffTank }, null, 0, 1));
        for (var i = 0; i < 400 && !game.World.Children.OfType<SimEnemy>().Any(e => e.IsActive); i++) fake.Frame(ScenarioRun.FrameSeconds, game.Tick);
        Assert.That(game.World.DutyLevel, Is.EqualTo(level));
    }

    [OneTimeTearDown]
    public void Stop() => game.Dispose();

    private void Press(uint action)
    {
        foreach (var status in Player.ActiveStatuses.ToList()) status.Despawn();
        JobActions.ApplyEffects(Player, action, (ulong)Player.GameObjectId, new Random(1));
    }

    [TestCase(34683u, 3691, TestName = "Subtractive Palette: Monochrome Tones")]
    [TestCase(16472u, 3837, TestName = "Living Shadow: Scorn")]
    [TestCase(16480u, 3846, TestName = "Stardiver: Starcross Ready")]
    [TestCase(24393u, 3858, TestName = "Gluttony: Executioner")]
    [TestCase(16536u, 3881, TestName = "Temperance: Divine Grace")]
    [TestCase(16011u, 2700, TestName = "Devilment: Flourishing Starfall")]
    [TestCase(16013u, 2699, TestName = "Flourish: Fourfold Fan Dance")]
    [TestCase(16013u, 3868, TestName = "Flourish: Finishing Move Ready")]
    [TestCase(25801u, 3873, TestName = "Searing Light: Ruby's Glimmer")]
    [TestCase(25824u, 2853, TestName = "Topaz Rite: Titan's Favor")]
    [TestCase(16552u, 3893, TestName = "Divination: Divining")]
    [TestCase(16559u, 3895, TestName = "Neutral Sect: Suntouched")]
    public void AFollowUpWaitsForItsLevel(uint action, int status)
    {
        Press(action);
        Assert.That(Player.HasStatus((ushort)status), Is.EqualTo(level == 100));
    }

    // Their buttons fill a job gauge too, which needs the client.
    [TestCase(3840, TestName = "Bloodfest: Ready to Reign")]
    [TestCase(2593, TestName = "Enshroud: Enshrouded")]
    [TestCase(3857, TestName = "Enshroud: Oblatio")]
    [TestCase(2959, TestName = "Ikishoten: Ogi Namikiri Ready")]
    [TestCase(3855, TestName = "Ikishoten: Zanshin Ready")]
    public void AFollowUpBesideAGaugeWaitsForItsLevel(int status)
        => Assert.That(JobActions.IsAboveDutyLevel((ushort)status), Is.EqualTo(level == 80));

    [TestCase(34683u, 3674, TestName = "Subtractive Palette")]
    [TestCase(34685u, 3686, TestName = "Tempera Coat")]
    [TestCase(34674u, 3680, TestName = "Striking Muse: Hammer Time")]
    [TestCase(16013u, 1820, TestName = "Flourish: Threefold Fan Dance")]
    [TestCase(16536u, 1872, TestName = "Temperance")]
    public void WhatTheLevelHasStays(uint action, int status)
    {
        Press(action);
        Assert.That(Player.HasStatus((ushort)status), Is.True);
    }

    [Test]
    public void GluttonyGivesSoulReaverBelowExecutioner()
    {
        Press(24393);
        Assert.That(Player.HasStatus(2587), Is.EqualTo(level == 80));
    }

    // Level 100's reads the client's own level.
    [Test]
    public void StarryMuseMakesNoLandscapeAtLevel80()
    {
        if (level != 80) Assert.Pass();
        Press(34675);
        Assert.That(Player.HasStatus(3690), Is.True);
        Assert.That(Player.HasStatus(3688), Is.False);
    }

    [Test]
    public void TheCreatureAfterTheWings()
    {
        var after = PictomancerStateHandler.AfterWings(CreatureFlags.Pom, (byte)level);
        Assert.That(after, Is.EqualTo(level == 80 ? CreatureFlags.MooglePortait : CreatureFlags.Pom | CreatureFlags.Wings | CreatureFlags.MooglePortait));
    }
}
