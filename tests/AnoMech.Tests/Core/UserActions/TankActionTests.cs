using System.Numerics;
using AnoMech.Core.EnemyActions;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.SimObjects;
using AnoMech.Core.UserActions;
using AnoMech.Scenarios.Fru.P1Fatebreaker;
using FFXIVClientStructs.FFXIV.Client.Game;

namespace AnoMech.Tests;

// Tank stances and Passage of Arms, on a player nobody but the test moves.
public class TankActionTests
{
    private const float Frame = ScenarioRun.FrameSeconds;
    private const ushort IronWill = 79;
    private const uint HolySheltron = 25746;

    private FakeGame fake = null!;
    private Game game = null!;
    private HeldActionHandler passage = null!;

    private SimPlayer Player => game.World.Party.Player!;
    private FakeLocalPlayerInput Input => (FakeLocalPlayerInput)Natives.PlayerInput;
    private bool ClientShows(ushort status) => fake.BattleCharas.Player.StatusSlots.Any(s => s.StatusId == status);

    private void Start(int pingMs = 0, byte classJob = 19, ushort? stance = null)
    {
        fake = FakeGame.Install();
        DebugBotControl.Enabled = false;
        fake.UserActions.Enabled = true;
        fake.BattleCharas.Player.ClassJob = classJob;
        if (stance is { } held) fake.BattleCharas.Player.StatusSlots[4] = new StatusSlot(held, 0, 0f, fake.BattleCharas.Player.EntityId);
        DalamudServices.Install(nameof(Plugin.Log), TraceLog.Create(() => 0f));
        DalamudServices.Install(nameof(Plugin.Config), new Configuration { Ping = pingMs > 0 ? PingSetting.Custom : PingSetting.Off, CustomPingMs = pingMs });
        game = new Game();
        DalamudServices.Install(nameof(Plugin.Game), game);
        game.GodMode = true;
        passage = new HeldActionHandler();
        game.ZoneIn(Scenario.Phase.Zone, SessionMode.Local);
        Run();
        Player.SetPosition(new Placement(Vector3.Zero, 0f));
        Wait(0.6f);
    }

    private AnoMech.Scenarios.IScenario Scenario => game.Catalog.Scenarios.Single(s => s.GetType() == typeof(FruP1FatebreakerScenario));

    private void Run()
    {
        game.StartScenario(new RunScenarioParams(Scenario, new LocalPartyProvider { RoleOverride = PartyRole.OffTank }, null, 0, 1));
        Wait(0.1f);
    }

    [TearDown]
    public void TearDown() => game?.Dispose();

    private void Wait(float seconds)
    {
        for (var t = 0f; t < seconds - Frame / 2f; t += Frame)
        {
            fake.Frame(Frame, game.Tick);
            passage.OnTick(Frame);
        }
    }

    private void Press(uint action)
    {
        JobActions.ApplyEffects(Player, action, (ulong)Player.GameObjectId, new Random(1));
        passage.OnAction(ActionType.Action, action);
    }

    // -- stances --

    [TestCase(28u, 32065u, (ushort)79, (byte)19)]
    [TestCase(48u, 32066u, (ushort)91, (byte)21)]
    [TestCase(3629u, 32067u, (ushort)743, (byte)32)]
    [TestCase(16142u, 32068u, (ushort)1833, (byte)37)]
    public void AStanceStaysUntilReleased(uint action, uint release, ushort status, byte job)
    {
        Assert.Multiple(() =>
        {
            foreach (var ping in new[] { 0, 80 })
            {
                Start(ping, job);
                Assert.That(ClientShows(status), Is.False);
                Press(action);
                Wait(30f);
                Assert.That(ClientShows(status), Is.True, "taken up");
                Press(release);
                Wait(0.5f);
                Assert.That(ClientShows(status), Is.False, "released");
                Press(action);
                Wait(0.5f);
                Press(action);
                Wait(0.5f);
                Assert.That(ClientShows(status), Is.False, "ended upon reuse");
                game.Dispose();
            }
        });
    }

    [Test]
    public void TheStanceWorksWithTheActionModuleOff()
    {
        Start();
        fake.UserActions.Enabled = false;
        Press(28);
        Wait(0.1f);
        Assert.That(ClientShows(IronWill));
    }

    [Test]
    public void AStanceOutlivesARestartAndADeath()
    {
        Start();
        Press(28);
        Wait(0.1f);
        Run();
        Assert.That(ClientShows(IronWill), "restarted");
        game.GodMode = false;
        Player.Die(SimCharacterDeathExtensions.Environment, "test");
        Wait(0.1f);
        Run();
        Assert.That(ClientShows(IronWill), "restarted after a death");
        Press(32065);
        Run();
        Assert.That(ClientShows(IronWill), Is.False, "released, then restarted");
    }

    [Test]
    public void TheStanceHeldOnEnteringIsThereAndCanBeReleased()
    {
        Start(stance: IronWill);
        Assert.That(ClientShows(IronWill));
        Press(32065);
        Wait(0.1f);
        Assert.That(ClientShows(IronWill), Is.False);
    }

    // The client only takes a stance for the player's own by its source.
    [Test]
    public void TheStanceHeldOnEnteringStaysThePlayersOwn()
    {
        uint Source() => fake.BattleCharas.Player.StatusSlots.Single(s => s.StatusId == IronWill).SourceEntityId;
        var own = fake.BattleCharas.Player.EntityId;
        Start(stance: IronWill);
        Press(HolySheltron);
        Wait(0.5f);
        Assert.That(Source(), Is.EqualTo(own), "once the list goes out again");
        Player.Die(SimCharacterDeathExtensions.Environment, "test");
        Wait(0.1f);
        Run();
        Wait(0.1f);
        Assert.That(Source(), Is.EqualTo(own), "restarted after a death");
        game.LeaveNow();
        Assert.That(Source(), Is.EqualTo(own), "back outside");
    }

    [TestCase(true)]
    [TestCase(false)]
    public void LeavingShowsTheStanceHeldOutside(bool heldOutside)
    {
        Start(stance: heldOutside ? IronWill : null);
        Press(28);
        Wait(0.1f);
        Assert.That(ClientShows(IronWill), Is.EqualTo(!heldOutside));
        game.LeaveNow();
        Assert.That(ClientShows(IronWill), Is.EqualTo(heldOutside));
    }

    // -- Passage of Arms --

    private bool Holding => Player.HasStatus(JobActions.PassageOfArmsStatus);

    [TestCase(0)]
    [TestCase(200)]
    public void TheClientIsToldTheWingsAreThePlayersOwn(int pingMs)
    {
        Start(pingMs);
        Press(JobActions.PassageOfArms);
        Wait(1f);
        var shown = fake.BattleCharas.Player.StatusSlots.Single(s => s.StatusId == JobActions.PassageOfArmsStatus);
        Assert.That(shown.SourceEntityId, Is.EqualTo(fake.BattleCharas.Player.EntityId));
    }

    [TestCase(0)]
    [TestCase(80)]
    public void PassageOfArmsLastsWhileThePlayerStandsStill(int ping)
    {
        Start(ping);
        Press(JobActions.PassageOfArms);
        Wait(18f);
        Assert.That(Holding);
        Assert.That(ClientShows(JobActions.PassageOfArmsStatus));
        Assert.That(fake.BattleCharas.Player.StatusSlots.Single(s => s.StatusId == JobActions.PassageOfArmsStatus).Param, Is.EqualTo(0x1444));
        Wait(1f);
        Assert.That(Holding, Is.False);
    }

    [Test]
    public void MovingEndsIt()
    {
        Start();
        Press(JobActions.PassageOfArms);
        Wait(2f);
        Input.MovementInputActive = true;
        Wait(0.1f);
        Assert.That(Holding, Is.False);
        Assert.That(ClientShows(JobActions.PassageOfArmsStatus), Is.False);
    }

    [Test]
    public void TurningEndsIt()
    {
        Start();
        Press(JobActions.PassageOfArms);
        Wait(2f);
        Player.SetRotation(0.5f);
        Wait(0.1f);
        Assert.That(Holding, Is.False);
    }

    [Test]
    public void TheWingsComeUpOnceThePlayerHasTurned()
    {
        Start();
        Press(JobActions.PassageOfArms);
        Wait(0.5f);
        Assert.That(Holding, Is.False);
        Player.SetRotation(1.4f);
        Wait(3f);
        Assert.That(Holding);
        Player.SetRotation(0f);
        Wait(0.1f);
        Assert.That(Holding, Is.False);
    }

    [Test]
    public void AnotherActionEndsIt()
    {
        Start();
        Press(JobActions.PassageOfArms);
        Wait(2f);
        Assert.That(Holding);
        Press(HolySheltron);
        Assert.That(Holding, Is.False);
    }

    // The sim hears of the stop, and of the press, half a round trip late.
    [Test]
    public void PressedRightAfterAStepItHolds()
    {
        Start(300);
        for (var i = 0; i < 30; i++)
        {
            fake.BattleCharas.Player.Position += Vector3.UnitX * 6f * Frame;
            Wait(Frame);
        }
        Press(JobActions.PassageOfArms);
        Wait(5f);
        Assert.That(Holding);
    }

    [Test]
    public void TheClientEngagingAutoAttacksDoesntEndIt()
    {
        Start();
        Press(JobActions.PassageOfArms);
        Wait(1f);
        passage.OnAction(ActionType.GeneralAction, 1);
        Assert.That(Holding);
    }

    [Test]
    public void ItCoversThePartyBehindAndNotInFront()
    {
        Start();
        game.World.HealerBot.Mitigates = false;
        SimCharacter Member(PartyRole role) => game.World.Party.Get(role)!;
        Member(PartyRole.RegenHealer).SetPosition(new Vector3(0f, 0f, -5f));
        Member(PartyRole.ShieldHealer).SetPosition(new Vector3(0f, 0f, 5f));
        Member(PartyRole.CasterDps).SetPosition(new Vector3(0f, 0f, -10f));
        Press(JobActions.PassageOfArms);
        Wait(10f);
        var hit = new DamageType(5, 7);
        float Reduced(SimCharacter who) => Mitigation.Effective(who.ActiveStatusSnapshot.Select(s => s.StatusId), hit);
        Assert.Multiple(() =>
        {
            Assert.That(Reduced(Member(PartyRole.RegenHealer)), Is.EqualTo(0.15f).Within(1e-5f), "behind");
            Assert.That(Reduced(Member(PartyRole.ShieldHealer)), Is.Zero, "in front");
            Assert.That(Reduced(Member(PartyRole.CasterDps)), Is.Zero, "too far");
            Assert.That(Reduced(Player), Is.EqualTo(0.20f).Within(1e-5f), "the paladin");
        });
        Input.MovementInputActive = true;
        Wait(5.1f);
        Assert.That(Member(PartyRole.RegenHealer).HasStatus(HeldActionHandler.ArmsUp), Is.False);
    }

    [Test]
    public void TwoGuaranteedBlocksAreOneBlock()
        => Assert.That(Mitigation.Effective([77, JobActions.PassageOfArmsStatus], new DamageType(1, 7)), Is.EqualTo(0.20f).Within(1e-5f));
}
