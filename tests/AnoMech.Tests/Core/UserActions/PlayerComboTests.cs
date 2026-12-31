using AnoMech.Core.Game;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.SimObjects;
using AnoMech.Core.UserActions;
using AnoMech.Scenarios.Fru.P1Fatebreaker;
using FFXIVClientStructs.FFXIV.Client.Game;

namespace AnoMech.Tests;

// The player's linear combo as the sim reads it: the sheet's ActionCombo chain, the DRG forms the
// sheet leaves out (Raiden Thrust, Draconian Fury, Wheeling Thrust) and the combo-gated job
// effects (Drakesbane's and Coerthan Torment's Draconian Fire, Spiral Blow's and Sonic Thrust's
// Power Surge). Headless there is no client holding the combo, so the test's ActionManager stands
// in for it and each press puts there what the 0x1B marker would.
public unsafe class PlayerComboTests
{
    private const float Frame = ScenarioRun.FrameSeconds;

    private const uint TrueThrust = 75, VorpalThrust = 78, Disembowel = 87, ChaosThrust = 88, DoomSpike = 86;
    private const uint SonicThrust = 7397, CoerthanTorment = 16477;
    private const uint FangAndClaw = 3554, WheelingThrust = 3556, Drakesbane = 36952;
    private const uint RaidenThrust = 16479, DraconianFury = 25770, LanceBarrage = 36954, SpiralBlow = 36955, HeavensThrust = 25771, ChaoticSpring = 25772;
    private const ushort PowerSurge = 2720, DraconianFire = 1863;

    private FakeGame fake = null!;
    private Game game = null!;
    private ActionManager* combo;

    private SimPlayer Player => game.World.Party.Player!;

    [SetUp]
    public void Start()
    {
        fake = FakeGame.Install();
        fake.UserActions.Enabled = true;
        fake.BattleCharas.Player.ClassJob = 22;
        DalamudServices.Install(nameof(Plugin.Log), TraceLog.Create(() => 0f));
        DalamudServices.Install(nameof(Plugin.Config), new Configuration { Ping = PingSetting.Off });
        game = new Game();
        DalamudServices.Install(nameof(Plugin.Game), game);
        game.GodMode = true;
        var scenario = game.Catalog.Scenarios.Single(s => s.GetType() == typeof(FruP1FatebreakerScenario));
        game.ZoneIn(scenario.Phase.Zone, SessionMode.Local);
        game.StartScenario(new RunScenarioParams(scenario, new LocalPartyProvider { RoleOverride = PartyRole.MeleeDpsA }, null, 0, 1));
        for (var i = 0; i < 400 && !game.World.Children.OfType<SimEnemy>().Any(e => e.IsActive); i++) fake.Frame(Frame, game.Tick);
        combo = (ActionManager*)System.Runtime.InteropServices.NativeMemory.AllocZeroed((nuint)sizeof(ActionManager));
        PlayerCombo.Swap(combo);
    }

    [TearDown]
    public void Stop()
    {
        PlayerCombo.Swap(null);
        if (combo != null) System.Runtime.InteropServices.NativeMemory.Free(combo);
        combo = null;
        PlayerCombo.Meikyo = 0;
        game.Dispose();
    }

    // One press as UserActions dispatches it: the action's combo-gated effects first (they read the
    // PRE-advance combo), then the press lands and the 0x1B marker the client plays advances the
    // combo past `action`.
    private void Press(uint action)
    {
        JobActions.ClearStatuses(Player, action);
        JobActions.ApplyEffects(Player, action, (ulong)Player.GameObjectId, new Random(1));
        combo->Combo.Action = action;
        combo->Combo.Timer = 10f;
    }

    private static bool Continuation(uint action) => PlayerCombo.RoleOf(action) == ComboRole.Continuation;

    // -- Drakesbane: both melee branches grant Draconian Fire --

    [Test]
    public void FangAndClawThenDrakesbaneGrantsDraconianFire()
    {
        Press(FangAndClaw);
        Assert.That(Continuation(Drakesbane), Is.True);
        Press(Drakesbane);
        Assert.That(Player.HasStatus(DraconianFire), Is.True);
    }

    [Test]
    public void WheelingThrustThenDrakesbaneGrantsDraconianFire()
    {
        Press(WheelingThrust);
        Assert.That(Continuation(Drakesbane), Is.True, "Drakesbane continues Wheeling Thrust as it does Fang and Claw");
        Press(Drakesbane);
        Assert.That(Player.HasStatus(DraconianFire), Is.True);
    }

    [Test]
    public void DrakesbaneOutOfComboGrantsNoDraconianFire()
    {
        combo->Combo.Timer = 0f;
        Press(Drakesbane);
        Assert.That(Player.HasStatus(DraconianFire), Is.False);
    }

    // -- Raiden Thrust: Lance Barrage and Spiral Blow follow it as they do True Thrust --

    [Test]
    public void RaidenThrustIsAComboStarter() => Assert.That(PlayerCombo.RoleOf(RaidenThrust), Is.EqualTo(ComboRole.Starter));

    [Test]
    public void RaidenThrustThenSpiralBlowIsContinuationAndSpiralBlowGrantsPowerSurge()
    {
        Press(RaidenThrust);
        Assert.That(Continuation(SpiralBlow), Is.True, "Spiral Blow follows Raiden Thrust as it does True Thrust");
        Press(SpiralBlow);
        Assert.That(Player.HasStatus(PowerSurge), Is.True, "Spiral Blow grants Power Surge as the combo bonus");
        Assert.That(Continuation(ChaoticSpring), Is.True, "Chaotic Spring follows Spiral Blow as it does Disembowel");
    }

    [Test]
    public void RaidenThrustThenLanceBarrageThenHeavensThrustIsContinuation()
    {
        Press(RaidenThrust);
        Assert.That(Continuation(LanceBarrage), Is.True, "Lance Barrage follows Raiden Thrust as it does True Thrust");
        Press(LanceBarrage);
        Assert.That(Continuation(HeavensThrust), Is.True, "Heavens' Thrust follows Lance Barrage as it does Vorpal Thrust");
    }

    [Test]
    public void TrueThrustThenSpiralBlowThenChaoticSpringIsContinuation()
    {
        Press(TrueThrust);
        Assert.That(Continuation(SpiralBlow), Is.True);
        Press(SpiralBlow);
        Assert.That(Player.HasStatus(PowerSurge), Is.True);
        Assert.That(Continuation(ChaoticSpring), Is.True);
    }

    [Test]
    public void SpiralBlowOutOfComboGrantsNoPowerSurge()
    {
        combo->Combo.Timer = 0f;
        Press(SpiralBlow);
        Assert.That(Player.HasStatus(PowerSurge), Is.False);
    }

    // -- Draconian Fury: Sonic Thrust and Coerthan Torment follow it as they do Doom Spike --

    [Test]
    public void DraconianFuryIsAComboStarter() => Assert.That(PlayerCombo.RoleOf(DraconianFury), Is.EqualTo(ComboRole.Starter));

    [Test]
    public void DraconianFuryThenSonicThrustThenCoerthanTormentIsContinuationAndGrantsDraconianFire()
    {
        Press(DraconianFury);
        Assert.That(Continuation(SonicThrust), Is.True, "Sonic Thrust follows Draconian Fury");
        Press(SonicThrust);
        Assert.That(Continuation(CoerthanTorment), Is.True, "Coerthan Torment follows Sonic Thrust");
        Press(CoerthanTorment);
        Assert.That(Player.HasStatus(DraconianFire), Is.True, "Coerthan Torment grants Draconian Fire as the combo bonus");
    }

    [Test]
    public void DoomSpikeThenSonicThrustThenCoerthanTormentIsContinuation()
    {
        Press(DoomSpike);
        Assert.That(Continuation(SonicThrust), Is.True);
        Press(SonicThrust);
        Assert.That(Continuation(CoerthanTorment), Is.True);
    }

    // -- the base chains and the other jobs' forms still work --

    [Test]
    public void TrueThrustThenVorpalThrustThenHeavensThrustIsContinuation()
    {
        Press(TrueThrust);
        Assert.That(Continuation(VorpalThrust), Is.True);
        Press(VorpalThrust);
        Assert.That(Continuation(HeavensThrust), Is.True);
    }

    [Test]
    public void TrueThrustThenLanceBarrageThenHeavensThrustIsContinuation()
    {
        Press(TrueThrust);
        Assert.That(Continuation(LanceBarrage), Is.True);
        Press(LanceBarrage);
        Assert.That(Continuation(HeavensThrust), Is.True);
    }

    [Test]
    public void ChaosThrustChainAcceptsWheelingThrustAndDrakesbane()
    {
        Press(Disembowel);
        Assert.That(Continuation(ChaoticSpring), Is.True);
        Press(ChaoticSpring);
        Assert.That(Continuation(WheelingThrust), Is.True);
        Press(WheelingThrust);
        Assert.That(Continuation(Drakesbane), Is.True);
    }

    [Test]
    public void VerholyThenScorchIsContinuation()
    {
        // Verholy (7526) stands for Verflare (7525), whose marker opens Scorch (16530).
        combo->Combo.Action = 7526;
        combo->Combo.Timer = 10f;
        Assert.That(Continuation(16530), Is.True, "Scorch follows Verholy as it does Verflare");
    }

    [Test]
    public void ReavingFangsThenSteelFangsFollowUpIsContinuation()
    {
        // Reaving Fangs (34607) stands for Steel Fangs (34606): the next step uses the Steel Fangs id.
        combo->Combo.Action = 34607;
        combo->Combo.Timer = 10f;
        Assert.That(Continuation(34608), Is.True, "Steel Fangs' follow-up continues Reaving Fangs");
    }

    [Test]
    public void UnrelatedActionIsNotAContinuation()
    {
        combo->Combo.Action = RaidenThrust;
        combo->Combo.Timer = 10f;
        Assert.That(Continuation(FangAndClaw), Is.False);
    }

    [Test]
    public void ACombosTimerExpiringEndsContinuations()
    {
        combo->Combo.Action = WheelingThrust;
        combo->Combo.Timer = 0f;
        Assert.That(Continuation(Drakesbane), Is.False);
    }

    // -- Red Mage's enchanted melee, by the ids in the server's combo marker --

    [TestCase(7527u, 7528u, 7504u)]
    [TestCase(45960u, 45961u, 7504u)]
    [TestCase(7528u, 7529u, 7512u)]
    [TestCase(45961u, 45962u, 7512u)]
    public void EnchantedMeleeIsNamedAsThePlainOneAndStillLeadsOn(uint pressed, uint next, uint named)
    {
        Assert.That(PlayerCombo.MarkerOf(pressed), Is.EqualTo(named));
        combo->Combo.Action = PlayerCombo.MarkerOf(pressed);
        combo->Combo.Timer = 10f;
        Assert.That(Continuation(next), Is.True);
    }

    [TestCase(7529u)]
    [TestCase(45962u)]
    [TestCase(RaidenThrust)]
    [TestCase(7526u)]
    public void OthersAreNamedAsThemselves(uint action) => Assert.That(PlayerCombo.MarkerOf(action), Is.EqualTo(action));
}
