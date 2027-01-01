using System.Numerics;
using AnoMech.Core.EnemyActions;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.SimObjects;
using AnoMech.Core.UserActions;
using AnoMech.Scenarios.Fru;
using AnoMech.Scenarios.Fru.P1Fatebreaker;
using static AnoMech.Core.EnemyActions.EnemyActionEffects;

namespace AnoMech.Tests;

// The Ping setting on a player nobody but the test moves, in the quiet seconds before the first cast
// of a real run.
public class PingTests
{
    private const float Frame = ScenarioRun.FrameSeconds;
    private const float RunSpeed = 6f;
    private const int HighPing = 300;

    // A circle on the ground, radius 6 by its sheet row.
    private const uint CircleActionId = FruConstants.ActionId.DarkEruption;
    private const float CircleRadius = 6f;

    private const uint LivingDead = 3638, ArmsLength = 7548;
    private const ushort LivingDeadStatus = 810, ArmsLengthStatus = 1209;

    private const uint KnockbackClientApplies = 1, KnockbackPushPacket = 94;

    private static readonly EnemyAction DeadlyCircle = Circle(Damage(Severity.Lethal));
    private static readonly EnemyAction Buster = Circle(Damage(Severity.TankBuster.MinMit(0.9f)));
    private static readonly EnemyAction DeadlyGaze = Circle(Gaze(lookAway: true));
    private static readonly EnemyAction ClientKnockback = Circle(Knockback(KnockbackClientApplies, ignoresKbi: false));
    private static readonly EnemyAction PacketKnockback = Circle(Knockback(KnockbackPushPacket, ignoresKbi: false));

    private static EnemyAction Circle(IEnemyActionEffect effect) => new(CircleActionId)
    {
        Cast = new() { CastSecondsOverride = 0f },
        Effects = [effect],
        Timing = new() { ImpactDelay = CastSpec.ActionEffectOffset },
    };

    private FakeGame fake = null!;
    private Game game = null!;
    private SimPlayer player = null!;
    private SimEnemy caster = null!;
    private Configuration config = null!;

    private FakeCharacter Body => fake.BattleCharas.Player;
    private Vector3 BodyLocal => game.World.Coordinates.ToLocal(Body.Position);

    // Where the sim last saw the client have the player: the game moves them after it.
    private Vector3 lastSeen;

    private void Start(int pingMs, SessionMode mode = SessionMode.Local)
    {
        fake = FakeGame.Install();
        DebugBotControl.Enabled = false;
        fake.UserActions.Enabled = true;
        Body.ClassJob = PartyPresets.Standard[(int)PartyRole.MainTank].ClassJob;
        config = new Configuration { Ping = PingSetting.Custom, CustomPingMs = pingMs, RealHealth = false };   // the borrowed action has a number of its own
        DalamudServices.Install(nameof(Plugin.Log), TraceLog.Create(() => 0f));
        DalamudServices.Install(nameof(Plugin.Config), config);
        game = new Game();
        DalamudServices.Install(nameof(Plugin.Game), game);
        var scenario = game.Catalog.Scenarios.Single(s => s.GetType() == typeof(FruP1FatebreakerScenario));
        game.ZoneIn(scenario.Phase.Zone, mode);
        game.StartScenario(new RunScenarioParams(scenario, new LocalPartyProvider { RoleOverride = PartyRole.MainTank }, 0, 0, 1));
        Tick();
        player = game.World.Party.Player!;
        caster = game.World.SpawnEnemy(new EnemySpawnConfig(BNpcBaseId: ScenarioSession.MarkHelperBNpcBase, Level: 1,
            EnemyList: EnemyListMode.Never, Visibility: SpawnVisibility.InvisibleHelper))!;
        Put(Vector3.Zero);
        Wait(0.1f);
    }

    [TearDown]
    public void TearDown() => game?.Dispose();

    private void Tick()
    {
        lastSeen = BodyLocal;
        fake.Frame(Frame, game.Tick);
    }

    private void Wait(float seconds)
    {
        for (var t = 0f; t < seconds - Frame / 2f; t += Frame) Tick();
    }

    // As the keyboard does: the client moves the character and the sim only finds out.
    private void Walk(Vector3 direction, float seconds)
    {
        for (var t = 0f; t < seconds - Frame / 2f; t += Frame)
        {
            Body.Position += direction * RunSpeed * Frame;
            Tick();
        }
    }

    private void Put(Vector3 position) => player.SetPosition(new Placement(position, 0f));

    private void Hit(EnemyAction action, Vector3 at)
    {
        game.World.Events.Add(0f, () => caster.Cast(action, at));
        Tick();
    }

    // Out of the circle's edge 0.1s before it goes off.
    [TestCase(0, false)]
    [TestCase(HighPing, true)]
    public void ALateDodgeOnlyPassesWithoutPing(int ping, bool dies)
    {
        Start(ping);
        var center = -Vector3.UnitX * (CircleRadius - 0.6f);
        Walk(Vector3.UnitX, 0.2f);
        Hit(DeadlyCircle, center);
        Wait(0.5f);
        Assert.That(player.Dead, Is.EqualTo(dies));
    }

    [Test]
    public void AnEarlyDodgePassesAtAnyPing()
    {
        Start(HighPing);
        Walk(Vector3.UnitX, 0.2f);
        Wait(0.5f);
        Hit(DeadlyCircle, -Vector3.UnitX * (CircleRadius - 0.6f));
        Wait(0.5f);
        Assert.That(player.Dead, Is.False);
    }

    // Turned away from it 0.1s before.
    [TestCase(0, false)]
    [TestCase(HighPing, true)]
    public void AGazeJudgesTheFacingTheServerHas(int ping, bool dies)
    {
        Start(ping);
        Body.Rotation = MathF.PI;
        Wait(0.1f);
        Hit(DeadlyGaze, Vector3.UnitZ * 3f);
        Wait(0.5f);
        Assert.That(player.Dead, Is.EqualTo(dies));
    }

    [TestCase(0, 0.05f, false)]
    [TestCase(HighPing, 0.05f, true)]
    [TestCase(HighPing, 0.2f, false)]
    public void AnInvulnerabilityHasToReachTheServerFirst(int ping, float pressedBefore, bool dies)
    {
        Start(ping);
        JobActions.ApplyEffects(player, LivingDead, 0, new Random(1));
        Wait(pressedBefore);
        Hit(Buster, Vector3.Zero);
        Wait(0.5f);
        Assert.That(player.Dead, Is.EqualTo(dies));
    }

    [Test]
    public void AStatusCountsAfterHalfTheTripAndShowsAfterAllOfIt()
    {
        Start(HighPing);
        JobActions.ApplyEffects(player, ArmsLength, 0, new Random(1));
        Assert.That(player.HasStatus(ArmsLengthStatus), Is.False);
        Wait(0.17f);
        Assert.That(player.HasStatus(ArmsLengthStatus));
        Assert.That(Shown(ArmsLengthStatus), Is.False);
        Wait(0.1f);
        Assert.That(Shown(ArmsLengthStatus), Is.False);
        Wait(0.08f);
        Assert.That(Shown(ArmsLengthStatus));
    }

    [Test]
    public void WithoutPingAStatusCountsAndShowsAtOnce()
    {
        Start(0);
        JobActions.ApplyEffects(player, ArmsLength, 0, new Random(1));
        Assert.That(player.HasStatus(ArmsLengthStatus));
        Tick();
        Assert.That(Shown(ArmsLengthStatus));
    }

    private bool Shown(ushort status) => Body.Statuses.Keys.Any(k => k.StatusId == status);

    [Test]
    public void APressStillUnderwayWhenItsPlayerDiesDoesNothing()
    {
        Start(HighPing);
        JobActions.ApplyEffects(player, LivingDead, 0, new Random(1));
        player.Die(SimCharacterDeathExtensions.Environment, "test");
        Wait(0.5f);
        Assert.That(player.HasStatus(LivingDeadStatus), Is.False);
    }

    [TestCase(0, false)]
    [TestCase(HighPing, true)]
    public void KnockbackImmunityPressedTooLateDoesNotHold(int ping, bool pushed)
    {
        Start(ping);
        Put(Vector3.UnitX * 2f);
        JobActions.ApplyEffects(player, ArmsLength, 0, new Random(1));
        Wait(0.05f);
        Hit(PacketKnockback, Vector3.Zero);
        Wait(1.5f);
        Assert.That(BodyLocal.Length(), pushed ? Is.GreaterThan(5f) : Is.LessThan(2.1f));
    }

    // Every forced move, with the player running up to it so there is something stale to leave behind.
    // `takes`: how long after it is ordered the client has it done.
    private static IEnumerable<TestCaseData> ForcedMoves()
    {
        yield return Move("Push", 0.6f, t => t.player.Push(0f, 10f, 0.5f));
        yield return Move("PushAwayFromAPoint", 0.6f, t => t.player.Push(new Vector3(-1f, 0f, -1f), 10f, 0.5f));
        yield return Move("DrawIn", 0.6f, t => t.player.Push(-MathF.PI / 2f, 3f, 0.5f));
        yield return Move("CarryAndRewind", 1f, t => t.player.CarryTo(new Vector3(-8f, 0f, -8f)));
        yield return Move("IceSlide", 1.1f, t => t.player.IceSlideTo(new Vector3(-8f, 0f, 8f), 1.05f));
        yield return Move("Teleport", 0f, t => t.player.TeleportTo(new Placement(new Vector3(-8f, 0f, 0f), 1f)));
        yield return Move("SetPosition", 0f, t => t.player.SetPosition(new Vector3(-8f, 0f, 0f)));

        static TestCaseData Move(string name, float takes, Action<PingTests> order) => new TestCaseData(order, takes).SetArgDisplayNames(name);
    }

    [TestCaseSource(nameof(ForcedMoves))]
    public void AForcedMoveLeavesNoStalePosition(object order, float takes)
    {
        Start(HighPing);
        Walk(Vector3.UnitX, 0.5f);
        Assert.That(Vector3.Distance(player.Position, BodyLocal), Is.GreaterThan(1f), "nothing stale to begin with");
        ((Action<PingTests>)order)(this);
        var from = lastSeen = BodyLocal;
        for (var t = 0f; t < takes + 1f; t += Frame)
        {
            Assert.That(Vector3.Distance(player.Position, lastSeen), Is.LessThan(0.02f), $"{t:F2}s in");
            Assert.That(player.Rotation, Is.EqualTo(Body.Rotation).Within(1e-4f));
            Tick();
        }
        if (takes > 0f) Assert.That(Vector3.Distance(from, BodyLocal), Is.GreaterThan(1f), "the client never moved");
    }

    // Walked right after: the lag comes back from where the move ended, never from before it.
    [TestCaseSource(nameof(ForcedMoves))]
    public void WalkingOnAfterAForcedMoveLagsBehindItsEnd(object order, float takes)
    {
        Start(HighPing);
        Walk(Vector3.UnitX, 0.5f);
        ((Action<PingTests>)order)(this);
        Wait(takes + 0.1f);
        var end = BodyLocal;
        Walk(Vector3.UnitZ, 0.2f);
        Assert.That(Vector3.Distance(player.Position, end), Is.LessThan(0.02f));
        Wait(HighPing / 1000f + PlayerLink.ReportInterval + 0.05f);
        Assert.That(Vector3.Distance(player.Position, BodyLocal), Is.LessThan(0.001f));
    }

    // The client slides itself off the ActionEffect; the server's copy has caught up by the end.
    [TestCase(false)]
    [TestCase(true)]
    public void AKnockbackLeavesNoStalePosition(bool pushPacket)
    {
        Start(HighPing);
        Walk(Vector3.UnitX, 0.5f);
        Hit(pushPacket ? PacketKnockback : ClientKnockback, Vector3.Zero);
        Wait(CastSpec.ActionEffectOffset + 0.05f);
        for (var t = 0f; t < 1.5f; t += Frame)
        {
            Assert.That(Vector3.Distance(player.Position, lastSeen), Is.LessThan(0.2f), $"{t:F2}s in");
            Tick();
        }
        Assert.That(BodyLocal.Length(), Is.GreaterThan(5f), "the client never moved");
        Assert.That(player.Position, Is.EqualTo(BodyLocal));
    }

    [Test]
    public void AForcedFollowLagsLikeAWalkAndEndsWhereThePlayerStands()
    {
        Start(HighPing);
        var target = game.World.Party.Get(PartyRole.OffTank)!;
        target.SetPosition(new Vector3(0f, 0f, 12f));
        player.ForceFollow(target);
        Wait(1f);
        var longest = (HighPing / 1000f + PlayerLink.ReportInterval + 2 * Frame) * RunSpeed;
        Assert.That(Vector3.Distance(player.Position, BodyLocal), Is.InRange(1f, longest));
        player.ForceFollow(null);
        Wait(0.5f);
        Assert.That(player.Position, Is.EqualTo(BodyLocal));
    }

    [Test]
    public void CaughtFallingThePlayerIsKnownAtTheCentre()
    {
        Start(HighPing);
        game.GodMode = true;
        Walk(Vector3.UnitX, 0.5f);
        Body.Position -= Vector3.UnitY * 10f;
        Tick();
        Assert.That(BodyLocal, Is.EqualTo(Vector3.Zero));
        for (var i = 0; i < 60; i++)
        {
            Assert.That(player.Position, Is.EqualTo(Vector3.Zero));
            Tick();
        }
    }

    [Test]
    public void TheArenaWallStaysWhereThePlayerSeesIt()
    {
        Start(Configuration.MaxPingMs);
        Body.Position += Vector3.UnitX * 30f;
        Tick();
        Assert.That(player.Dead);
    }

    [Test]
    public void ARestartStartsWithNothingStale()
    {
        Start(HighPing);
        Walk(Vector3.UnitX, 0.5f);
        game.Reset();
        Tick();
        Assert.That(player.Position, Is.EqualTo(BodyLocal));
    }

    [Test]
    public void SwitchedOffMidRunItIsGoneTheNextFrame()
    {
        Start(HighPing);
        config.Ping = PingSetting.Off;
        Walk(Vector3.UnitX, 0.2f);
        Assert.That(player.Position, Is.EqualTo(BodyLocal));
    }

    [Test]
    public void AHostsOwnPlayerHasNoSimulatedPing()
    {
        Start(HighPing, SessionMode.Host);
        Walk(Vector3.UnitX, 0.5f);
        Assert.That(player.Link.Ping, Is.EqualTo(0f));
        Assert.That(player.Position, Is.EqualTo(BodyLocal));
    }

    [Test]
    public void TheSettingIsOffUntilPicked()
    {
        var untouched = new Configuration();
        Assert.That(untouched.Ping, Is.EqualTo(PingSetting.Off));
        Assert.That(untouched.PingSeconds, Is.EqualTo(0f));
        Assert.That(new Configuration { Ping = PingSetting.Typical }.PingSeconds, Is.EqualTo(0.08f));
        Assert.That(new Configuration { Ping = PingSetting.Custom, CustomPingMs = 9999 }.PingSeconds, Is.EqualTo(0.4f));
        Assert.That(new Configuration { Ping = PingSetting.Custom, CustomPingMs = -5 }.PingSeconds, Is.EqualTo(0f));
    }
}
