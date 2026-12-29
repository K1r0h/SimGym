using System.Numerics;
using System.Reflection;
using AnoMech.Core.Game.Ai;
using AnoMech.Core.Game.Party;
using AnoMech.Core.SimObjects;
using AnoMech.Scenarios.Fru.P1Fatebreaker;
using AnoMech.Scenarios.Fru.P5FulgentBlade;
using AnoMech.Scenarios.Fru.P5ParadiseRegained;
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
