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
using AnoMech.Scenarios.Tea.P1LivingLiquid;
using Dalamud.Game.Text;
using Dalamud.Plugin.Services;

namespace AnoMech.Tests;

public class BotFaultsTests
{
    // Enough slips that a few short runs are sure to have some that matter.
    private const float ManySlips = 10f;
    private const string Excuse = "Not your fault!";
    private const uint SyntheticActionId = 18864;
    private const uint OtherActionId = 18865;
    private static readonly Vector3 FarAway = new(1000f, 0f, 1000f);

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
        var step = 0;
        var castAt = -1f;
        var done = false;
        var aliveAfter = false;
        var excused = false;
        List<string> issues = [];
        SimPlayer? victim = null;
        PlaySynthetic(p =>
        {
            if (done) return;
            victim ??= p.World.Party.Player!;
            var culprit = (SimPartyNpc)p.World.Party.Get(PartyRole.CasterDps)!;
            if (castAt < 0)
            {
                if (!PlaceCulprit(p, victim, culprit, ref step, new Vector3(2.5f, 0f, 0f))) return;
                var action = Synthetic(SyntheticActionId, new KillsOnSight(victim, shortOfMitigation: spared), impactDelay: 0.5f);
                CastFromHelper(p, action, culprit);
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
        });
        Assert.That(done, Is.True);
        Assert.Multiple(() =>
        {
            Assert.That(aliveAfter, Is.EqualTo(spared), "the hit kills unless spared");
            Assert.That(issues.Any(line => line.Contains("(bot)")), Is.EqualTo(!spared), string.Join("; ", issues));
            Assert.That(excused, Is.EqualTo(!spared));
        });
    }

    // A synthetic cast aimed at the culprit: its circle covers the victim and anything else near the culprit.
    private static EnemyAction Synthetic(uint actionId, IEnemyActionEffect effect, float impactDelay = 0.5f, ITargetAdjustment? adjust = null, bool singleTarget = false)
        => new(actionId)
        {
            Cast = new() { CastSecondsOverride = 0f },
            Area = singleTarget
                ? new() { CastTypeOverride = CastType.SingleTarget }
                : new() { CastTypeOverride = CastType.Circle, Size = 3f, AdjustTargets = adjust },
            Effects = [effect],
            Timing = new() { ImpactDelay = impactDelay },
        };

    private static void CastFromHelper(ScenarioProbe p, EnemyAction action, SimCharacter target)
    {
        var caster = p.World.SpawnEnemy(new EnemySpawnConfig(BNpcBaseId: ScenarioSession.MarkHelperBNpcBase, Level: 1,
            EnemyList: EnemyListMode.Never, Visibility: SpawnVisibility.InvisibleHelper))!;
        caster.Cast(action, target);
    }

    // Orders the victim to stay put and the culprit far away, then moves the culprit `offset` from the
    // victim one frame before the cast; true on the frame to cast.
    private static bool PlaceCulprit(ScenarioProbe p, ISimPartyMember victim, SimPartyNpc culprit, ref int step, Vector3 offset)
    {
        if (step == 0)
        {
            p.World.StratWalks.Order(victim, 1f, new WalkOrder(victim.Position, 1000f) { LeaveBy = -100f });
            p.World.StratWalks.Order(culprit, 1f, new WalkOrder(FarAway, 1000f) { LeaveBy = -100f });
            step = 1;
            return false;
        }
        if (step == 1)
        {
            culprit.SetPosition(new Placement(victim.Position + offset, 0f));
            p.World.StratWalks.Order(victim, 1f, new WalkOrder(victim.Position, 1000f) { LeaveBy = -100f });
            p.World.StratWalks.Order(culprit, 1f, new WalkOrder(FarAway, 1000f) { LeaveBy = -100f });
            step = 2;
            return false;
        }
        if (step != 2) return false;
        step = 3;
        return true;
    }

    private static ScenarioRun PlaySynthetic(Action<ScenarioProbe> probe)
        => ScenarioRun.Execute(typeof(FruP1FatebreakerScenario), 0, 1, new ScenarioRunOptions
        {
            PlayerRole = PartyRole.MainTank,
            WriteArtifactsOnFailure = false,
            StopAt = 3f,
            Configure = c => c.BotMovement = BotMovement.Messy,
            Probe = p =>
            {
                p.World.BotHabits.MistakeShare = 0f;
                if (p.Time >= 0.2f) probe(p);
            },
        });

    private sealed class KillsOnSight(SimCharacter victim, SimCharacter? other = null, bool shortOfMitigation = false, bool byHeadcount = false, Action? prepare = null) : IEnemyActionEffect
    {
        public void Apply(EnemyActionContext ctx, IReadOnlyList<SimCharacter> hits)
        {
            prepare?.Invoke();
            ctx.Kill(victim, "test", shortOfMitigation: shortOfMitigation, byHeadcount: byHeadcount);
            if (other is not null) ctx.Kill(other, "test", shortOfMitigation: shortOfMitigation, byHeadcount: byHeadcount);
        }
    }

    // A tank who brought no mitigation shares the fault, so the bot's mistake does not excuse them.
    [Test]
    public void ATankShortOfMitigationIsNotExcused()
    {
        var phase = 0;
        var castAt = -1f;
        var done = false;
        string? fault = null;
        var excused = false;
        SimPlayer? victim = null;
        List<string> issues = [];
        PlaySynthetic(p =>
        {
            if (done) return;
            victim ??= p.World.Party.Player!;
            var culprit = (SimPartyNpc)p.World.Party.Get(PartyRole.CasterDps)!;
            var extra = (SimPartyNpc)p.World.Party.Get(PartyRole.MeleeDpsA)!;
            var place = victim.Position;
            if (phase == 0)
            {
                culprit.SetPosition(new Placement(place + new Vector3(1.5f, 0f, 0f), 0f));
                extra.SetPosition(new Placement(place + new Vector3(1.5f, 0f, -2.9f), 0f));
                p.World.StratWalks.Order(victim, 1f, new WalkOrder(place, 1000f) { LeaveBy = -100f });
                p.World.StratWalks.Order(culprit, 1f, new WalkOrder(place + new Vector3(1.5f, 0f, 20f), 30f) { LeaveBy = -100f });
                phase = 1;
                return;
            }
            if (phase == 1)
            {
                culprit.SetPosition(new Placement(place + new Vector3(1.5f, 0f, 0f), 0f));
                extra.SetPosition(new Placement(place + new Vector3(1.5f, 0f, -2.9f), 0f));
                p.World.StratWalks.Order(victim, 1f, new WalkOrder(place, 1000f) { LeaveBy = -100f });
                p.World.StratWalks.Order(culprit, 1f, new WalkOrder(place + new Vector3(1.5f, 0f, 20f), 60f) { LeaveBy = -100f });
                phase = 2;
                return;
            }
            if (phase == 2)
            {
                p.World.StratWalks.Order(victim, 1f, new WalkOrder(place, 1000f) { LeaveBy = -100f });
                p.World.StratWalks.Order(culprit, 1f, new WalkOrder(place + new Vector3(1.5f, 0f, 20f), 60f) { LeaveBy = -100f });
                var effect = new KillsOnSight(victim, shortOfMitigation: true, byHeadcount: true, prepare: () =>
                {
                    var spot = p.World.StratWalks.SpotOf(culprit.Role)!.Value;
                    var away = culprit.Position - spot;
                    away.Y = 0f;
                    away = away.LengthSquared() > 0f ? Vector3.Normalize(away) : new Vector3(0f, 0f, -1f);
                    var reach = Natives.Data.Action(SyntheticActionId)!.EffectRange - 0.1f;
                    extra.SetPosition(new Placement(culprit.Position + away * reach, 0f));
                    p.World.StratWalks.Order(extra, 1f, new WalkOrder(extra.Position, 1000f) { LeaveBy = -100f });
                });
                CastFromHelper(p, Synthetic(SyntheticActionId, effect, impactDelay: 0.5f), culprit);
                castAt = p.Time;
                phase = 3;
                return;
            }
            if (p.Time < castAt + 0.65f) return;
            issues = p.Game.LastRun!.Issues.Select(i => i.Description).ToList();
            excused = p.Game.LastRun.Excused;
            fault = issues.FirstOrDefault(line => line.Contains("(bot)"));
            done = true;
        });
        Assert.That(done, Is.True);
        Assert.Multiple(() =>
        {
            Assert.That(fault, Is.Not.Null, string.Join("; ", issues));
            Assert.That(fault, Does.Not.EndWith(Excuse));
            Assert.That(excused, Is.False);
        });
    }

    [Test]
    public void OnlyAWrongHeadcountMadeTheHitDeadly()
    {
        var wildEnough = Distribution.WildCharge(front: 1, min: 2, frontHit: Severity.Lethal);
        var wildTooFew = Distribution.WildCharge(front: 1, min: 2, frontHit: Severity.Lethal);
        Assert.Multiple(() =>
        {
            Assert.That(wildEnough.CountsHeads(2), Is.False, "enough in the wild charge");
            Assert.That(wildTooFew.CountsHeads(1), Is.True, "fewer than the wild charge needs");
            Assert.That(Distribution.Stack(4).CountsHeads(4), Is.False);
            Assert.That(Distribution.Stack(4).CountsHeads(3), Is.True);
            Assert.That(Distribution.ByHeadcount((1, Severity.Lethal)).CountsHeads(1), Is.True);
            Assert.That(Distribution.Exactly(2).CountsHeads(2), Is.False);
            Assert.That(Distribution.Exactly(2).CountsHeads(1), Is.True);
            Assert.That(Distribution.Each.CountsHeads(1), Is.False);
            Assert.That(Distribution.Falloff(5f).CountsHeads(1), Is.False);
        });
    }

    // A target only AdjustTargets added is outside the area itself, so a bot nearby is not named.
    [Test]
    public void ATargetOutsideTheAreaNamesNobody()
    {
        var step = 0;
        var castAt = -1f;
        var done = false;
        SimPlayer? victim = null;
        List<string> issues = [];
        var excused = false;
        PlaySynthetic(p =>
        {
            if (done) return;
            victim ??= p.World.Party.Player!;
            var culprit = (SimPartyNpc)p.World.Party.Get(PartyRole.CasterDps)!;
            if (castAt < 0)
            {
                if (!PlaceCulprit(p, victim, culprit, ref step, new Vector3(2.5f, 0f, 0f))) return;
                var other = (SimPartyNpc)p.World.Party.Get(PartyRole.RegenHealer)!;
                other.SetPosition(new Placement(victim.Position + new Vector3(0f, 0f, -9f), 0f));
                var action = Synthetic(SyntheticActionId,
                    new KillsOnSight(victim, other, byHeadcount: true),
                    adjust: Targets.Picked((_, hits) => [other, .. hits]));
                CastFromHelper(p, action, culprit);
                castAt = p.Time;
                return;
            }
            if (p.Time < castAt + 0.65f) return;
            issues = p.Game.LastRun!.Issues.Select(i => i.Description).ToList();
            excused = p.Game.LastRun.Excused;
            done = true;
        });
        Assert.That(done, Is.True);
        Assert.Multiple(() =>
        {
            Assert.That(issues.Where(line => line.Contains("(bot)")), Is.Empty, string.Join("; ", issues));
            Assert.That(excused, Is.False);
        });
    }

    // A hit judged before its ImpactDelay does not explain a different death in the meantime.
    [Test]
    public void AJudgedHitsFaultIsNotToldForAnotherActionsDeath()
    {
        var step = 0;
        var castAt = -1f;
        var otherDied = false;
        var done = false;
        var excused = false;
        SimPlayer? victim = null;
        List<string> issues = [];
        PlaySynthetic(p =>
        {
            if (done) return;
            victim ??= p.World.Party.Player!;
            var culprit = (SimPartyNpc)p.World.Party.Get(PartyRole.CasterDps)!;
            if (castAt < 0)
            {
                if (!PlaceCulprit(p, victim, culprit, ref step, new Vector3(2.5f, 0f, 0f))) return;
                var action = Synthetic(SyntheticActionId, new KillsOnSight(victim), impactDelay: 0.8f);
                CastFromHelper(p, action, culprit);
                castAt = p.Time;
                return;
            }
            if (!otherDied && p.Time >= castAt + 0.2f)
            {
                p.Game.Kill(victim, "later", actionId: OtherActionId);
                otherDied = !victim.IsAlive();
                return;
            }
            if (p.Time < castAt + 0.9f) return;
            issues = p.Game.LastRun!.Issues.Select(i => i.Description).ToList();
            excused = p.Game.LastRun.Excused;
            done = true;
        });
        Assert.That(done, Is.True);
        Assert.Multiple(() =>
        {
            Assert.That(otherDied, Is.True);
            Assert.That(issues.Where(line => line.Contains("(bot)")), Is.Empty, string.Join("; ", issues));
            Assert.That(excused, Is.False);
        });
    }

    // Two hits at once: the second hit's victims carry its own action id to the death it deals.
    [Test]
    public void ASimultaneousSecondHitKeepsItsOwnVictimAndAction()
    {
        var step = 0;
        var castAt = -1f;
        var done = false;
        var excused = false;
        SimPlayer? victim = null;
        List<string> issues = [];
        PlaySynthetic(p =>
        {
            if (done) return;
            victim ??= p.World.Party.Player!;
            var culprit = (SimPartyNpc)p.World.Party.Get(PartyRole.CasterDps)!;
            if (castAt < 0)
            {
                if (!PlaceCulprit(p, victim, culprit, ref step, new Vector3(2.5f, 0f, 0f))) return;
                CastFromHelper(p, Synthetic(SyntheticActionId, new KillsOnSight(victim), impactDelay: 0.8f), culprit);
                CastFromHelper(p, Synthetic(OtherActionId, new KillsOnSight(victim), impactDelay: 0.2f), culprit);
                castAt = p.Time;
                return;
            }
            if (p.Time < castAt + 0.3f) return;
            issues = p.Game.LastRun!.Issues.Select(i => i.Description).ToList();
            excused = p.Game.LastRun.Excused;
            done = true;
        });
        Assert.That(done, Is.True);
        var fault = issues.FirstOrDefault(line => line.Contains("(bot)"));
        Assert.Multiple(() =>
        {
            Assert.That(fault, Does.EndWith(Excuse), string.Join("; ", issues));
            Assert.That(excused, Is.True);
        });
    }

    // After a spare reopens judging, nobody is excused for what the blind window may have hidden.
    [Test]
    public void AfterASpareNoExcuseIsGivenForMeddling()
    {
        var phase = 0;
        var step = 0;
        var firstCastAt = -1f;
        var secondCastAt = -1f;
        var aliveAfterSpare = false;
        var done = false;
        var excused = false;
        string? fault = null;
        SimPlayer? victim = null;
        List<string> issues = [];
        PlaySynthetic(p =>
        {
            if (done) return;
            victim ??= p.World.Party.Player!;
            var culprit = (SimPartyNpc)p.World.Party.Get(PartyRole.CasterDps)!;
            if (phase == 0)
            {
                victim.AddStatus(409, 10f);
                CastFromHelper(p, Synthetic(SyntheticActionId, new KillsOnSight(victim, shortOfMitigation: true), impactDelay: 0.4f), victim);
                firstCastAt = p.Time;
                phase = 1;
                return;
            }
            if (phase == 1)
            {
                if (p.Time < firstCastAt + 0.55f) return;
                aliveAfterSpare = victim.IsAlive();
                phase = 2;
                return;
            }
            if (phase == 2)
            {
                if (!PlaceCulprit(p, victim, culprit, ref step, new Vector3(2.5f, 0f, 0f))) return;
                CastFromHelper(p, Synthetic(SyntheticActionId, new KillsOnSight(victim), impactDelay: 0.4f), culprit);
                secondCastAt = p.Time;
                phase = 3;
                return;
            }
            if (p.Time < secondCastAt + 0.55f) return;
            issues = p.Game.LastRun!.Issues.Select(i => i.Description).ToList();
            excused = p.Game.LastRun.Excused;
            fault = issues.FirstOrDefault(line => line.Contains("(bot)"));
            done = true;
        });
        Assert.That(done, Is.True);
        Assert.Multiple(() =>
        {
            Assert.That(aliveAfterSpare, Is.True);
            Assert.That(fault, Is.Not.Null, string.Join("; ", issues));
            Assert.That(fault, Does.Not.EndWith(Excuse));
            Assert.That(excused, Is.False);
        });
    }

    // A normal reaction to a walk order leaves the human behind on the way, not aside: it is no stray.
    [Test]
    public void AHumanWhoTakesTheirTimeOnAWalkOrderIsStillExcused()
    {
        var phase = 0;
        var step = 0;
        var delayedAt = -1f;
        var castAt = -1f;
        var home = Vector3.Zero;
        var done = false;
        var excused = false;
        string? fault = null;
        SimPlayer? victim = null;
        List<string> issues = [];
        PlaySynthetic(p =>
        {
            if (done) return;
            victim ??= p.World.Party.Player!;
            var culprit = (SimPartyNpc)p.World.Party.Get(PartyRole.CasterDps)!;
            if (phase == 0)
            {
                PlaceCulprit(p, victim, culprit, ref step, new Vector3(2.5f, 0f, 0f));
                home = victim.Position;
                p.World.StratWalks.Order(victim, 1f, new WalkOrder(home + new Vector3(0f, 0f, 20f), 10f) { LeaveBy = p.Time - 1f });
                p.World.BotFaults.Clear();
                p.World.BotFaults.Tick();
                delayedAt = p.Time;
                phase = 1;
                return;
            }
            if (phase == 1)
            {
                if (p.Time < delayedAt + 0.5f) return;
                victim.SetPosition(new Placement(home, 0f));
                p.World.StratWalks.Order(victim, 1f, new WalkOrder(home, 1000f) { LeaveBy = -100f });
                castAt = p.Time;
                step = 0;
                phase = 2;
                return;
            }
            if (phase == 2)
            {
                if (p.Time < castAt + 0.15f) return;
                if (!PlaceCulprit(p, victim, culprit, ref step, new Vector3(2.5f, 0f, 0f))) return;
                p.World.StratWalks.Order(victim, 1f, new WalkOrder(victim.Position, 1000f) { LeaveBy = -100f });
                CastFromHelper(p, Synthetic(SyntheticActionId, new KillsOnSight(victim), impactDelay: 0.5f), culprit);
                castAt = p.Time;
                phase = 3;
                return;
            }
            if (p.Time < castAt + 0.65f) return;
            issues = p.Game.LastRun!.Issues.Select(i => i.Description).ToList();
            excused = p.Game.LastRun.Excused;
            fault = issues.FirstOrDefault(line => line.Contains("(bot)"));
            done = true;
        });
        Assert.That(done, Is.True);
        Assert.Multiple(() =>
        {
            Assert.That(fault, Is.Not.Null, string.Join("; ", issues));
            Assert.That(fault, Does.EndWith(Excuse), string.Join("; ", issues));
            Assert.That(excused, Is.True);
        });
    }

    // A human tank clipped only because a bot stood wrong is not one who was meant to take the hit.
    [Test]
    public void AHumanShortOfMitigationOnlyClippedByABotIsExcused()
    {
        var phase = 0;
        var step = 0;
        var movedAt = -1f;
        var castAt = -1f;
        var done = false;
        var excused = false;
        string? fault = null;
        SimPlayer? victim = null;
        List<string> issues = [];
        PlaySynthetic(p =>
        {
            if (done) return;
            victim ??= p.World.Party.Player!;
            var culprit = (SimPartyNpc)p.World.Party.Get(PartyRole.CasterDps)!;
            if (phase == 0)
            {
                if (!PlaceCulprit(p, victim, culprit, ref step, new Vector3(2.5f, 0f, 0f))) return;
                p.World.StratWalks.Order(culprit, 1f, new WalkOrder(FarAway, 1000f) { LeaveBy = -100f });
                movedAt = p.Time;
                phase = 1;
                return;
            }
            if (phase == 1)
            {
                if (p.Time < movedAt + 0.1f) return;
                CastFromHelper(p, Synthetic(SyntheticActionId, new KillsOnSight(victim, shortOfMitigation: true, byHeadcount: true), impactDelay: 0.5f), culprit);
                castAt = p.Time;
                phase = 2;
                return;
            }
            if (p.Time < castAt + 0.65f) return;
            issues = p.Game.LastRun!.Issues.Select(i => i.Description).ToList();
            excused = p.Game.LastRun.Excused;
            fault = issues.FirstOrDefault(line => line.Contains("(bot)"));
            done = true;
        });
        Assert.That(done, Is.True);
        Assert.Multiple(() =>
        {
            Assert.That(fault, Is.Not.Null, string.Join("; ", issues));
            Assert.That(fault, Does.EndWith(Excuse), string.Join("; ", issues));
            Assert.That(excused, Is.True);
        });
    }

    // A second simultaneous hit with nobody to blame is not the first hit's bot's doing.
    [Test]
    public void ASimultaneousSecondHitWithNoCulpritIsToldForNobody()
    {
        var step = 0;
        var castAt = -1f;
        var done = false;
        var excused = false;
        SimPlayer? victim = null;
        List<string> issues = [];
        PlaySynthetic(p =>
        {
            if (done) return;
            victim ??= p.World.Party.Player!;
            var culprit = (SimPartyNpc)p.World.Party.Get(PartyRole.CasterDps)!;
            var other = (SimPartyNpc)p.World.Party.Get(PartyRole.RegenHealer)!;
            if (castAt < 0)
            {
                if (!PlaceCulprit(p, victim, culprit, ref step, new Vector3(2.5f, 0f, 0f))) return;
                CastFromHelper(p, Synthetic(SyntheticActionId, new KillsOnSight(victim), impactDelay: 0.8f), culprit);
                CastFromHelper(p, Synthetic(OtherActionId, new KillsOnSight(other), impactDelay: 0.2f, singleTarget: true), other);
                castAt = p.Time;
                return;
            }
            if (p.Time < castAt + 0.3f) return;
            issues = p.Game.LastRun!.Issues.Select(i => i.Description).ToList();
            excused = p.Game.LastRun.Excused;
            done = true;
        });
        Assert.That(done, Is.True);
        Assert.Multiple(() =>
        {
            Assert.That(issues.Where(line => line.Contains("(bot)")), Is.Empty, string.Join("; ", issues));
            Assert.That(excused, Is.False);
        });
    }

    // A human who briefly left the strat's way and came back may have baited it.
    [Test]
    public void AHumanWhoStrayedAndCameBackIsNotExcused()
    {
        const float SampleFor = 0.35f;
        var phase = 0;
        var step = 0;
        var straySince = -1f;
        var returnedAt = -1f;
        var castAt = -1f;
        var done = false;
        var excused = false;
        string? fault = null;
        var home = Vector3.Zero;
        SimPlayer? victim = null;
        List<string> issues = [];
        PlaySynthetic(p =>
        {
            if (done) return;
            victim ??= p.World.Party.Player!;
            var culprit = (SimPartyNpc)p.World.Party.Get(PartyRole.CasterDps)!;
            if (phase == 0)
            {
                PlaceCulprit(p, victim, culprit, ref step, new Vector3(2.5f, 0f, 0f));
                home = victim.Position;
                victim.SetPosition(new Placement(home + new Vector3(5f, 0f, 0f), 0f));
                // Teleporting loses its spot; order it home so the strat's way is still known.
                p.World.StratWalks.Order(victim, 1f, new WalkOrder(home, 1000f) { LeaveBy = -100f });
                straySince = p.Time;
                phase = 1;
                return;
            }
            if (phase == 1)
            {
                if (p.Time < straySince + SampleFor) return;
                victim.SetPosition(new Placement(home, 0f));
                returnedAt = p.Time;
                phase = 2;
                return;
            }
            if (phase == 2)
            {
                if (p.Time < returnedAt + 0.15f) return;
                phase = 3;
                return;
            }
            if (phase == 3)
            {
                if (!PlaceCulprit(p, victim, culprit, ref step, new Vector3(2.5f, 0f, 0f))) return;
                CastFromHelper(p, Synthetic(SyntheticActionId, new KillsOnSight(victim), impactDelay: 0.5f), culprit);
                castAt = p.Time;
                phase = 4;
                return;
            }
            if (p.Time < castAt + 0.65f) return;
            issues = p.Game.LastRun!.Issues.Select(i => i.Description).ToList();
            excused = p.Game.LastRun.Excused;
            fault = issues.FirstOrDefault(line => line.Contains("(bot)"));
            done = true;
        });
        Assert.That(done, Is.True);
        Assert.Multiple(() =>
        {
            Assert.That(fault, Is.Not.Null, string.Join("; ", issues));
            Assert.That(fault, Does.Not.EndWith(Excuse));
            Assert.That(excused, Is.False);
        });
    }

    // A bot's mistake that kills the player too is still not the player's fault.
    [TestCase(typeof(FruP5ParadiseRegainedScenario), 50)]
    [TestCase(typeof(FruP5ParadiseRegainedScenario), 102)]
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
