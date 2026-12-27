using System.Numerics;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.SimObjects;
using AnoMech.Core.UserActions;
using AnoMech.Scenarios;
using AnoMech.Scenarios.Tea;
using AnoMech.Scenarios.Tea.P1LivingLiquid;
using AnoMech.Scenarios.Tea.P2BjCc;
using AnoMech.Scenarios.Tea.P3AlexanderPrime;
using AnoMech.Scenarios.Tea.P4PerfectAlexander;
using FFXIVClientStructs.FFXIV.Client.Game;
using static AnoMech.Scenarios.Tea.TeaConstants;

namespace AnoMech.Tests;

public class TeaDamageCheckTests
{
    private const uint UntouchedHealth = 1_000_000;
    private const ushort DamageDown = 2911;

    private sealed class Watched
    {
        public ScenarioRun Run = null!;
        public IReadOnlyList<CheckResult> Checks = [];
        public SessionStatus Status;
    }

    // weak: this many seats, from the last, do next to nothing from `weakFrom` on.
    // idle: the player is a human Paladin who never presses anything, and nobody goes down before `mortalFrom`.
    private static Watched Play(Type scenario, int weak = 0, float weakFrom = 0f, bool idle = false, float mortalFrom = 0f, Action<ScenarioProbe>? probe = null,
        Action<Configuration>? configure = null, Action<object>? overrides = null, float? stopAt = null, string? timeline = null, int strat = 0)
    {
        var watched = new Watched();
        watched.Run = ScenarioRun.Execute(scenario, strat, 5, new ScenarioRunOptions
        {
            PlayerRole = PartyRole.OffTank,
            UserActionsEnabled = true,
            WriteArtifactsOnFailure = false,
            Takeovers = idle ? [new Takeover(float.NegativeInfinity, null)] : [],
            Configure = configure,
            Overrides = overrides,
            StopAt = stopAt,
            TimelinePath = timeline,
            Probe = p =>
            {
                if (p.Time >= weakFrom)
                    foreach (var role in PerRole.All.TakeLast(weak))
                        if (p.World.Party.Get(role) is { } member && member.IsAlive() && !member.HasStatus(DamageDown)) member.AddStatus(DamageDown, 500f);
                if (idle)
                {
                    p.Game.GodMode = p.Time < mortalFrom;
                    if (p.World.Party.Player is { } player && player.Position.Length() > 18f) player.SetPosition(Vector3.Zero);
                }
                probe?.Invoke(p);
                watched.Checks = p.Game.LastRun!.Checks.ToList();
                watched.Status = p.Game.Status;
            },
        });
        foreach (var check in watched.Checks) TestContext.Out.WriteLine(check.Describe());
        return watched;
    }

    private static SimEnemy? Boss(ScenarioProbe p, uint bnpcBaseId) => p.World.Children.OfType<SimEnemy>().FirstOrDefault(e => e.BNpcBaseId == bnpcBaseId && e.IsActive);

    private static Action<object> Practise(P3Practice part) => o => ((TeaP3AlexanderPrimeStateOverrides)o).Practice = part;
    private static Action<object> Practise(P4Practice part) => o => ((TeaP4PerfectAlexanderStateOverrides)o).Practice = part;

    [TestCase(typeof(TeaP1LivingLiquidScenario), "Phase 1", 4f, 12f)]
    [TestCase(typeof(TeaP2BjCcScenario), "Phase 2", 6f, 18f)]
    [TestCase(typeof(TeaP3AlexanderPrimeScenario), "Phase 3", 10f, 25f)]
    [TestCase(typeof(TeaP4PerfectAlexanderScenario), "Phase 4", 3f, 8f)]
    public void AnAveragePartyMeetsEveryCheck(Type scenario, string phase, float least, float most)
    {
        var played = Play(scenario);
        Assert.Multiple(() =>
        {
            Assert.That(played.Run.Passed, Is.True, played.Run.ToString);
            Assert.That(played.Checks.Select(c => c.Phase), Is.EqualTo(new[] { phase }));
            Assert.That(played.Checks.Single(), Has.Property(nameof(CheckResult.Met)).True.And.Property(nameof(CheckResult.Percent)).InRange(least, most));
        });
    }

    // The second Hand of Parting/Prayer and its orbs are over by 127.
    [Test]
    public void LivingLiquidLastsThroughHisWholeTimeline([Values(0, 1, 2)] int strat)
    {
        float? beaten = null;
        var played = Play(typeof(TeaP1LivingLiquidScenario), strat: strat, probe: p =>
        {
            if (p.Game.LastRun!.Checks.Count > 0) beaten ??= p.Time;
        });
        TestContext.Out.WriteLine($"beaten {beaten:F1}");
        Assert.Multiple(() =>
        {
            Assert.That(played.Run.Passed, Is.True, played.Run.ToString);
            Assert.That(beaten, Is.InRange(127f, 138f));
        });
    }

    // Apocalyptic Ray ends by 167, the Whirlwind lands by 172.
    [Test]
    public void TheRobotsLastThroughTheRayAndAWhirlwind([Values(0, 1, 2, 3)] int strat)
    {
        float? beaten = null;
        var played = Play(typeof(TeaP2BjCcScenario), strat: strat, probe: p =>
        {
            if (p.Game.LastRun!.Checks.Count > 0) beaten ??= p.Time;
        });
        TestContext.Out.WriteLine($"beaten {beaten:F1}");
        Assert.Multiple(() =>
        {
            Assert.That(played.Run.Passed, Is.True, played.Run.ToString);
            Assert.That(beaten, Is.InRange(173.5f, 183f));
        });
    }

    [Test]
    public void AFullPullIsCheckedFromWhereverItStarts([Values(0, 1, 2, 3, 4, 5)] int from)
    {
        string[] all = ["Phase 1", "Phase 2", "Phase 3", "Phase 4"];
        var played = Play(typeof(TeaFullPullScenario), overrides: o => ((ScenarioChainSettings)o).Checkpoint = from);
        Assert.Multiple(() =>
        {
            Assert.That(played.Run.Passed, Is.True, played.Run.ToString);
            Assert.That(played.Checks.Select(c => c.Phase), Is.EqualTo(all.Skip((from + 1) / 2)));
            Assert.That(played.Checks, Has.All.Matches<CheckResult>(c => c is { Met: true, Percent: > 0f }));
        });
    }

    [TestCase(typeof(TeaP2BjCcScenario), 195.9f, 197f, ActionId.FinalSentenceEnrage, "Brute Justice had")]
    [TestCase(typeof(TeaP3AlexanderPrimeScenario), 283f, 285f, ActionId.DivineJudgmentEnrage, "Alexander Prime had")]
    [TestCase(typeof(TeaP4PerfectAlexanderScenario), 369f, 371f, ActionId.TemporalPrison, "Perfect Alexander had")]
    public void APartyShortOnDamageGetsTheEnrage(Type scenario, float from, float to, uint enrage, string reason)
    {
        // In Phase 3 the robots go down in time first.
        var played = Play(scenario, weak: scenario == typeof(TeaP3AlexanderPrimeScenario) ? 2 : 3);
        Assert.Multiple(() =>
        {
            Assert.That(played.Checks.Single().Met, Is.False);
            Assert.That(played.Checks.Single().Left, Does.Contain(reason).IgnoreCase);
            Assert.That(played.Run.Deaths.Select(d => d.Role), Is.EquivalentTo(PerRole.All));
            Assert.That(played.Run.Deaths, Has.All.Matches<Death>(d => d.ActionId == enrage && d.Cause.Contains("Enrage: ") && d.Time >= from && d.Time <= to));
            Assert.That(played.Status, Is.EqualTo(SessionStatus.Frozen));
        });
    }

    [Test]
    public void CruiseChaserHasAnEnrageOfHisOwn()
    {
        var played = Play(typeof(TeaP3AlexanderPrimeScenario), weak: 5, weakFrom: 196f);
        Assert.Multiple(() =>
        {
            Assert.That(played.Checks.Single().Met, Is.False);
            Assert.That(played.Checks.Single().Left, Does.StartWith("Cruise Chaser had").IgnoreCase.And.Not.Contain("Alexander"));
            Assert.That(played.Run.Deaths.Select(d => d.Role), Is.EquivalentTo(PerRole.All));
            Assert.That(played.Run.Deaths, Has.All.Matches<Death>(d => d.ActionId == ActionId.EternalDarknessP3 && d.Time is > 222.5f and < 224.5f));
        });
    }

    [Test]
    public void TheSummonedRobotsLeaveAsTheyAreBeatenAndOnlyThenIsAlexanderPrimeHit()
    {
        float? chaser = null, justice = null;
        double before = 0, still = 0, after = 0;
        Play(typeof(TeaP3AlexanderPrimeScenario), stopAt: 260f, probe: p =>
        {
            if (Boss(p, BNpcBaseId.AlexanderPrime) is not { } prime) return;
            if (p.Crossed(197f)) before = prime.HpFraction;
            if (p.Time < 200f) return;
            if (Boss(p, BNpcBaseId.CruiseChaser) is { Targetable: false }) chaser ??= p.Time;
            if (justice is null && Boss(p, BNpcBaseId.BruteJustice) is { Targetable: false })
            {
                justice = p.Time;
                still = prime.HpFraction;
            }
            after = prime.HpFraction;
        });
        Assert.Multiple(() =>
        {
            Assert.That(chaser, Is.InRange(213f, 222f));
            Assert.That(justice, Is.InRange(226f, 236f));
            Assert.That(still, Is.EqualTo(before).Within(0.001));
            Assert.That(after, Is.LessThan(before - 0.05));
        });
    }

    [Test]
    public void CruiseChaserLosesNothingWhileInvincible()
    {
        double from = 0, to = 0, justice = 0;
        Play(typeof(TeaP2BjCcScenario), stopAt: 95f, probe: p =>
        {
            if (Boss(p, BNpcBaseId.CruiseChaser) is not { } chaser || Boss(p, BNpcBaseId.BruteJustice) is not { } other) return;
            if (p.Crossed(91f)) (from, justice) = (chaser.HpFraction, other.HpFraction);
            if (p.Crossed(93f)) (to, justice) = (chaser.HpFraction, justice - other.HpFraction);
        });
        Assert.That(to, Is.EqualTo(from).And.InRange(0.3, 0.7));
        Assert.That(justice, Is.GreaterThan(0.01));
    }

    [Test]
    public void APaladinWhoPressesNothingCostsThePartyTheLastPhase()
    {
        var played = Play(typeof(TeaP4PerfectAlexanderScenario), idle: true, mortalFrom: 357f);
        Assert.Multiple(() =>
        {
            Assert.That(played.Checks.Single(), Has.Property(nameof(CheckResult.Met)).False.And.Property(nameof(CheckResult.OwnIsAverage)).False);
            Assert.That(played.Run.Deaths, Is.Not.Empty.And.All.Matches<Death>(d => d.ActionId == ActionId.TemporalPrison));
        });
    }

    // A plain level 80 rotation, a minute long, on whatever can be hit.
    [Test]
    public void APaladinWhoPlaysTheirRotationClears()
    {
        uint[] combo = [9, 15, 3539, 16460, 36918, 36919];
        uint[] burst = [3538, 16459, 7384, 7384, 7384, 7384];
        int gcd = -1, swing = -1;
        var played = Play(typeof(TeaP4PerfectAlexanderScenario), idle: true, mortalFrom: float.PositiveInfinity, probe: p =>
        {
            if (Boss(p, BNpcBaseId.PerfectAlexander) is not { Targetable: true, Dead: false } boss) return;
            p.World.Party.Player!.SetPosition(boss.Position + new Vector3(3f, 0f, 0f));
            void Press(uint action) => ((FakeUserActions)Natives.UserActions).Act(new PlayerAction(PlayerActionStep.Resolved, ActionType.Action, action, (ulong)boss.GameObjectId));
            if ((int)(p.Time / 2.24f) > swing)
            {
                swing = (int)(p.Time / 2.24f);
                Press(7);
            }
            if ((int)(p.Time / 2.5f) <= gcd) return;
            gcd = (int)(p.Time / 2.5f);
            var inMinute = gcd % 24;
            Press(inMinute < 6 ? burst[inMinute] : combo[(inMinute - 6) % 6]);
            if (inMinute % 12 == 1) Press(23);
            if (inMinute % 12 == 2) Press(29);
            if (inMinute == 0) Press(7383);
        });
        Assert.That(played.Checks.Single(), Has.Property(nameof(CheckResult.Met)).True.And.Property(nameof(CheckResult.OwnIsAverage)).False
            .And.Property(nameof(CheckResult.Percent)).InRange(2f, 9f));
    }

    [Test]
    public void AMissedCheckEndsTheFullPullThere()
    {
        var laterBossSeen = false;
        var played = Play(typeof(TeaFullPullScenario), weak: 3, overrides: o => ((ScenarioChainSettings)o).Checkpoint = 2,
            probe: p => laterBossSeen |= Boss(p, BNpcBaseId.AlexanderPrime) is not null);
        Assert.Multiple(() =>
        {
            Assert.That(played.Checks.Single().Met, Is.False);
            Assert.That(laterBossSeen, Is.False);
            Assert.That(played.Status, Is.EqualTo(SessionStatus.Frozen));
        });
    }

    [Test]
    public void InGodmodeTheFightGoesOnAfterEveryMissedCheck()
    {
        var played = Play(typeof(TeaFullPullScenario), weak: 6, probe: p => p.Game.GodMode = true);
        Assert.Multiple(() =>
        {
            Assert.That(played.Checks.Select(c => (c.Phase, c.Met)),
                Is.EqualTo(new[] { ("Phase 1", false), ("Phase 2", false), ("Phase 3", false), ("Phase 3", false), ("Phase 4", false) }));
            Assert.That(played.Run.Deaths, Is.Empty);
        });
    }

    [Test]
    public void APartThatReachesThePhasesEndIsChecked()
    {
        var wormhole = Play(typeof(TeaP3AlexanderPrimeScenario), overrides: Practise(P3Practice.Wormhole));
        var prison = Play(typeof(TeaP4PerfectAlexanderScenario), overrides: Practise(P4Practice.TemporalPrison));
        Assert.Multiple(() =>
        {
            Assert.That(wormhole.Run.Passed, wormhole.Run.ToString);
            Assert.That(prison.Run.Passed, prison.Run.ToString);
            Assert.That(wormhole.Checks.Single(), Has.Property(nameof(CheckResult.Phase)).EqualTo("Phase 3").And.Property(nameof(CheckResult.Met)).True);
            Assert.That(prison.Checks.Single(), Has.Property(nameof(CheckResult.Phase)).EqualTo("Phase 4").And.Property(nameof(CheckResult.Met)).True);
        });
    }

    private static IEnumerable<TestCaseData> PartsWithoutTheEnd()
        => Enum.GetValues<P4Practice>().Where(p => p is not (P4Practice.WholePhase or P4Practice.TemporalPrison))
            .Select(p => new TestCaseData(typeof(TeaP4PerfectAlexanderScenario), Practise(p)).SetArgDisplayNames($"{p}"))
            .Append(new TestCaseData(typeof(TeaP3AlexanderPrimeScenario), Practise(P3Practice.Inception)).SetArgDisplayNames("Inception"));

    [TestCaseSource(nameof(PartsWithoutTheEnd))]
    public void APartThatStopsBeforeItHasNone(Type scenario, Action<object> part)
    {
        var bosses = new HashSet<uint>();
        var played = Play(scenario, overrides: part, probe: p =>
        {
            foreach (var enemy in p.World.Children.OfType<SimEnemy>())
                if (enemy.Proxy is { Exists: true } chara) bosses.Add(chara.MaxHealth);
        });
        Assert.Multiple(() =>
        {
            Assert.That(played.Run.Passed, played.Run.ToString);
            Assert.That(played.Checks, Is.Empty);
            Assert.That(bosses, Is.EqualTo(new[] { UntouchedHealth }));
        });
    }

    [Test]
    public void SwitchedOffNothingIsChecked()
    {
        var max = new HashSet<uint>();
        float? died = null;
        var played = Play(typeof(TeaFullPullScenario), configure: c => c.DamageChecks = false, probe: p =>
        {
            foreach (var enemy in p.World.Children.OfType<SimEnemy>())
                if (enemy.Proxy is { Exists: true } chara) max.Add(chara.MaxHealth);
            if (Boss(p, BNpcBaseId.PerfectAlexander) is { Dead: true }) died ??= p.Time;
        });
        Assert.Multiple(() =>
        {
            Assert.That(played.Run.Passed, Is.True, played.Run.ToString);
            Assert.That(played.Checks, Is.Empty);
            Assert.That(max, Is.EqualTo(new[] { UntouchedHealth }));
            Assert.That(died, Is.EqualTo(136.35f + 30.26f + 195.98f + 24.8f + 295f + 353.8f).Within(0.3f));
        });
    }

    [Test]
    public void PerfectAlexanderDiesAndTheFightEnds()
    {
        float? died = null;
        var castsAfter = 0;
        var played = Play(typeof(TeaP4PerfectAlexanderScenario), probe: p =>
        {
            if (p.World.Children.OfType<SimEnemy>().FirstOrDefault(e => e is { BNpcBaseId: BNpcBaseId.PerfectAlexander, Dead: true }) is null) return;
            died ??= p.Time;
            if (p.World.Children.OfType<SimEnemy>().Any(e => e.IsCasting)) castsAfter++;
        });
        Assert.Multiple(() =>
        {
            Assert.That(played.Run.Passed, Is.True, played.Run.ToString);
            Assert.That(died, Is.InRange(318f, 335f));
            Assert.That(castsAfter, Is.Zero);
        });
    }

    [Test]
    public void TheJailedDoNoDamage()
    {
        var rates = TeaDamageChecks.P4.Rates;
        double lost = 0;
        Play(typeof(TeaP4PerfectAlexanderScenario), stopAt: 22f, probe: p =>
        {
            if (Boss(p, BNpcBaseId.PerfectAlexander) is not { } boss) return;
            if (p.Crossed(5f))
                foreach (var role in PerRole.All.Where(r => r != PartyRole.CasterDps)) p.World.Party.Get(role)!.AddStatus(StatusId.TemporalPrison, 100f);
            if (p.Crossed(6f)) lost = boss.Proxy!.Health;
            if (p.Crossed(9f)) lost -= boss.Proxy!.Health;
        });
        Assert.That(lost, Is.EqualTo(3 * rates[(int)PartyRole.CasterDps]).Within(150));
    }

    [TestCase(typeof(TeaP2BjCcScenario), 160f)]
    // The summoned robots go down as they are beaten.
    [TestCase(typeof(TeaP3AlexanderPrimeScenario), 213f)]
    [TestCase(typeof(TeaP4PerfectAlexanderScenario), 318f)]
    public void TheMechanicsAreTheSameWithAndWithout(Type scenario, float until)
    {
        string[] Rows(bool on)
        {
            var path = Path.Combine(TestContext.CurrentContext.WorkDirectory, $"tea-damage-{scenario.Name}-{on}.csv");
            Play(scenario, configure: c => c.DamageChecks = on, stopAt: until, timeline: path);
            return File.ReadAllLines(path).Select(row => System.Text.RegularExpressions.Regex.Replace(row, @"\w+\.cs:\d+|(?<=,0xF1,.*),0x\w+(?="")", "")).ToArray();
        }
        Assert.That(Rows(true), Is.EqualTo(Rows(false)));
    }
}
