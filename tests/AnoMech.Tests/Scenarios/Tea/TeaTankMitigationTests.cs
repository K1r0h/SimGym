using AnoMech.Core.EnemyActions;
using AnoMech.Core.Game.Party;
using AnoMech.Core.SimObjects;
using AnoMech.Core.UserActions;
using AnoMech.Scenarios.Tea.P1LivingLiquid;
using AnoMech.Scenarios.Tea.P3AlexanderPrime;
using static AnoMech.Core.Game.Party.PartyRole;
using static AnoMech.Scenarios.Tea.TeaConstants;

namespace AnoMech.Tests;

// The hits that ask a human tank for mitigation, and those that real tanks live through without. The numbers behind
// the thresholds are in TeaActions; what real HP does is TeaHealthTests'.
public class TeaTankMitigationTests
{
    private const uint HallowedGround = 30, Rampart = 7531, Sentinel = 17, Sheltron = 3542, DivineVeil = 3540;
    private static readonly int[] Pings = [0, 80];
    private const float Lead = 2f;

    private static ScenarioRun Play(Type scenario, PartyRole tank, float hitAt, uint[] pressed, int pingMs, float lasts = 0f)
        => ScenarioRun.Execute(scenario, 0, 3, new ScenarioRunOptions
        {
            PlayerRole = tank,
            UserActionsEnabled = true,
            WriteArtifactsOnFailure = false,
            StopAt = hitAt + lasts + 1.5f,
            Configure = c => { c.Ping = pingMs > 0 ? PingSetting.Custom : PingSetting.Off; c.CustomPingMs = pingMs; c.RealHealth = false; },
            Takeovers = [new Takeover(hitAt - 0.3f, null)],
            Probe = p =>
            {
                for (var i = 0; i < pressed.Length; i++)
                    if (p.Crossed(hitAt - Lead + 0.1f * i)) JobActions.ApplyEffects(p.Member(tank)!, pressed[i], (ulong)p.Member(tank)!.GameObjectId, new Random(1));
            },
        });

    private static void Judge(bool lives, PartyRole tank, uint actionId, Func<int, ScenarioRun> play)
    {
        Assert.Multiple(() =>
        {
            foreach (var pingMs in Pings)
            {
                var run = play(pingMs);
                Assert.That(run.Failure, Is.Null);
                Assert.That(run.Deaths.Where(d => d.Role == tank).Select(d => d.ActionId), lives ? Is.Empty : Is.EqualTo(new uint?[] { actionId }), () => $"ping {pingMs}: {run}");
            }
        });
    }

    // -- P1 --

    private const float FirstSwing = 10.15f, BothSwipes = 36.61f, ThirdSwing = 55.61f, ThirdStrike = 55.85f;

    // One swipe is 55% of a tank's HP, and the auto-attacks around it make up the rest.
    [TestCase(false)]
    [TestCase(true, Rampart)]
    [TestCase(true, Sheltron)]
    [TestCase(true, HallowedGround)]
    public void OneSwipeWantsAnyButton(bool lives, params uint[] pressed)
    {
        foreach (var at in new[] { FirstSwing, ThirdSwing })
            Judge(lives, MainTank, ActionId.FluidSwing, ping => Play(typeof(TeaP1LivingLiquidScenario), MainTank, at, pressed, ping));
        Judge(lives, OffTank, ActionId.FluidStrike, ping => Play(typeof(TeaP1LivingLiquidScenario), OffTank, ThirdStrike, pressed, ping));
    }

    // MT provokes Liquid Hand for the second pair of them and holds both.
    [TestCase(false)]
    [TestCase(true, Rampart)]
    [TestCase(true, Sentinel)]
    [TestCase(true, Sheltron)]
    [TestCase(true, HallowedGround)]
    public void BothSwipesOnOneTank(bool lives, params uint[] pressed)
        => Judge(lives, MainTank, ActionId.FluidSwing, ping => Play(typeof(TeaP1LivingLiquidScenario), MainTank, BothSwipes, pressed, ping));

    // -- P3 --

    private const float FirstChastening = 12.21f, SecondChastening = 101.67f;

    private static PartyRole ChastenedAt(float at) => at == FirstChastening ? OffTank : MainTank;

    [TestCase(false)]
    [TestCase(false, Rampart)]
    [TestCase(false, DivineVeil)]
    [TestCase(true, Sentinel)]
    [TestCase(true, Rampart, Sheltron)]
    [TestCase(true, HallowedGround)]
    public void ChasteningHeat(bool lives, params uint[] pressed)
    {
        foreach (var at in new[] { FirstChastening, SecondChastening })
            Judge(lives, ChastenedAt(at), ActionId.ChasteningHeat, ping => Play(typeof(TeaP3AlexanderPrimeScenario), ChastenedAt(at), at, pressed, ping));
    }

    // Each tank's long cooldown alone, or Rampart with the short one, as the buttons are at level 80.
    [TestCase(74)]          // Sentinel
    [TestCase(1191, 728)]   // Rampart, Sheltron
    [TestCase(89)]          // Vengeance
    [TestCase(1191, 735)]   // Rampart, Raw Intuition
    [TestCase(747)]         // Shadow Wall
    [TestCase(1191, 746)]   // Rampart, Dark Mind
    [TestCase(1834)]        // Nebula
    [TestCase(1191, 1840)]  // Rampart, Heart of Stone
    public void EveryTankHasEnoughForChasteningHeat(params int[] statuses)
        => Assert.That(Mitigation.Effective(statuses.Select(s => (ushort)s), new DamageType(5, 0)), Is.GreaterThanOrEqualTo(0.25f));

    private static readonly Dictionary<uint, float> Recast = new() { [HallowedGround] = 420f, [Rampart] = 90f, [Sentinel] = 120f, [Sheltron] = 5f };

    // The strat has OT take the first Chastening Heat with its Divine Spears and MT the second. The spears, on Chastening
    // Heat's vulnerability, take the invulnerability.
    private static readonly (float At, uint Action)[] OffTankPlan = [(9.9f, Sentinel), (14.5f, HallowedGround)];
    private static readonly (float At, uint Action)[] MainTankPlan = [(99.4f, Rampart), (99.6f, Sheltron), (104f, HallowedGround)];

    private static readonly float[] HitsAt = [FirstChastening, 15.37f, 17.46f, 19.56f, SecondChastening, 106.83f, 108.93f, 111.03f];

    private static ScenarioRun Phase(PartyRole tank, (float At, uint Action)[] plan)
        => ScenarioRun.Execute(typeof(TeaP3AlexanderPrimeScenario), 0, 1, new ScenarioRunOptions
        {
            PlayerRole = tank,
            UserActionsEnabled = true,
            WriteArtifactsOnFailure = false,
            StopAt = 113f,
            Configure = c => c.RealHealth = false,
            Probe = p =>
            {
                foreach (var press in plan)
                    if (p.Crossed(press.At)) JobActions.ApplyEffects(p.Member(tank)!, press.Action, 0, new Random(1));
                // The player counts as a human while the hits are decided, and follows the strat the rest of the time.
                DebugBotControl.Enabled = !HitsAt.Any(at => MathF.Abs(p.Time - at) < 0.15f);
            },
        });

    [TestCase(OffTank)]
    [TestCase(MainTank)]
    public void APaladinsCooldownsCoverAlexanderPrime(PartyRole tank)
    {
        var plan = tank == OffTank ? OffTankPlan : MainTankPlan;
        foreach (var group in plan.GroupBy(press => press.Action))
        foreach (var (first, second) in group.Zip(group.Skip(1)))
            Assert.That(second.At - first.At, Is.GreaterThanOrEqualTo(Recast[group.Key]), $"action {group.Key} at {second.At}");
        var run = Phase(tank, plan);
        Assert.That(run.Passed, Is.True, run.ToString);
        Assert.That(Phase(tank, []).Deaths[0].ActionId, Is.EqualTo(ActionId.ChasteningHeat), "and without them");
    }

    // -- A tank's own turn, on the buttons it has at level 80 --

    private const uint Vengeance = 44, RawIntuition = 3551, Holmgang = 43, ShadowWall = 3636, DarkMind = 3634, LivingDead = 3638,
        Nebula = 16148, HeartOfStone = 16161, Superbolide = 16152;
    private const float LastSpear = 9.36f, Lands = 0.8f;

    private static ScenarioRun Turn(float chastening, int pingMs, Action<ScenarioProbe, SimCharacter>? watch, params (float At, uint Action)[] presses)
    {
        var tank = ChastenedAt(chastening);
        return ScenarioRun.Execute(typeof(TeaP3AlexanderPrimeScenario), 0, 3, new ScenarioRunOptions
        {
            PlayerRole = tank,
            UserActionsEnabled = true,
            WriteArtifactsOnFailure = false,
            StopAt = chastening + LastSpear + 1.5f,
            Configure = c => { c.Ping = pingMs > 0 ? PingSetting.Custom : PingSetting.Off; c.CustomPingMs = pingMs; c.RealHealth = false; },
            Takeovers = [new Takeover(chastening - 2.5f, null)],
            Probe = p =>
            {
                if (p.Member(tank) is not { } player) return;
                foreach (var (at, action) in presses)
                    if (p.Crossed(chastening + at)) JobActions.ApplyEffects(player, action, (ulong)player.GameObjectId, new Random(1));
                watch?.Invoke(p, player);
            },
        });
    }

    private static uint? KilledBy(ScenarioRun run, float chastening)
    {
        Assert.That(run.Failure, Is.Null);
        return run.Deaths.Where(d => d.Role == ChastenedAt(chastening)).Select(d => d.ActionId).FirstOrDefault();
    }

    // Mitigation for the first hit, the invulnerability between it and the first spear.
    [Test]
    public void EveryTankLivesOnMitigationThenItsInvuln(
        [Values(FirstChastening, SecondChastening)] float chastening,
        [Values(0, 80, 150)] int pingMs,
        [Values(Holmgang, HallowedGround, LivingDead, Superbolide)] uint invuln,
        [Values] bool longCooldown,
        [Values(1f, 2.6f)] float after)
    {
        var (own, shorter) = invuln switch
        {
            Holmgang => (Vengeance, RawIntuition),
            HallowedGround => (Sentinel, Sheltron),
            LivingDead => (ShadowWall, DarkMind),
            _ => (Nebula, HeartOfStone),
        };
        (float, uint)[] mitigation = longCooldown ? [(-2f, own)] : [(-2f, Rampart), (-1.5f, shorter)];
        Assert.That(KilledBy(Turn(chastening, pingMs, null, [.. mitigation, (after, invuln)]), chastening), Is.Null);
    }

    // Holmgang for all four hits. Real warriors do it on the first turn, 0.1-1.2s before Chastening Heat; on the second, whose spears
    // come 2s later, one of 176 did, 0.22s after it.
    [TestCase(FirstChastening, -2.9f, ActionId.DivineSpear)]
    [TestCase(FirstChastening, -1.2f, null)]
    [TestCase(FirstChastening, 0.22f, null)]
    [TestCase(SecondChastening, -0.8f, ActionId.DivineSpear)]
    [TestCase(SecondChastening, -0.5f, null)]
    [TestCase(SecondChastening, -0.1f, null)]
    [TestCase(SecondChastening, 0.22f, null)]
    [TestCase(SecondChastening, 0.7f, null)]
    [TestCase(SecondChastening, 0.9f, ActionId.ChasteningHeat)]
    public void OneHolmgangForAllFourHits(float chastening, float at, uint? killedBy)
        => Assert.Multiple(() =>
        {
            // The press counts half the ping later.
            foreach (var pingMs in new[] { 0, 80, 150 })
                Assert.That(KilledBy(Turn(chastening, pingMs, null, (at - pingMs / 2000f, Holmgang)), chastening), Is.EqualTo(killedBy), $"ping {pingMs}");
        });

    [Test]
    public void AHolmgangThatOnlyJustSavesStillLeavesTheVulnerability()
    {
        var held = false;
        var run = Turn(SecondChastening, 0, (p, tank) => { if (p.Crossed(SecondChastening + Lands + 0.1f)) held = tank.HasStatus(StatusId.MagicVulnerabilityUp); }, (0.3f, Holmgang));
        Assert.That(KilledBy(run, SecondChastening), Is.Null);
        Assert.That(held, Is.True);
    }

    [TestCase(HallowedGround)]
    [TestCase(Superbolide)]
    public void AnImmunityCountsUpToTheActionEffectOnly(uint invuln)
    {
        Assert.That(KilledBy(Turn(SecondChastening, 0, null, (-0.1f, invuln)), SecondChastening), Is.Null);
        Assert.That(KilledBy(Turn(SecondChastening, 0, null, (0.1f, invuln)), SecondChastening), Is.EqualTo(ActionId.ChasteningHeat));
    }
}
