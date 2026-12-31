using System.Numerics;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Party;
using AnoMech.Core.SimObjects;
using AnoMech.Core.UserActions;
using AnoMech.Scenarios;
using AnoMech.Scenarios.Fru;
using AnoMech.Scenarios.Fru.P1Fatebreaker;
using AnoMech.Scenarios.Fru.P2Usurper;
using AnoMech.Scenarios.Fru.P3Oracle;
using AnoMech.Scenarios.Fru.P4UsurperAndOracle;
using static AnoMech.Core.Game.Party.PartyRole;
using static AnoMech.Scenarios.Fru.FruConstants;

namespace AnoMech.Tests;

// The hits that ask a human tank for mitigation, P5's wings aside (FruP5FullScenarioTests). By the thresholds, as
// with real HP off; FruP1TankBusterTests has them by their numbers.
public class FruTankMitigationTests
{
    private const uint HallowedGround = 30, Rampart = 7531, Guardian = 36920, HolySheltron = 25746, Bulwark = 22, DivineVeil = 3540;
    private const float MagicVulnSeconds = 6f;

    private static readonly int[] Pings = [0, 80];

    // Hits are decided as their cast bar ends. Presses are this many seconds before the hit, a tenth apart.
    private const float Lead = 2f;

    private static ScenarioRun Play(Type scenario, PartyRole tank, float hitAt, uint[] pressed, int pingMs, float lasts = 0f, float lead = Lead,
        Vector2? stand = null, float standAt = 0f, Action<ScenarioProbe>? probe = null, Takeover? bot = null, int strat = 0, bool sevenToOne = false)
    {
        var player = new Takeover(stand is null ? hitAt - 0.3f : standAt, stand);
        return ScenarioRun.Execute(scenario, strat, 3, new ScenarioRunOptions
        {
            PlayerRole = tank,
            UserActionsEnabled = true,
            WriteArtifactsOnFailure = false,
            StopAt = hitAt + lasts + 1.5f,
            Configure = c => { c.RealHealth = false; c.Ping = pingMs > 0 ? PingSetting.Custom : PingSetting.Off; c.CustomPingMs = pingMs; },
            Overrides = o => { if (o is FruP4StateOverrides p4) p4.SixTwoAkhMorn = sevenToOne ? false : null; },
            Takeovers = bot is null ? [player] : new[] { player, bot }.OrderBy(t => t.At).ToList(),
            Probe = p =>
            {
                probe?.Invoke(p);
                for (var i = 0; i < pressed.Length; i++)
                    if (p.Crossed(hitAt - lead + 0.1f * i)) JobActions.ApplyEffects(p.Member(tank)!, pressed[i], 0, new Random(1));
            },
        });
    }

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

    [TestCase(false)]
    [TestCase(false, Rampart)]
    [TestCase(false, Guardian)]
    [TestCase(false, Rampart, HolySheltron)]
    [TestCase(true, Rampart, Guardian)]
    [TestCase(true, Guardian, HolySheltron)]
    [TestCase(true, HallowedGround)]
    public void PowderMarkTrail(bool lives, params uint[] pressed)
    {
        foreach (var at in new[] { 21.7f, 127.76f })
            Judge(lives, MainTank, ActionId.PowderMarkTrail, ping => Play(typeof(FruP1FullScenario), MainTank, at, pressed, ping));
    }

    [TestCase(false)]
    [TestCase(false, DivineVeil)]
    [TestCase(true, HolySheltron)]
    [TestCase(true, Rampart)]
    [TestCase(true, Bulwark)]
    [TestCase(true, HallowedGround)]
    public void BurnMarkOnEitherTank(bool lives, params uint[] pressed)
    {
        foreach (var tank in new[] { MainTank, OffTank })
        foreach (var at in new[] { 38.06f, 144.14f })
            Judge(lives, tank, ActionId.BurnMark, ping => Play(typeof(FruP1FullScenario), tank, at, pressed, ping));
    }

    // The human stands with the other tank, so each takes both Burn Marks.
    [TestCase(false)]
    [TestCase(false, Rampart)]
    [TestCase(false, Guardian)]
    [TestCase(false, Rampart, HolySheltron)]
    [TestCase(true, Rampart, Guardian)]
    [TestCase(true, Guardian, HolySheltron)]
    [TestCase(true, HallowedGround)]
    public void BothBurnMarksOnTheTanksTogether(bool lives, params uint[] pressed)
    {
        foreach (var tank in new[] { MainTank, OffTank })
        foreach (var at in new[] { 38.06f, 144.14f })
        {
            var other = tank == MainTank ? OffTank : MainTank;
            Judge(lives, tank, ActionId.BurnMark, ping => Play(typeof(FruP1FullScenario), tank, at, pressed, ping, probe: p =>
            {
                if (p.Crossed(at - 0.1f)) p.Member(tank)!.SetPosition(p.Member(other)!.Position);
            }));
        }
    }

    // -- P2 --

    [TestCase(false)]
    [TestCase(false, Rampart)]
    [TestCase(false, Rampart, HolySheltron)]
    [TestCase(true, Rampart, Guardian)]
    [TestCase(true, HallowedGround)]
    public void QuadrupleSlap(bool lives, params uint[] pressed)
        => Judge(lives, OffTank, ActionId.QuadrupleSlapFirst, ping => Play(typeof(FruP2FullScenario), OffTank, 9.7f, pressed, ping, lasts: 4.15f));

    // Invulnerable for the first only.
    [Test]
    public void TheSecondSlapWantsItToo()
        => Judge(false, OffTank, ActionId.QuadrupleSlapSecond,
            ping => Play(typeof(FruP2FullScenario), OffTank, 9.7f, [], ping, lasts: 4.15f, probe: p =>
            {
                if (p.Crossed(5f)) JobActions.ApplyEffects(p.Member(OffTank)!, HallowedGround, 0, new Random(1));
                if (p.Crossed(12f)) p.Member(OffTank)!.RemoveStatus(StatusId.HallowedGround);
            }));

    // -- P3 --

    [TestCase(false)]
    [TestCase(false, Rampart)]
    [TestCase(false, Guardian)]
    [TestCase(false, Rampart, Bulwark, HolySheltron)]
    [TestCase(true, Rampart, Guardian)]
    [TestCase(true, Guardian, HolySheltron)]
    [TestCase(true, HallowedGround)]
    public void BlackHaloAlone(bool lives, params uint[] pressed)
        => Judge(lives, MainTank, ActionId.BlackHalo, ping => Play(typeof(FruP3FullScenario), MainTank, 87.4f, pressed, ping));

    [TestCase(false)]
    [TestCase(true, Rampart)]
    [TestCase(true, HolySheltron)]
    [TestCase(true, HallowedGround)]
    public void BlackHaloShared(bool lives, params uint[] pressed)
        => Judge(lives, OffTank, ActionId.BlackHalo,
            ping => Play(typeof(FruP3FullScenario), OffTank, 87.4f, pressed, ping, stand: new(0.5f, -6f), standAt: 86.4f));

    [TestCase(false)]
    [TestCase(false, Rampart)]
    [TestCase(false, Rampart, Bulwark)]
    [TestCase(false, Guardian)]
    [TestCase(true, Rampart, Guardian)]
    [TestCase(true, Rampart, Bulwark, Guardian)]
    [TestCase(true, HallowedGround)]
    public void DarkestDance(bool lives, params uint[] pressed)
        => Judge(lives, OffTank, ActionId.DarkestDance, ping => Play(typeof(FruP3FullScenario), OffTank, 136.98f, pressed, ping));

    // -- P4 --

    private const int TakingSomberDance = 1;

    // The near one, three seconds later, is another tank's or an invulnerability's.
    [TestCase(false)]
    [TestCase(true, HolySheltron)]
    [TestCase(true, Rampart)]
    [TestCase(true, HallowedGround)]
    public void TheFarSomberDance(bool lives, params uint[] pressed)
        => Judge(lives, OffTank, ActionId.SomberDanceFar,
            ping => Play(typeof(FruP4FullScenario), OffTank, 61.43f, pressed, ping, strat: TakingSomberDance));

    [TestCase(false)]
    [TestCase(false, DivineVeil)]
    [TestCase(true, HolySheltron)]
    [TestCase(true, Rampart)]
    [TestCase(true, Bulwark)]
    [TestCase(true, HallowedGround)]
    public void AkhMornOnBothTanks(bool lives, params uint[] pressed)
    {
        foreach (var tank in new[] { MainTank, OffTank })
        foreach (var at in AkhMornsAt)
            Judge(lives, tank, ActionId.AkhMornUsurperHit, ping => Play(typeof(FruP4FullScenario), tank, at, pressed, ping, lasts: 3.15f));
    }

    private static readonly float[] AkhMornsAt = [75.37f, 158.32f];

    [TestCase(false, Lead)]
    [TestCase(false, Lead, Rampart)]
    [TestCase(false, Lead, Rampart, Bulwark)]
    [TestCase(true, Lead, Rampart, Guardian)]
    [TestCase(true, 0.5f, Bulwark, HolySheltron)]
    [TestCase(true, Lead, HallowedGround)]
    public void AkhMornOnOneTank(bool lives, float lead, params uint[] pressed)
    {
        foreach (var at in AkhMornsAt)
            Judge(lives, MainTank, ActionId.AkhMornUsurperHit, ping => Play(typeof(FruP4FullScenario), MainTank, at, pressed, ping, lasts: 3.15f, lead: lead, sevenToOne: true));
    }

    private const float SecondWingAt = 147.83f;

    private static Placement SecondWingFrom()
    {
        Placement from = default;
        Play(typeof(FruP4FullScenario), OffTank, SecondWingAt, [], 0, probe: p =>
        {
            if (p.Crossed(SecondWingAt - 0.1f)) from = p.World.Children.OfType<SimEnemy>().First(e => e.BNpcBaseId == BNpcBaseId.UsurperP4).Placement();
        });
        return from;
    }

    private static Vector2 InFront(Placement from, float by)
    {
        var at = from.MoveForward(by).Position;
        return new(at.X, at.Z);
    }

    private static Action<ScenarioProbe> Vulnerable(PartyRole role)
        => p => { if (p.Crossed(SecondWingAt - 1f)) p.Member(role)!.AddStatus(StatusId.MagicVulnerabilityUp, MagicVulnSeconds); };

    [TestCase(false)]
    [TestCase(false, Rampart, Bulwark)]
    [TestCase(true, Guardian)]
    [TestCase(true, HallowedGround)]
    public void InFrontOfBothHallowedWings(bool lives, params uint[] pressed)
    {
        var front = InFront(SecondWingFrom(), 3f);
        Judge(lives, OffTank, ActionId.HallowedWingsKnockback,
            ping => Play(typeof(FruP4FullScenario), OffTank, SecondWingAt, pressed, ping, lasts: 1f, stand: front, standAt: SecondWingAt - 1f, probe: Vulnerable(OffTank)));
    }

    [Test]
    public void BehindAnotherTankTheSecondWingNeedsNothing()
    {
        var from = SecondWingFrom();
        Judge(true, OffTank, ActionId.HallowedWingsKnockback,
            ping => Play(typeof(FruP4FullScenario), OffTank, SecondWingAt, [], ping, lasts: 1f, stand: InFront(from, 5f), standAt: SecondWingAt - 0.9f, probe: Vulnerable(OffTank),
                bot: new(SecondWingAt - 0.4f, InFront(from, 3f), Bot: MainTank)));
    }

    [Test]
    public void AVulnerableBotStillDiesToIt()
    {
        var front = InFront(SecondWingFrom(), 3f);
        var run = Play(typeof(FruP4FullScenario), OffTank, SecondWingAt, [], 0, lasts: 1f, probe: Vulnerable(MainTank), bot: new(SecondWingAt - 0.4f, front, Bot: MainTank));
        Assert.That(run.Deaths.Select(d => (d.Role, d.ActionId)), Does.Contain((MainTank, (uint?)ActionId.HallowedWingsKnockback)));
    }

    // -- a whole pull --

    private const float P2 = 162.74f, P3 = P2 + 271.57f, P4 = P3 + 166.86f, P5 = P4 + 199f;

    private static readonly Dictionary<uint, float> Recast = new()
        { [HallowedGround] = 420f, [Rampart] = 90f, [Guardian] = 120f, [Bulwark] = 90f, [HolySheltron] = 5f };

    // Holy Sheltron's gauge pays for one every 25s or so, and none here comes near another.
    private static readonly (float At, uint Action)[] OffTankPlan =
    [
        (36f, Rampart),
        (142f, HolySheltron),
        (P2 + 8f, HallowedGround),
        (P3 + 134f, Rampart), (P3 + 134.2f, Bulwark), (P3 + 134.4f, Guardian),
        (P4 + 74f, HolySheltron),
        (P4 + 157f, Rampart),
        (P5 + 59f, HallowedGround),
        (P5 + 176f, Rampart), (P5 + 176.2f, Guardian),
    ];

    private static readonly (float At, uint Action)[] MainTankPlan =
    [
        (20f, HallowedGround),
        (36f, Rampart),
        (126f, Rampart), (126.2f, Guardian),
        (142f, Bulwark),
        (P3 + 85.5f, Rampart), (P3 + 85.7f, Guardian),
        (P4 + 74f, Rampart),
        (P4 + 156.5f, HolySheltron),
        (P5 + 59f, HallowedGround),
        (P5 + 176f, Rampart), (P5 + 176.2f, Guardian),
    ];

    // When the hits on tanks are decided: the player counts as a human then, and follows the strat the
    // rest of the time.
    private static readonly float[] HitsAt =
    [
        21.7f, 38.06f, 127.76f, 144.14f, P2 + 9.7f, P2 + 13.85f, P3 + 87.4f, P3 + 136.98f, P4 + 61.43f, P4 + 64.63f,
        P4 + 75.37f, P4 + 76.42f, P4 + 77.47f, P4 + 78.52f, P4 + 143.23f, P4 + 147.83f, P4 + 158.32f, P4 + 159.37f, P4 + 160.42f, P4 + 161.47f,
        P5 + 61.55f, P5 + 62.35f, P5 + 65.25f, P5 + 66.03f, P5 + 178.48f, P5 + 179.28f, P5 + 182.18f, P5 + 182.98f,
    ];

    // The strat leaves Somber Dance to a bot if there is one.
    private const float SomberTankChosenAt = P4 + 17.6f;

    private static ScenarioRun FullPull(PartyRole tank, (float At, uint Action)[] plan)
        => ScenarioRun.Execute(typeof(FruFullPullScenario), 0, 1, new ScenarioRunOptions
        {
            PlayerRole = tank,
            UserActionsEnabled = true,
            WriteArtifactsOnFailure = false,
            // The plan goes by phases of full length.
            Configure = c => { c.DamageChecks = false; c.RealHealth = false; },
            Probe = p =>
            {
                foreach (var press in plan)
                    if (p.Crossed(press.At)) JobActions.ApplyEffects(p.Member(tank)!, press.Action, 0, new Random(1));
                var human = HitsAt.Any(at => MathF.Abs(p.Time - at) < 0.1f) || MathF.Abs(p.Time - SomberTankChosenAt) < 0.1f;
                DebugBotControl.Enabled = !human;
            },
        });

    [TestCase(OffTank)]
    [TestCase(MainTank)]
    public void APaladinsCooldownsCoverAWholePull(PartyRole tank)
    {
        var plan = tank == OffTank ? OffTankPlan : MainTankPlan;
        foreach (var group in plan.GroupBy(press => press.Action))
        foreach (var (first, second) in group.Zip(group.Skip(1)))
            Assert.That(second.At - first.At, Is.GreaterThanOrEqualTo(Recast[group.Key]), $"action {group.Key} at {second.At}");
        var run = FullPull(tank, plan);
        Assert.That(run.Passed, Is.True, run.ToString);
    }

    [TestCase(OffTank)]
    [TestCase(MainTank)]
    public void WithoutThemItEndsInPhaseOne(PartyRole tank)
        => Assert.That(FullPull(tank, []).Deaths[0].ActionId, Is.EqualTo(tank == OffTank ? ActionId.BurnMark : ActionId.PowderMarkTrail));
}
