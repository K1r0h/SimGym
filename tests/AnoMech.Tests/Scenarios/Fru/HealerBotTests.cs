using System.Numerics;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Party;
using AnoMech.Core.SimObjects;
using AnoMech.Core.UserActions;
using AnoMech.Scenarios;
using AnoMech.Scenarios.Fru.P1Fatebreaker;
using AnoMech.Scenarios.Tea.P1LivingLiquid;

namespace AnoMech.Tests;

public class HealerBotTests
{
    private const float Frame = ScenarioRun.FrameSeconds;

    [Test]
    public void HumanTankEatingCyclonicBreakIsHealedAboveEightyPercent()
    {
        uint maxHp = 0;
        var droppedBelow80 = false;
        float? droppedAt = null;
        float? recoveredAt = null;
        var run = ScenarioRun.Execute(typeof(FruP1FullScenario), 0, 3, new ScenarioRunOptions
        {
            PlayerRole = PartyRole.OffTank,
            WriteArtifactsOnFailure = false,
            StopAt = 22f,
            Probe = p =>
            {
                // Human tank during both opener hits (no mitigation pressed); strat handles dodge steps between cones.
                p.World.HealerBot.Mitigates = false;
                DebugBotControl.Enabled = !(p.Time is >= 11.8f and <= 12.15f || p.Time is >= 14.12f and <= 14.25f);
                if (p.Member(PartyRole.OffTank) is not { Health: { } health }) return;
                maxHp = health.MaxHp;
                var ratio = (float)health.Hp / health.MaxHp;
                if (p.Time >= 12f && !droppedBelow80 && ratio < 0.80f)
                {
                    droppedBelow80 = true;
                    droppedAt = p.Time;
                }
                else if (droppedBelow80 && recoveredAt is null && ratio >= 0.80f)
                {
                    recoveredAt = p.Time;
                }
            },
        });
        Assert.Multiple(() =>
        {
            Assert.That(run.Failure, Is.Null);
            Assert.That(run.Deaths, Is.Empty, run.ToString);
            Assert.That(maxHp, Is.EqualTo(DoppelHealth.TankMaxHealth));
            Assert.That(droppedBelow80, Is.True, "unmitigated opener drops the human tank below 80% HP");
            Assert.That(recoveredAt, Is.Not.Null, "healer bots raise the tank back above 80% HP");
            Assert.That(recoveredAt - droppedAt, Is.LessThanOrEqualTo(6f), "recovered within 6 seconds");
        });
    }

    [Test]
    public void WithBotDisabledTankHpStaysLow()
    {
        uint maxHp = 0;
        uint hpAtEnd = 0;
        var run = ScenarioRun.Execute(typeof(FruP1FullScenario), 0, 3, new ScenarioRunOptions
        {
            PlayerRole = PartyRole.OffTank,
            WriteArtifactsOnFailure = false,
            StopAt = 22f,
            Probe = p =>
            {
                p.World.HealerBot.Mitigates = false;
                DebugBotControl.Enabled = !(p.Time is >= 11.8f and <= 12.15f || p.Time is >= 14.12f and <= 14.25f);
                p.Game.GodMode = true;
                p.World.HealerBot.Enabled = false;
                if (p.Member(PartyRole.OffTank) is not { Health: { } health }) return;
                maxHp = health.MaxHp;
                hpAtEnd = health.Hp;
            },
        });
        Assert.Multiple(() =>
        {
            Assert.That(run.Failure, Is.Null);
            Assert.That(maxHp, Is.EqualTo(DoppelHealth.TankMaxHealth));
            Assert.That((float)hpAtEnd / maxHp, Is.LessThan(0.75f), "without HealerBot the tank stays low");
        });
    }

    [TestCase(PartyRole.OffTank)]
    [TestCase(PartyRole.RegenHealer)]
    [TestCase(PartyRole.ShieldHealer)]
    public void FullP1CompletesCleanlyAndEventQueueDrains(PartyRole playerRole)
    {
        var run = ScenarioRun.Execute(typeof(FruP1FullScenario), 0, 1, new ScenarioRunOptions
        {
            PlayerRole = playerRole,
            WriteArtifactsOnFailure = false,
        });
        Assert.That(run.Passed, Is.True, run.ToString);
    }

    [TestCase(JobId.WhiteMage)]
    [TestCase(JobId.Astrologian)]
    [TestCase(JobId.Scholar)]
    [TestCase(JobId.Sage)]
    public void EveryHealerJobHealsLowestTargetAndResetsOnClearRunState(JobId healerJob)
    {
        var fake = FakeGame.Install();
        fake.UserActions.Enabled = true;
        DebugBotControl.Enabled = false;
        fake.BattleCharas.Player.MaxHealth = DoppelHealth.TankMaxHealth;
        fake.BattleCharas.Player.Health = DoppelHealth.TankMaxHealth;
        DalamudServices.Install(nameof(Plugin.Log), TraceLog.Create(() => 0f));
        DalamudServices.Install(nameof(Plugin.Config), new Configuration { PullCountdownSeconds = 0, RealHealth = true });
        var game = new Game();
        DalamudServices.Install(nameof(Plugin.Game), game);
        try
        {
            var scenario = game.Catalog.Scenarios.Single(s => s.GetType() == typeof(FruP1FatebreakerScenario));
            game.ZoneIn(scenario.Phase.Zone, SessionMode.Local);
            game.StartScenario(new RunScenarioParams(scenario, new SingleHealerParty(healerJob), null, 0, 1));
            for (var i = 0; i < 60 && !game.World.Children.OfType<SimEnemy>().Any(e => e.IsActive); i++) fake.Frame(Frame, game.Tick);
            foreach (var member in game.World.Party.ActiveMembers()) member.SetPosition(Vector3.Zero);

            var tank = game.Player!;
            tank.TakeDamage(110_000);
            var afterHit = tank.Health!.Hp;
            for (var t = 0f; t < 4.5f; t += Frame) fake.Frame(Frame, game.Tick);
            Assert.That(tank.Health.Hp, Is.GreaterThan((uint)(tank.Health.MaxHp * 0.80f)), $"{healerJob} raised tank above 80% from {afterHit}");

            game.World.HealerBot.ClearRunState();
            tank.TakeDamage(110_000);
            for (var t = 0f; t < 4.5f; t += Frame) fake.Frame(Frame, game.Tick);
            Assert.That(tank.Health.Hp, Is.GreaterThan((uint)(tank.Health.MaxHp * 0.75f)), $"{healerJob} healed again after ClearRunState");
        }
        finally
        {
            game.Dispose();
        }
    }

    [Test]
    public void RealHealthIsOnByDefaultAndOffInAFightWithoutNumbersOrWhenKilled()
    {
        Assert.That(new Configuration().RealHealth, Is.True, "RealHealth defaults on for local");

        bool? fruHealthEnabled = null;
        bool? fruHealthActive = null;
        bool? fruHasPool = null;
        var fruRun = ScenarioRun.Execute(typeof(FruP1FatebreakerScenario), 0, 1, new ScenarioRunOptions
        {
            PlayerRole = PartyRole.OffTank,
            StopAt = 2f,
            WriteArtifactsOnFailure = false,
            Probe = p =>
            {
                fruHealthEnabled = p.World.Health.Enabled;
                fruHealthActive = p.World.Health.Active;
                fruHasPool = p.Member(PartyRole.OffTank)?.Health is not null;
            },
        });

        bool? plainHealthEnabled = null;
        bool? plainHealthActive = null;
        bool? plainHasPool = null;
        bool? plainHealerBot = null;
        var plainRun = ScenarioRun.Execute(typeof(Scenarios.Uwu.P3TitanGaols.UwuP3TitanGaolsScenario), 0, 1, new ScenarioRunOptions
        {
            PlayerRole = PartyRole.OffTank,
            StopAt = 2f,
            WriteArtifactsOnFailure = false,
            Probe = p =>
            {
                plainHealthEnabled = p.World.Health.Enabled;
                plainHealthActive = p.World.Health.Active;
                plainHasPool = p.Member(PartyRole.OffTank)?.Health is not null;
                plainHealerBot = p.World.HealerBot.Enabled;
            },
        });

        bool? killedHealthActive = null;
        bool? killedHasPool = null;
        var killedRun = ScenarioRun.Execute(typeof(FruP1FatebreakerScenario), 0, 1, new ScenarioRunOptions
        {
            PlayerRole = PartyRole.OffTank,
            StopAt = 2f,
            WriteArtifactsOnFailure = false,
            Configure = c => c.RealHealth = false,
            Probe = p =>
            {
                killedHealthActive = p.World.Health.Active;
                killedHasPool = p.Member(PartyRole.OffTank)?.Health is not null;
            },
        });

        Assert.Multiple(() =>
        {
            Assert.That(fruRun.Failure, Is.Null);
            Assert.That(fruHealthEnabled, Is.True);
            Assert.That(fruHealthActive, Is.True);
            Assert.That(fruHasPool, Is.True);
            Assert.That(plainRun.Failure, Is.Null);
            Assert.That(plainHealthEnabled, Is.False);
            Assert.That(plainHealthActive, Is.False);
            Assert.That(plainHasPool, Is.False);
            Assert.That(plainHealerBot, Is.False);
            Assert.That(killedRun.Failure, Is.Null);
            Assert.That(killedHealthActive, Is.False);
            Assert.That(killedHasPool, Is.False);
        });
    }

    private sealed class SingleHealerParty(JobId healerJob) : IPartyProvider
    {
        public IReadOnlyList<PartySlot?> Roster(uint playerJob)
            => Enum.GetValues<PartyRole>()
                .Select(role => role switch
                {
                    PartyRole.OffTank => (PartySlot?)new PlayerSlot(),
                    PartyRole.RegenHealer => new BotSlot(PartyPresets.Standard[(int)role] with { ClassJob = (byte)healerJob }),
                    PartyRole.ShieldHealer => new BotSlot(PartyPresets.Standard[(int)role] with { ClassJob = (byte)JobId.Monk }),
                    _ => new BotSlot(PartyPresets.Standard[(int)role]),
                })
                .ToList();
    }
}
