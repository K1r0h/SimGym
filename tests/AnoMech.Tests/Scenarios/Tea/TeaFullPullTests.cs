using AnoMech.Core.Game;
using AnoMech.Core.Game.Ai;
using AnoMech.Core.Game.Party;
using AnoMech.Core.SimObjects;
using AnoMech.Core.UserActions;
using AnoMech.Scenarios;
using AnoMech.Scenarios.Tea;
using AnoMech.Scenarios.Tea.P1LivingLiquid;
using AnoMech.Scenarios.Tea.P4PerfectAlexander;
using static AnoMech.Scenarios.Tea.TeaConstants;

namespace AnoMech.Tests;

public class TeaFullPullTests
{
    private static readonly uint[] Bosses =
        [BNpcBaseId.LivingLiquid, BNpcBaseId.LiquidHand, BNpcBaseId.CruiseChaser, BNpcBaseId.BruteJustice, BNpcBaseId.AlexanderPrime];

    private static ScenarioRun Pull(int strat, int from, Action<ScenarioProbe>? probe = null, float? stopAt = null, bool checks = true)
        => ScenarioRun.Execute(typeof(TeaFullPullScenario), strat, 7, new ScenarioRunOptions
        {
            StopAt = stopAt,
            Overrides = o => ((ScenarioChainSettings)o).Checkpoint = from,
            Configure = c => c.DamageChecks = checks,
            Probe = probe,
        });

    [Test]
    public void AFullPullRunsToTheEndWithNoBossTwice([Values(0, 1, 2)] int strat)
    {
        var twice = new HashSet<string>();
        var seen = new HashSet<uint>();
        var run = Pull(strat, from: 0, p =>
        {
            var up = p.World.Children.OfType<SimEnemy>().Where(e => e is { IsActive: true, Targetable: true, Dead: false }).Select(e => e.BNpcBaseId).ToList();
            seen.UnionWith(up);
            foreach (var boss in Bosses.Where(boss => up.Count(id => id == boss) > 1)) twice.Add($"{boss} at {p.Time:F1}");
        });
        Assert.Multiple(() =>
        {
            Assert.That(run.Passed, run.ToString);
            Assert.That(twice, Is.Empty);
            Assert.That(seen, Is.SupersetOf(Bosses.Append(BNpcBaseId.PerfectAlexander)));
        });
    }

    // Late in a pull the clock can't tell the last strafe's end from now, and the bot asked for another one forever.
    [Test, CancelAfter(60_000)]
    public void TheClockNeverStopsLateInAPull()
        => Assert.That(ScenarioRun.Execute(typeof(TeaFullPullScenario), 0, 1019, new ScenarioRunOptions()).Passed);

    [Test]
    public void EveryCheckpointPlaysOnIntoTheNextPhase([Values(1, 2, 3, 4, 5)] int from)
    {
        float[] lengths = [136.35f, 30.26f, 195.98f, 24.8f, 295f];
        var run = Pull(0, from, stopAt: from < lengths.Length ? lengths[from] + 15f : 60f, checks: false);
        Assert.That(run.Passed, run.ToString);
    }

    [Test]
    public void LivingLiquidAndItsHandAreGoneWhenLimitCutBegins()
    {
        float? last = null;
        Pull(0, from: 0, p =>
        {
            if (p.World.Children.OfType<SimEnemy>().Any(e => e.BNpcBaseId is BNpcBaseId.LivingLiquid or BNpcBaseId.LiquidHand && e is { IsActive: true, Dead: false, FadingOut: false })) last = p.Time;
        }, stopAt: 150f, checks: false);
        Assert.That(last, Is.EqualTo(136.35f).Within(0.1f));
    }

    // Three whole runs: bots that fidget would fail Ordained Stillness in about half of them.
    [Test]
    public void HumanBotsStandStillForOrdainedStillness([Values(1, 2, 3)] int seed)
    {
        var run = ScenarioRun.Execute(typeof(TeaP4PerfectAlexanderScenario), 0, seed, new ScenarioRunOptions { StopAt = 104f, Configure = c => c.BotMovement = BotMovement.Human });
        Assert.That(run.Passed, run.ToString);
    }

    [Test]
    public void APullCanBePausedRestartedAndLeft()
    {
        var stage = 0;
        var heldFrames = 0;
        var heldAt = 0f;
        ScenarioRun.Execute(typeof(TeaFullPullScenario), 0, 7, new ScenarioRunOptions
        {
            WriteArtifactsOnFailure = false,
            Probe = p =>
            {
                SimEnemy? Liquid() => p.World.Children.OfType<SimEnemy>().FirstOrDefault(e => e.BNpcBaseId == BNpcBaseId.LivingLiquid && e is { IsActive: true, Dead: false });
                switch (stage)
                {
                    case 0 when p.Time >= 40f:
                        heldAt = p.Time;
                        p.Game.TogglePause();
                        stage = 1;
                        break;
                    case 1 when p.Game.Held:
                        Assert.That(p.Time, Is.EqualTo(heldAt));
                        if (++heldFrames == 60) p.Game.TogglePause();
                        break;
                    case 1 when p.Time > heldAt + 5f:
                        Assert.That(Liquid()!.HpFraction, Is.LessThan(0.9f));
                        stage = 2;
                        p.Game.StartScenario(new RunScenarioParams(p.Game.ActiveScenario!, new LocalPartyProvider { RoleOverride = PartyRole.OffTank }, 0, 0, 7));
                        break;
                    case 2 when p.Time is > 1f and < 3f:
                        Assert.That(Liquid()!.HpFraction, Is.GreaterThan(0.9f));
                        Assert.That(p.World.Children.OfType<SimEnemy>().Any(e => e.BNpcBaseId == BNpcBaseId.LiquidHand && e.IsActive), Is.False);
                        stage = 3;
                        p.Game.LeaveNow();
                        for (var i = 0; i < 60; i++) p.Game.Tick(ScenarioRun.FrameSeconds);
                        Assert.That(p.World.Children.OfType<SimEnemy>().Any(e => e.IsActive), Is.False);
                        break;
                }
            },
        });
        Assert.That(stage, Is.EqualTo(3));
    }

    private static (ScenarioRun Run, CheckResult? Check, float WidestGap) LivingLiquid(int dead)
    {
        CheckResult? check = null;
        var gap = 0f;
        var run = ScenarioRun.Execute(typeof(TeaP1LivingLiquidScenario), 0, 5, new ScenarioRunOptions
        {
            UserActionsEnabled = true,
            WriteArtifactsOnFailure = false,
            Probe = p =>
            {
                check = p.Game.LastRun!.Checks.LastOrDefault();
                // Far below what a party that keeps attacking does.
                if (dead > 0)
                    foreach (var role in PerRole.All.TakeLast(dead))
                        if (p.World.Party.Get(role) is { } weak && !weak.HasStatus(2911)) weak.AddStatus(2911, 200f);
                float? Hp(uint boss) => p.World.Children.OfType<SimEnemy>().FirstOrDefault(e => e.BNpcBaseId == boss && e is { IsActive: true, Dead: false })?.HpFraction;
                if (p.Time > 25f && Hp(BNpcBaseId.LivingLiquid) is { } liquid && Hp(BNpcBaseId.LiquidHand) is { } hand) gap = MathF.Max(gap, MathF.Abs(liquid - hand));
            },
        });
        return (run, check, gap);
    }

    [Test]
    public void AnAveragePartyKillsLivingLiquidWithItsHandCloseBehind()
    {
        var (run, check, gap) = LivingLiquid(dead: 0);
        Assert.Multiple(() =>
        {
            Assert.That(run.Passed, run.ToString);
            Assert.That(check, Is.Not.Null.And.Property(nameof(CheckResult.Met)).True);
            Assert.That(gap, Is.LessThanOrEqualTo(0.05f), "what Hand of Pain allows");
        });
    }

    [Test]
    public void APartyShortOnDamageGetsTheEnrage()
    {
        var (run, check, _) = LivingLiquid(dead: 5);
        Assert.Multiple(() =>
        {
            Assert.That(check, Is.Not.Null.And.Property(nameof(CheckResult.Met)).False);
            Assert.That(run.Deaths.Select(d => d.Role), Is.EquivalentTo(PerRole.All));
            Assert.That(run.Deaths, Has.All.Matches<Death>(d => d.ActionId == ActionId.CascadeEnrage && d.Time is > 141f and < 144f));
        });
    }

    [Test]
    public void AJobsNumbersFollowTheSync()
    {
        FakeGame.Install();
        Assert.Multiple(() =>
        {
            Assert.That(ActionDamage.Of((byte)JobId.Paladin, 80)!.Actions[9].Damage, Is.LessThan(ActionDamage.Of((byte)JobId.Paladin)!.Actions[9].Damage / 5));
            Assert.That(ActionDamage.Of((byte)JobId.Gunbreaker, 80)!.Actions[16137].Damage, Is.LessThan(ActionDamage.Of((byte)JobId.Gunbreaker)!.Actions[16137].Damage / 5));
            Assert.That(ActionDamage.Of((byte)JobId.BlueMage, 80), Is.Null, "counts as an average player");
            Assert.That(ActionDamage.Of((byte)JobId.Paladin, 100), Is.SameAs(ActionDamage.Of((byte)JobId.Paladin)));
        });
    }

    [TestCase(17u, (ushort)74, (ushort)3829)]
    [TestCase(3542u, (ushort)728, (ushort)2674)]
    [TestCase(44u, (ushort)89, (ushort)3832)]
    [TestCase(16161u, (ushort)1840, (ushort)2683)]
    public void AMitigationIsWhatItWasAtTheSyncedLevel(uint action, ushort before, ushort upgraded)
    {
        ScenarioRun.Execute(typeof(TeaP1LivingLiquidScenario), 0, 5, new ScenarioRunOptions
        {
            PlayerRole = PartyRole.MainTank,
            UserActionsEnabled = true,
            StopAt = 5f,
            WriteArtifactsOnFailure = false,
            Probe = p =>
            {
                if (!p.Crossed(3f)) return;
                var player = p.World.Party.Player!;
                JobActions.ApplyEffects(player, action, (ulong)player.GameObjectId, new Random(1));
                Assert.That((player.HasStatus(before), player.HasStatus(upgraded)), Is.EqualTo((true, false)));
            },
        });
    }
}
