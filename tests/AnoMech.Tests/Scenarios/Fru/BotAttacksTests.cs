using System.Globalization;
using System.Numerics;
using System.Text.RegularExpressions;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Ai;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.SimObjects;
using AnoMech.Core.UserActions;
using AnoMech.Scenarios;
using AnoMech.Scenarios.Fru;
using AnoMech.Scenarios.Tea;
using AnoMech.Scenarios.Fru.P1Fatebreaker;
using AnoMech.Scenarios.Fru.P3Oracle;

namespace AnoMech.Tests;

public class BotAttacksTests
{
    private const uint Ability = 4;

    private sealed record Shown(float Time, string Kind, uint Action, PartyRole Role, SimPartyNpc Bot, float Gap)
    {
        public bool IsCast => Kind == FakeBattleChara.ShownCast;
        public bool IsPress => Kind == FakeBattleChara.ShownAbility;
        public bool IsDrop => Kind == FakeBattleChara.ShownCastDropped;
        public ActionRow Row => Natives.Data.Action(Action)!;
        public bool IsRound => IsPress && Row.ActionCategory != Ability;
        public JobRotation Rotation => JobRotations.Of(Bot.ClassJob)!;
    }

    private static List<Dictionary<string, string>> Rows => ((FakeBattleCharas)Natives.BattleCharas).Timeline.Rows.ToList();
    private static bool CanBeHit(SimEnemy enemy) => enemy is { Targetable: true, IsActive: true, Dead: false, SpawnConfig.IsHostile: true };
    // Yalms from a bot to the nearest enemy it may hit, edge to edge.
    private static float Gap(SimWorld world, SimPartyNpc bot)
        => world.Children.OfType<SimEnemy>().Where(CanBeHit)
            .Select(e => Vector2.Distance(new(e.Position.X, e.Position.Z), new(bot.Position.X, bot.Position.Z)) - e.HitboxRadius - bot.HitboxRadius)
            .DefaultIfEmpty(float.PositiveInfinity).Min();

    // Everything the bots were shown doing, with where they stood on that frame. The player sits in the off tank's seat unless told otherwise.
    private static (ScenarioRun Run, List<Shown> Shown) Play(Type scenario, int seed = 1, BotMovement level = BotMovement.Perfect, float? stopAt = null,
        Action<ScenarioProbe>? probe = null, Action<Configuration>? configure = null, PartyRole player = PartyRole.OffTank)
    {
        var shown = new List<Shown>();
        var read = 0;
        var run = ScenarioRun.Execute(scenario, 0, seed, new ScenarioRunOptions
        {
            PlayerRole = player,
            StopAt = stopAt,
            WriteArtifactsOnFailure = false,
            Configure = c => { c.BotMovement = level; configure?.Invoke(c); },
            Probe = p =>
            {
                var rows = ((FakeBattleCharas)Natives.BattleCharas).Timeline.Rows;
                for (; read < rows.Count; read++)
                {
                    var row = rows[read];
                    if (!row["kind"].StartsWith("shown_")) continue;
                    var bot = PerRole.All.Select(p.World.Party.Get).OfType<SimPartyNpc>().Single(b => b.EntityId.ToString("X8") == row["actor"]);
                    var action = row["kind"] == FakeBattleChara.ShownCastDropped ? 0 : uint.Parse(row["id"], CultureInfo.InvariantCulture);
                    shown.Add(new(p.Time, row["kind"], action, bot.Role, bot, Gap(p.World, bot)));
                }
                probe?.Invoke(p);
            },
        });
        return (run, shown);
    }

    [Test]
    public void EveryBotKeepsAttacking([Values(BotMovement.Perfect, BotMovement.Human)] BotMovement level, [Values(PartyRole.OffTank, PartyRole.MainTank)] PartyRole player)
    {
        var up = new float[8];
        var (run, shown) = Play(typeof(FruFullPullScenario), level: level, player: player, probe: p =>
        {
            if (!p.World.Children.OfType<SimEnemy>().Any(CanBeHit)) return;
            foreach (var role in PerRole.All)
                if (p.World.Party.Get(role) is SimPartyNpc { CanAttack: true }) up[(int)role] += ScenarioRun.FrameSeconds;
        });
        Assert.That(run.Passed, run.ToString);
        Assert.Multiple(() =>
        {
            foreach (var role in PerRole.All.Where(role => role != player))
            {
                var own = shown.Where(s => s.Role == role).ToList();
                var rounds = own.Count(s => s.IsRound);
                var share = rounds * own[0].Rotation.Gcd / up[(int)role];
                TestContext.Out.WriteLine($"{role}: {rounds} rounds, {share:P0} of the time, {own.Count(s => s.IsPress) - rounds} weaves, {own.Count(s => s.IsCast)} casts, {own.Count(s => s.IsDrop)} dropped");
                Assert.That(share, Is.InRange(0.75f, 1.01f), $"{role}");
                Assert.That(own.Count(s => s.IsPress && !s.IsRound), Is.GreaterThan(20), $"{role} weaves");
                // The healers let go of some for their planned mitigation, and to heal where damage has its real numbers.
                var few = role is PartyRole.RegenHealer or PartyRole.ShieldHealer ? 0.18f : 0.08f;
                Assert.That(own.Count(s => s.IsDrop), Is.LessThanOrEqualTo(own.Count(s => s.IsCast) * few), $"{role} drops few casts");
            }
            Assert.That(shown.Any(s => s.Role == player), Is.False);
        });
    }

    [TestCase(BotMovement.Perfect)]
    [TestCase(BotMovement.Human)]
    [TestCase(BotMovement.Messy)]
    public void PressesAreSpacedAsAPlayersAre(BotMovement level)
    {
        var (_, shown) = Play(typeof(FruFullPullScenario), level: level);
        Assert.Multiple(() =>
        {
            foreach (var bot in shown.GroupBy(s => s.Role))
            {
                Shown? casting = null;
                var afterCast = false;
                float round = float.NegativeInfinity, press = float.NegativeInfinity;
                var recharged = new Dictionary<uint, float>();
                foreach (var s in bot)
                {
                    if (s.IsDrop)
                    {
                        casting = null;
                        round = float.NegativeInfinity;
                        continue;
                    }
                    Assert.That(s.Time - press, Is.GreaterThan(afterCast ? 0.08f : 0.58f), $"{s.Role} {s.Row.Name} at {s.Time:F2}");
                    var released = s.IsPress && casting?.Action == s.Action;
                    if ((s.IsCast || s.IsRound) && !released)
                    {
                        Assert.That(s.Time - round, Is.GreaterThan(s.Rotation.Gcd - 0.02f), $"{s.Role} {s.Row.Name} at {s.Time:F2}");
                        round = s.Time;
                    }
                    casting = s.IsCast ? s : null;
                    if (!s.IsPress) continue;
                    press = s.Time;
                    afterCast = released;
                    if (s.IsRound) continue;
                    var ready = MathF.Max(s.Time, recharged.GetValueOrDefault(s.Action, float.NegativeInfinity));
                    Assert.That(ready - s.Time, Is.LessThan(s.Row.RecastSeconds * (Math.Max(1, (int)s.Row.MaxCharges) - 1) + 0.05f), $"{s.Role} {s.Row.Name} at {s.Time:F2} is recharged");
                    recharged[s.Action] = ready + s.Row.RecastSeconds;
                }
            }
            Assert.That(shown.Where(s => s.IsPress).GroupBy(s => s.Time).Max(frame => frame.Count()), Is.LessThanOrEqualTo(4), "out of step with each other");
        });
    }

    [TestCase(BotMovement.Perfect)]
    [TestCase(BotMovement.Human)]
    public void NobodyHitsWhatTheyCannotReach(BotMovement level)
    {
        var (_, shown) = Play(typeof(FruFullPullScenario), level: level);
        var melee = 0;
        Assert.Multiple(() =>
        {
            foreach (var s in shown.Where(s => s.IsPress && (!s.Row.CanTargetSelf || s.Row.AttackType < 0)))
            {
                var range = s.Row.CanTargetSelf ? s.Row.EffectRange : s.Row.Range >= 0 ? s.Row.Range : s.Role is PartyRole.PhysRangedDps ? 25f : 3f;
                Assert.That(s.Gap, Is.LessThanOrEqualTo(range + 0.01f), $"{s.Role} {s.Row.Name} at {s.Time:F2}");
                if (range <= 5f) melee++;
            }
        });
        Assert.That(melee, Is.GreaterThan(500));
    }

    [TestCase(BotMovement.Perfect)]
    [TestCase(BotMovement.Human)]
    [TestCase(BotMovement.Messy)]
    public void ACastIsFinishedStandingOrDropped(BotMovement level)
    {
        var casting = new Dictionary<PartyRole, (Vector3 At, uint Action)>();
        var read = 0;
        var finished = 0;
        Play(typeof(FruFullPullScenario), level: level, probe: p =>
        {
            var rows = ((FakeBattleCharas)Natives.BattleCharas).Timeline.Rows;
            for (; read < rows.Count; read++)
            {
                if (!rows[read]["kind"].StartsWith("shown_")) continue;
                var bot = PerRole.All.Select(p.World.Party.Get).OfType<SimPartyNpc>().Single(b => b.EntityId.ToString("X8") == rows[read]["actor"]);
                if (rows[read]["kind"] == FakeBattleChara.ShownCast) casting[bot.Role] = (bot.Position, uint.Parse(rows[read]["id"]));
                else if (casting.Remove(bot.Role, out var cast) && rows[read]["kind"] == FakeBattleChara.ShownAbility)
                {
                    finished++;
                    Assert.That(rows[read]["id"], Is.EqualTo(cast.Action.ToString()), "nothing else during a cast");
                }
            }
            foreach (var (role, cast) in casting)
                Assert.That(Vector3.Distance(p.World.Party.Get(role)!.Position, cast.At), Is.LessThan(0.05f), $"{role} at {p.Time:F2}");
        });
        // A messy run may end early.
        Assert.That(finished, Is.GreaterThan(level == BotMovement.Messy ? 20 : 200));
    }

    [Test]
    public void NothingWhileTheBossCannotBeTargeted()
    {
        var gone = 0f;
        var last = 0;
        var (_, shown) = Play(typeof(FruFullPullScenario), probe: p =>
        {
            var now = Rows.Count(r => r["kind"] is FakeBattleChara.ShownAbility or FakeBattleChara.ShownCast);
            if (!p.World.Children.OfType<SimEnemy>().Any(CanBeHit))
            {
                gone += ScenarioRun.FrameSeconds;
                Assert.That(now, Is.EqualTo(last), $"at {p.Time:F2}");
            }
            last = now;
        }, stopAt: 260f);
        Assert.That(gone, Is.GreaterThan(30f));
        Assert.That(shown, Is.Not.Empty);
    }

    [TestCase(10)]
    [TestCase(0)]
    public void NothingBeforeThePull(int countdown)
    {
        // The run's zero is 2s after the pull, and the party goes into combat just before it.
        var (_, shown) = Play(typeof(FruFullPullScenario), stopAt: 6f, configure: c => c.PullCountdownSeconds = countdown);
        Assert.That(shown.Min(s => s.Time), Is.GreaterThan(countdown > 0 ? -2.6f : 0f));
        Assert.That(shown.Select(s => s.Role).Distinct().Count(), Is.EqualTo(7));
    }

    // Stun, a transformation and death; the dead bot doesn't end the run in godmode.
    [Test]
    public void NothingFromABotThatCannotAct([Values("stunned", "transformed", "dead", "pushed")] string state)
    {
        const float starts = 22f, ends = 25f;
        var transformed = Enumerable.Range(1, 5000).Select(id => (ushort)id).First(id => Natives.Data.Status(id) is { Transfiguration: true });
        var (_, shown) = Play(typeof(FruP3FullScenario), stopAt: 40f, probe: p =>
        {
            p.Game.GodMode = true;
            if (!p.Crossed(starts)) return;
            foreach (var role in new[] { PartyRole.MeleeDpsA, PartyRole.ShieldHealer })
            {
                var bot = (SimPartyNpc)p.Member(role)!;
                if (state == "stunned") bot.AddStatus(2, ends - starts);
                else if (state == "transformed") bot.AddStatus(transformed, ends - starts);
                else if (state == "dead") bot.OnKilled(byEnvironment: false);
                else bot.Push(0f, 1f, ends - starts);
            }
        });
        bool Tied(Shown s) => s.Role is PartyRole.MeleeDpsA or PartyRole.ShieldHealer && s.Time > starts + 0.02f && !s.IsDrop;
        Assert.Multiple(() =>
        {
            Assert.That(shown.Where(s => Tied(s) && s.Time < ends - 0.05f), Is.Empty);
            Assert.That(shown.Count(s => Tied(s) && s.Time > ends), state == "dead" ? Is.Zero : Is.GreaterThan(4));
            Assert.That(shown.Count(s => s.Role == PartyRole.MainTank && s.Time is > starts and < ends), Is.GreaterThan(0), "the others go on");
        });
    }

    [Test]
    public void APauseStopsThemAndTakesTheirCastsDown()
    {
        var frames = 0;
        int? atPause = null;
        var (_, shown) = Play(typeof(FruP3FullScenario), stopAt: 45f, probe: p =>
        {
            if (atPause is null && p.Time > 25f && PerRole.All.Any(role => p.World.Party.Get(role) is SimPartyNpc { Casting.IsCasting: true }))
            {
                p.Game.TogglePause();
                atPause = Rows.Count(r => r["kind"].StartsWith("shown_"));
                Assert.That(PerRole.All.Select(p.World.Party.Get).OfType<SimPartyNpc>().Any(b => b.Casting.IsCasting), Is.False);
            }
            if (!p.Game.Held || ++frames > 300) return;
            Assert.That(Rows.Count(r => r["kind"].StartsWith("shown_")), Is.EqualTo(atPause));
            if (frames == 300) p.Game.TogglePause();
        });
        Assert.That(frames, Is.GreaterThan(300));
        Assert.That(shown.Count(s => s.Time > 30f && s.IsRound), Is.GreaterThan(20));
    }

    [Test]
    public void TheSwitchWorksAtOnce()
    {
        var (_, shown) = Play(typeof(FruP3FullScenario), stopAt: 40f, probe: p =>
        {
            if (p.Crossed(20f)) Plugin.Config.BotAttacks = false;
            if (p.Crossed(30f)) Plugin.Config.BotAttacks = true;
        });
        Assert.Multiple(() =>
        {
            Assert.That(shown.Count(s => s.Time < 20f), Is.GreaterThan(20));
            Assert.That(shown.Where(s => s.Time is > 20.01f and < 30f && !s.IsDrop), Is.Empty);
            Assert.That(shown.Count(s => s.Time > 30f), Is.GreaterThan(20));
        });
    }

    // A damage check samples what the boss has left; the rest of what the run does is in the packets.
    private static (List<string> Rows, List<Vector3> Spots, List<uint> Health, string Result) Traced(Type scenario, int seed, BotMovement level, bool on)
    {
        var spots = new List<Vector3>();
        var health = new List<uint>();
        var rolls = "";
        List<Dictionary<string, string>> rows = [];
        var (run, shown) = Play(scenario, seed, level, configure: c => { c.BotAttacks = on; c.PullCountdownSeconds = 10; }, probe: p =>
        {
            foreach (var role in PerRole.All)
                if (p.World.Party.Get(role) is { } member) spots.Add(member.Position + new Vector3(0, member.Rotation, 0));
            foreach (var enemy in p.World.Children.OfType<SimEnemy>())
                if (enemy.Targetable) health.Add(enemy.Proxy?.Health ?? 0);
            rolls = string.Join(";", p.Game.LastRun!.Checks.Select(c => c.Describe())) + string.Join(";", p.Game.LastRun.Issues);
            rows = ((FakeBattleCharas)Natives.BattleCharas).Timeline.Rows as List<Dictionary<string, string>> ?? rows;
        });
        Assert.That(shown.Count > 0, Is.EqualTo(on));
        // Neither the source line nor the running number of a packet is behaviour.
        var kept = rows.Where(row => !row["kind"].StartsWith("shown_"))
            .Select(row => Regex.Replace(string.Join(",", row.Where(c => c.Key != "source").Select(c => c.Key + "=" + c.Value)), @"(?<=id=0xF1,.*p=.*),0x\w+(?=,|$)", "")).ToList();
        return (kept, spots, health, $"{run.Elapsed} {string.Join(";", run.Deaths.Select(d => (d.Role, d.Cause, d.Time)))} {rolls}");
    }

    [Test]
    public void NothingElseInTheRunIsAnyDifferent([Values(BotMovement.Perfect, BotMovement.Human, BotMovement.Messy)] BotMovement level, [Values(1, 2, 3)] int seed)
    {
        var on = Traced(typeof(FruFullPullScenario), seed, level, on: true);
        var off = Traced(typeof(FruFullPullScenario), seed, level, on: false);
        Assert.Multiple(() =>
        {
            Assert.That(on.Result, Is.EqualTo(off.Result));
            Assert.That(on.Spots.SequenceEqual(off.Spots), "where everybody stood and looked, frame by frame");
            Assert.That(on.Health.SequenceEqual(off.Health), "what the bosses had left");
            Assert.That(on.Rows.Count, Is.EqualTo(off.Rows.Count));
            Assert.That(on.Rows.Zip(off.Rows).FirstOrDefault(pair => pair.First != pair.Second), Is.EqualTo(default((string, string))));
        });
    }

    [Test]
    public void WhatTheStratHasThemDoComesFirst()
    {
        float? pressed = null;
        var order = new List<string>();
        var (_, shown) = Play(typeof(FruP3FullScenario), stopAt: 45f, probe: p =>
        {
            if (pressed is not null || p.Time < 25f || p.Member(PartyRole.ShieldHealer) is not SimPartyNpc { Casting.IsCasting: true } healer) return;
            pressed = p.Time;
            var before = Rows.Count;
            healer.UseAction(JobActions.Surecast);
            order = Rows.Skip(before).Select(r => r["kind"]).ToList();
            ((SimPartyNpc)p.Member(PartyRole.MainTank)!).UseAction(LimitBreakHandler.ActionId((byte)JobId.Warrior, 3));
        });
        bool Soon(Shown s, float seconds) => !s.IsDrop && s.Time > pressed && s.Time < pressed + seconds;
        Assert.Multiple(() =>
        {
            Assert.That(order.Take(2), Is.EqualTo(new[] { FakeBattleChara.ShownCastDropped, "ability" }));
            Assert.That(shown.Where(s => s.Role == PartyRole.ShieldHealer && Soon(s, 0.55f)), Is.Empty);
            Assert.That(shown.Where(s => s.Role == PartyRole.MainTank && Soon(s, 3.9f)), Is.Empty, "a limit break is played out");
            Assert.That(shown.Count(s => s.Role == PartyRole.MainTank && s.Time > pressed + 4f), Is.GreaterThan(2));
        });
    }

    [Test]
    public void ARestartStartsOverAndLeavingEndsIt()
    {
        var phase = 0;
        List<string> first = [], second = [];
        var rowsAtLeave = 0;
        List<string> Presses(int skip) => Rows.Where(r => r["actor_name"] == "Dragoon" && r["kind"] == FakeBattleChara.ShownAbility).Skip(skip).Select(r => r["id"]).Take(10).ToList();
        var pressed = 0;
        ScenarioRun.Execute(typeof(FruP1FullScenario), 0, 1, new ScenarioRunOptions
        {
            PlayerRole = PartyRole.OffTank,
            WriteArtifactsOnFailure = false,
            Probe = p =>
            {
                var casting = PerRole.All.Any(role => p.World.Party.Get(role) is SimPartyNpc { Casting.IsCasting: true });
                if (phase == 0 && p.Time > 18f && casting)
                {
                    phase = 1;
                    first = Presses(0);
                    pressed = Rows.Count(r => r["actor_name"] == "Dragoon" && r["kind"] == FakeBattleChara.ShownAbility);
                    p.Game.StartScenario(new RunScenarioParams(p.Game.ActiveScenario!, new LocalPartyProvider { RoleOverride = PartyRole.OffTank }, 0, 0, 1));
                }
                else if (phase == 1 && p.Time < 0.05f) Assert.That(casting, Is.False, "no cast bar is left over");
                else if (phase == 1 && p.Time is > 18f and < 30f && casting)
                {
                    phase = 2;
                    second = Presses(pressed);
                    p.Game.LeaveNow();
                    rowsAtLeave = Rows.Count(r => r["kind"].StartsWith("shown_"));
                    for (var i = 0; i < 60; i++) p.Game.Tick(ScenarioRun.FrameSeconds);
                    Assert.That(Rows.Count(r => r["kind"].StartsWith("shown_")), Is.EqualTo(rowsAtLeave));
                }
            },
        });
        Assert.That(phase, Is.EqualTo(2));
        Assert.That(second, Is.EqualTo(first).And.Not.Empty);
    }

    [Test]
    public void AProblemOnlyStopsTheShow()
    {
        var data = Natives.Data;
        var broken = false;
        var (run, shown) = Play(typeof(FruP1FullScenario), probe: p =>
        {
            if (broken) return;
            broken = true;
            data = Natives.Data;
            Natives.Data = null!;
            try { Assert.That(() => { for (var i = 0; i < 120; i++) p.World.BotAttacks.Tick(ScenarioRun.FrameSeconds); }, Throws.Nothing); }
            finally { Natives.Data = data; }
        });
        Assert.That(run.Passed, run.ToString);
        Assert.That(shown, Is.Empty);
    }

    private static IEnumerable<Type> OtherFights() => ScenarioCatalog.Create().Scenarios.Where(s => s.Phase.Zone is not (FruZone or TeaZone)).Select(s => s.GetType());

    [TestCaseSource(nameof(OtherFights))]
    public void OtherFightsHaveNone(Type scenario) => Assert.That(Play(scenario, stopAt: 60f, player: PartyRole.MainTank).Shown, Is.Empty);
}
