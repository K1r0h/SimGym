using System.Numerics;
using System.Reflection;
using AnoMech.Core.EnemyActions;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Ai;
using AnoMech.Core.Game.Motion;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.SimObjects;
using AnoMech.Scenarios;
using AnoMech.Scenarios.Fru.P1Fatebreaker;
using AnoMech.Scenarios.Fru.P5FulgentBlade;
using AnoMech.Scenarios.Fru.P5ParadiseRegained;
using AnoMech.Scenarios.Fru.P2DiamondDust;
using AnoMech.Scenarios.Tea.P1LivingLiquid;
using Dalamud.Game.Text;
using Dalamud.Plugin.Services;

namespace AnoMech.Tests;

public class BotFaultsTests
{
    // Enough slips that a few short runs are sure to have some that matter.
    private const float ManySlips = 10f;
    private const string Excuse = "Not your fault!";

    private sealed record Told(ScenarioRun Run, List<string> Toasts, List<string> Chat)
    {
        public string? Fault => Chat.FirstOrDefault(line => line.Contains("(bot)") && !line.Contains("Run failed"));
    }

    private static Told Play(Type scenario, int seed, BotMovement level = BotMovement.Messy, float slips = ManySlips, PartyRole? spared = null,
        Action<ScenarioProbe>? probe = null)
    {
        var toasts = Recorder<IToastGui>.Install(nameof(Plugin.ToastGui));
        var chat = Recorder<IChatGui>.Install(nameof(Plugin.ChatGui));
        try
        {
            var run = ScenarioRun.Execute(scenario, 0, seed, new ScenarioRunOptions
            {
                WriteArtifactsOnFailure = false,
                Configure = c => c.BotMovement = level,
                Probe = p =>
                {
                    p.World.BotHabits.MistakeShare = slips;
                    p.World.BotHabits.Spares = role => role == spared;
                    probe?.Invoke(p);
                },
            });
            Assert.That(run.Failure, Is.Null);
            return new(run, toasts, chat);
        }
        finally
        {
            new DalamudServices().InstallNullServices();
        }
    }

    // The same run with that one bot doing as the strat says must not see the same death.
    [TestCase(typeof(FruP1FatebreakerScenario))]
    [TestCase(typeof(FruP5FulgentBladeScenario))]
    [TestCase(typeof(TeaP1LivingLiquidScenario))]
    public void TheBotItNamesIsTheOneThatDidIt(Type scenario)
    {
        var named = 0;
        for (var seed = 1; seed <= 15; seed++)
        {
            var told = Play(scenario, seed);
            if (told.Fault is not { } fault) continue;
            named++;
            var bot = (PartyRole)Array.FindIndex(PartyPresets.Standard, preset => fault.Contains($"] {preset.Name} (bot) "));
            Assert.That(bot, Is.Not.EqualTo(told.Run.PlayerRole), fault);
            var first = told.Run.Deaths[0];
            var without = Play(scenario, seed, spared: bot).Run.Deaths.FirstOrDefault();
            Assert.That(without is null || MathF.Abs(without.Time - first.Time) > 0.1f || without.Cause != first.Cause || without.Role != first.Role, $"seed {seed}: {fault}\n{told.Run}");
        }
        Assert.That(named, Is.Positive);
    }

    // A tank spared by Holmgang did not die, so the fault remembered for it is not told for a later death.
    [TestCase(true)]
    [TestCase(false)]
    public void ASparedTanksFaultIsNotToldForALaterDeath(bool spared)
    {
        const uint SingleTargetAction = 18864;
        var step = 0;
        var castAt = -1f;
        var done = false;
        var aliveAfter = false;
        var excused = false;
        List<string> issues = [];
        SimPlayer? victim = null;
        var far = Vector3.Zero;
        ScenarioRun.Execute(typeof(FruP1FatebreakerScenario), 0, 1, new ScenarioRunOptions
        {
            PlayerRole = PartyRole.MainTank,
            WriteArtifactsOnFailure = false,
            StopAt = 3f,
            Configure = c => c.BotMovement = BotMovement.Messy,
            Probe = p =>
            {
                p.World.BotHabits.MistakeShare = 0f;
                if (done || p.Time < 0.2f) return;
                victim ??= p.World.Party.Player!;
                var culprit = (SimPartyNpc)p.World.Party.Get(PartyRole.CasterDps)!;
                if (step == 0)
                {
                    far = new Vector3(1000f, 0f, 1000f);
                    p.World.StratWalks.Order(victim, 1f, new WalkOrder(victim.Position, 1000f) { LeaveBy = -100f });
                    p.World.StratWalks.Order(culprit, 1f, new WalkOrder(far, 1000f) { LeaveBy = -100f });
                    step = 1;
                    return;
                }
                if (step == 1)
                {
                    // Teleporting loses its spot; set the spot again after it, one frame before the hit.
                    culprit.SetPosition(new Placement(victim.Position + new Vector3(2.5f, 0f, 0f), 0f));
                    p.World.StratWalks.Order(victim, 1f, new WalkOrder(victim.Position, 1000f) { LeaveBy = -100f });
                    p.World.StratWalks.Order(culprit, 1f, new WalkOrder(far, 1000f) { LeaveBy = -100f });
                    step = 2;
                    return;
                }
                if (castAt < 0)
                {
                    var caster = p.World.SpawnEnemy(new EnemySpawnConfig(BNpcBaseId: ScenarioSession.MarkHelperBNpcBase, Level: 1,
                        EnemyList: EnemyListMode.Never, Visibility: SpawnVisibility.InvisibleHelper))!;
                    caster.Cast(new EnemyAction(SingleTargetAction)
                    {
                        Cast = new() { CastSecondsOverride = 0f },
                        Area = new() { CastTypeOverride = CastType.Circle, Size = 3f },
                        Effects = [new KillsOnSight(victim)],
                        Timing = new() { ImpactDelay = 0.5f },
                    }, culprit);
                    castAt = p.Time;
                    if (spared) victim.AddStatus(409, 10f);
                    return;
                }
                if (p.Time < castAt + 0.65f) return;
                aliveAfter = victim.IsAlive();
                if (spared && aliveAfter) p.Game.Kill(victim, "later");
                issues = p.Game.LastRun!.Issues.Select(i => i.Description).ToList();
                excused = p.Game.LastRun.Excused;
                done = true;
            },
        });
        Assert.That(done, Is.True);
        Assert.Multiple(() =>
        {
            Assert.That(aliveAfter, Is.EqualTo(spared), "the hit kills unless spared");
            Assert.That(issues.Any(line => line.Contains("(bot)")), Is.EqualTo(!spared), string.Join("; ", issues));
            Assert.That(excused, Is.EqualTo(!spared));
        });
    }

    private sealed class KillsOnSight(SimCharacter victim) : IEnemyActionEffect
    {
        public void Apply(EnemyActionContext ctx, IReadOnlyList<SimCharacter> hits) => ctx.Kill(victim, "test", shortOfMitigation: true);
    }

    // A bot's mistake that kills the player too is still not the player's fault.
    [TestCase(typeof(FruP2DiamondDustScenario), 32)]
    [TestCase(typeof(FruP5ParadiseRegainedScenario), 50)]
    public void APlayerKilledByABotIsExcused(Type scenario, int seed)
    {
        var told = Play(scenario, seed);
        Assert.That(told.Run.Deaths[0].Role, Is.EqualTo(told.Run.PlayerRole), told.Run.ToString());
        Assert.That(told.Fault, Does.EndWith(Excuse), told.Run.ToString());
        var bot = (PartyRole)Array.FindIndex(PartyPresets.Standard, preset => told.Fault!.Contains($"] {preset.Name} (bot) "));
        var first = told.Run.Deaths[0];
        var without = Play(scenario, seed, spared: bot).Run.Deaths.FirstOrDefault();
        Assert.That(without is null || MathF.Abs(without.Time - first.Time) > 0.1f || without.Cause != first.Cause || without.Role != first.Role, $"seed {seed}: {told.Fault}\n{told.Run}");
    }

    [Test]
    public void ItIsSaidOnceWithTheFirstDeathAndAgainAtTheEnd()
    {
        var told = Enumerable.Range(1, 30).Select(seed => Play(typeof(FruP5ParadiseRegainedScenario), seed)).First(t => t.Fault?.EndsWith(Excuse) == true);
        var fault = told.Fault!["[SimGym] ".Length..];
        Assert.Multiple(() =>
        {
            Assert.That(fault, Does.Match(@"^[\w ]+ \(bot\) (went to the wrong spot|moved too late|moved too early|stood off its spot)\. Not your fault!$"));
            Assert.That(told.Toasts, Has.Count.EqualTo(1));
            Assert.That(told.Toasts[0], Does.Match($@"^[\w ]+ died: [^(]+\. {System.Text.RegularExpressions.Regex.Escape(fault)}$"));
            Assert.That(told.Chat.Count(line => line == $"[SimGym] {fault}"), Is.EqualTo(1));
            Assert.That(told.Chat[^1], Does.StartWith($"[SimGym] Run failed: {fault}"));
        });
    }

    [TestCase(BotMovement.Perfect)]
    [TestCase(BotMovement.Human)]
    [TestCase(BotMovement.Messy)]
    public void NothingIsSaidWhileNobodyDies(BotMovement level)
    {
        var clean = Enumerable.Range(1, 6).Select(seed => Play(typeof(FruP1FallOfFaithScenario), seed, level, slips: 1f)).Where(told => told.Run.Deaths.Count == 0).ToList();
        Assert.That(clean, Is.Not.Empty);
        Assert.That(clean.SelectMany(told => told.Chat.Concat(told.Toasts)).Where(line => line.Contains("(bot)")), Is.Empty);
    }

    // The bots go wrong here too, but a player who does nothing the strat asks has a part in it.
    [TestCase(typeof(FruP1FallOfFaithScenario))]
    [TestCase(typeof(FruP5ParadiseRegainedScenario))]
    [TestCase(typeof(TeaP1LivingLiquidScenario))]
    public void APlayerWhoStandsWrongIsNeverExcused(Type scenario)
    {
        for (var seed = 1; seed <= 8; seed++)
        {
            var told = Play(scenario, seed, probe: _ => DebugBotControl.Enabled = false);
            Assert.That(told.Run.Deaths, Is.Not.Empty);
            Assert.That(told.Chat.Concat(told.Toasts).Where(line => line.Contains(Excuse)), Is.Empty, $"seed {seed}: {told.Run}");
        }
    }

    // Wherever the player's own mistake kills them, a bot's in the same run doesn't hide it.
    [Test]
    public void ThePlayersOwnDeathIsTheirs()
    {
        for (var seed = 1; seed <= 8; seed++)
        {
            var told = Play(typeof(FruP1FallOfFaithScenario), seed, slips: 0f, probe: p =>
            {
                if (p.Crossed(3f)) p.World.Party.Player!.SetPosition(new Vector3(0f, 0f, 30f));
            });
            Assert.That(told.Run.Deaths[0].Role, Is.EqualTo(told.Run.PlayerRole));
            Assert.That(told.Fault, Is.Null);
        }
    }

    // What a Dalamud service was asked to show.
    public class Recorder<T> : DispatchProxy where T : class
    {
        private readonly List<string> lines = [];

        internal static List<string> Install(string service)
        {
            var proxy = Create<T, Recorder<T>>();
            DalamudServices.Install(service, proxy);
            return ((Recorder<T>)(object)proxy).lines;
        }

        protected override object? Invoke(MethodInfo? method, object?[]? args)
        {
            if (args is [XivChatEntry entry, ..]) lines.Add(entry.Message.TextValue);
            else if (args is [string text, ..]) lines.Add(text);
            return null;
        }
    }
}
