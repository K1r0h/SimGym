using System.Numerics;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.SimObjects;
using AnoMech.Core.UserActions;
using AnoMech.Scenarios;
using AnoMech.Scenarios.Fru;
using AnoMech.Scenarios.Fru.P1Fatebreaker;
using AnoMech.Scenarios.Fru.P2Usurper;
using AnoMech.Scenarios.Fru.P3Oracle;
using AnoMech.Scenarios.Fru.P4UsurperAndOracle;
using AnoMech.Scenarios.Fru.P5Pandora;
using AnoMech.Scenarios.Tea;
using FFXIVClientStructs.FFXIV.Client.Game;
using static AnoMech.Scenarios.Fru.FruConstants;

namespace AnoMech.Tests;

public class FruDamageCheckTests
{
    private const uint UntouchedHealth = 1_000_000;

    private sealed class Watched
    {
        public ScenarioRun Run = null!;
        public IReadOnlyList<CheckResult> Checks = [];
        public IReadOnlyList<RunIssue> Issues = [];
        public SessionStatus Status;
    }

    // idle: the player is a human Paladin who never presses anything. Nobody goes down before `mortalFrom`, so a
    // player who stands still for a whole phase doesn't end it.
    private static Watched Play(Type scenario, bool idle = false, float mortalFrom = 0f, Action<ScenarioProbe>? probe = null, Action<Configuration>? configure = null,
        Action<object>? overrides = null, bool userActions = true, float? stopAt = null, string? timeline = null)
    {
        var watched = new Watched();
        watched.Run = ScenarioRun.Execute(scenario, 0, 5, new ScenarioRunOptions
        {
            PlayerRole = PartyRole.OffTank,
            UserActionsEnabled = userActions,
            WriteArtifactsOnFailure = false,
            Takeovers = idle ? [new Takeover(float.NegativeInfinity, null)] : [],
            Configure = configure,
            Overrides = overrides,
            StopAt = stopAt,
            TimelinePath = timeline,
            Probe = p =>
            {
                if (idle)
                {
                    p.Game.GodMode = p.Time < mortalFrom;
                    // Knocked about all phase, they'd end up off the platform.
                    if (p.World.Party.Player is { } player && player.Position.Length() > 18f) player.SetPosition(Vector3.Zero);
                }
                probe?.Invoke(p);
                watched.Checks = p.Game.LastRun!.Checks.ToList();
                watched.Issues = p.Game.LastRun.Issues.ToList();
                watched.Status = p.Game.Status;
            },
        });
        return watched;
    }

    private static SimEnemy? Boss(ScenarioProbe p, uint bnpcBaseId) => p.World.Children.OfType<SimEnemy>().FirstOrDefault(e => e.BNpcBaseId == bnpcBaseId && !e.Dead);
    private static double Share(SimEnemy boss) => boss.Proxy!.Health / (double)boss.Proxy.MaxHealth;

    private static void Press(uint actionId, SimEnemy? at)
        => ((FakeUserActions)Natives.UserActions).Act(new PlayerAction(PlayerActionStep.Resolved, ActionType.Action, actionId, at is null ? 0 : (ulong)at.GameObjectId));

    [TestCase(typeof(FruP1FullScenario), "Phase 1")]
    [TestCase(typeof(FruP2FullScenario), "Phase 2,Intermission")]
    [TestCase(typeof(FruP3FullScenario), "Phase 3")]
    [TestCase(typeof(FruP4FullScenario), "Phase 4")]
    [TestCase(typeof(FruP5FullScenario), "Phase 5")]
    public void AnAveragePartyMeetsEveryCheck(Type scenario, string phases)
    {
        var played = Play(scenario);
        Assert.Multiple(() =>
        {
            Assert.That(played.Run.Passed, Is.True, played.Run.ToString);
            Assert.That(played.Checks.Select(c => c.Phase), Is.EqualTo(phases.Split(',')));
            Assert.That(played.Checks, Has.All.Matches<CheckResult>(c => c is { Met: true, OwnIsAverage: true, Percent: > 0f }));
        });
    }

    [Test]
    public void AFullPullIsCheckedFromWhereverItStarts([Values(0, 1, 2, 3, 4)] int from, [Values(0, 16)] int countdown)
    {
        string[] all = ["Phase 1", "Phase 2", "Intermission", "Phase 3", "Phase 4", "Phase 5"];
        var played = Play(typeof(FruFullPullScenario), configure: c => c.PullCountdownSeconds = countdown,
            overrides: o => ((ScenarioChainSettings)o).Checkpoint = from);
        Assert.Multiple(() =>
        {
            Assert.That(played.Run.Passed, Is.True, played.Run.ToString);
            Assert.That(played.Checks.Select(c => c.Phase), Is.EqualTo(all.Skip(from < 2 ? from : from + 1)));
            Assert.That(played.Checks, Has.All.Matches<CheckResult>(c => c.Met));
        });
    }

    [TestCase(typeof(FruP1FullScenario), 158.7f, ActionId.BurnishedGloryEnrage, "Fatebreaker had")]
    [TestCase(typeof(FruP2FullScenario), 183.8f, ActionId.AbsoluteZeroEnrage, ", needed 20%")]
    [TestCase(typeof(FruP3FullScenario), 162.7f, ActionId.MemorysEndEnrage, ", needed 20%")]
    [TestCase(typeof(FruP4FullScenario), 180.7f, ActionId.AbsoluteZeroP4, "left")]
    [TestCase(typeof(FruP5FullScenario), 276.2f, ActionId.ParadiseLost, "Pandora had")]
    public void APaladinWhoPressesNothingCostsTheParty(Type scenario, float decided, uint enrage, string reason)
    {
        // An invulnerability doesn't help.
        var played = Play(scenario, idle: true, mortalFrom: decided, probe: p =>
        {
            if (p.Crossed(decided)) p.World.Party.Player!.AddStatus(82, 10f);
        });
        TestContext.Out.WriteLine(played.Checks[^1].Describe());
        Assert.Multiple(() =>
        {
            Assert.That(played.Checks[^1], Has.Property(nameof(CheckResult.Met)).False);
            Assert.That(played.Checks[^1], Has.Property(nameof(CheckResult.OwnDamage)).LessThan(1000));
            Assert.That(played.Checks[^1], Has.Property(nameof(CheckResult.OwnIsAverage)).False);
            Assert.That(played.Checks[^1].Left, Does.Contain(reason));
            Assert.That(played.Run.Deaths.Select(d => d.Role), Is.EquivalentTo(PerRole.All));
            Assert.That(played.Run.Deaths, Has.All.Matches<Death>(d => d.ActionId == enrage && d.Cause.Contains("Enrage: ") && d.Cause.Contains(reason)));
            Assert.That(played.Run.Deaths[0].Time, Is.InRange(decided, decided + 4f));
            Assert.That(played.Status, Is.EqualTo(SessionStatus.Frozen));
            Assert.That(played.Issues.Count(i => i.Description.Contains("Enrage: ")), Is.EqualTo(8));
        });
    }

    [Test]
    public void TheIntermissionHasItsOwnEnrage()
    {
        // Presses until Phase 2 is through, then stops.
        var played = Play(typeof(FruP2FullScenario), idle: true, mortalFrom: 250f, probe: p =>
        {
            if (p.Time < 184f && Boss(p, BNpcBaseId.UsurperP2) is { Targetable: true } boss && p.Crossed(MathF.Floor(p.Time / 2.5f) * 2.5f)) Press(36922, boss);
        });
        TestContext.Out.WriteLine(string.Join(Environment.NewLine, played.Checks.Select(c => c.Describe())));
        Assert.Multiple(() =>
        {
            Assert.That(played.Checks.Select(c => (c.Phase, c.Met)), Is.EqualTo(new[] { ("Phase 2", true), ("Intermission", false) }));
            Assert.That(played.Run.Deaths.Select(d => d.Role), Is.EquivalentTo(PerRole.All));
            Assert.That(played.Run.Deaths, Has.All.Matches<Death>(d => d.ActionId == ActionId.EndlessIceAge && d.Cause.Contains("ice veil had", StringComparison.OrdinalIgnoreCase)));
        });
    }

    [Test]
    public void AMissedCheckEndsTheFullPullThere()
    {
        var laterBossSeen = false;
        var played = Play(typeof(FruFullPullScenario), idle: true, mortalFrom: 158.7f,
            probe: p => laterBossSeen |= Boss(p, BNpcBaseId.UsurperP2) is not null);
        Assert.Multiple(() =>
        {
            Assert.That(played.Checks.Single().Met, Is.False);
            Assert.That(laterBossSeen, Is.False);
            Assert.That(played.Status, Is.EqualTo(SessionStatus.Frozen));
        });
    }

    [Test]
    public void InGodmodeAMissedCheckIsAMistakeAndTheFightGoesOn()
    {
        var played = Play(typeof(FruFullPullScenario), idle: true, mortalFrom: float.PositiveInfinity, stopAt: 360f);
        Assert.Multiple(() =>
        {
            Assert.That(played.Checks.Select(c => (c.Phase, c.Met)), Is.EqualTo(new[] { ("Phase 1", false), ("Phase 2", false) }));
            Assert.That(played.Run.Deaths, Is.Empty);
            Assert.That(played.Issues.Count(i => i.Description.Contains("Enrage: ")), Is.EqualTo(16));
        });
    }

    [Test]
    public void TwoEarlyDeathsAreTooMany()
    {
        var played = Play(typeof(FruP3FullScenario), probe: p =>
        {
            p.Game.GodMode = true;
            if (!p.Crossed(20f)) return;
            // Down without ending the run, which any death in a real one does.
            foreach (var role in new[] { PartyRole.MeleeDpsA, PartyRole.CasterDps }) ((SimPartyNpc)p.Member(role)!).OnKilled(byEnvironment: false);
        });
        Assert.That(played.Checks.Single().Met, Is.False);
    }

    [TestCase((ushort)43, 0.70)]
    [TestCase((ushort)44, 0.44)]
    [TestCase((ushort)2911, 0.09)]
    public void AWeakenedBotDoesLess(ushort status, double strength)
    {
        double Lost(bool weakened)
        {
            double lost = 0;
            Play(typeof(FruP3FullScenario), stopAt: 40f, probe: p =>
            {
                if (weakened && p.Crossed(10f)) p.Member(PartyRole.MeleeDpsA)!.AddStatus(status, 100f);
                if (p.Crossed(10.1f)) lost = -Share(Boss(p, BNpcBaseId.OracleP3)!);
                if (p.Crossed(30.1f)) lost += Share(Boss(p, BNpcBaseId.OracleP3)!);
            });
            return -lost * FruDamageChecks.OracleHealth;
        }
        var cut = Lost(false) - Lost(true);
        Assert.That(cut, Is.EqualTo((1 - strength) * 20 * FruDamageChecks.P3.Rates[(int)PartyRole.MeleeDpsA]).Within(2000));
    }

    [Test]
    public void TheOracleLeavesAtHerTimeHoweverLowSheIs()
    {
        double? waitedAt = null;
        float? left = null;
        var played = Play(typeof(FruP3FullScenario), idle: true, mortalFrom: float.PositiveInfinity, probe: p =>
        {
            if (Boss(p, BNpcBaseId.OracleP3) is not { } oracle) return;
            if (oracle.Targetable && p.Time < 60f) Press(36922, oracle);
            if (p.Crossed(100f)) waitedAt = Share(oracle);
            if (left is null && p.Time > 100f && !oracle.Targetable) left = p.Time;
        });
        Assert.Multiple(() =>
        {
            Assert.That(waitedAt, Is.EqualTo(0.01).Within(0.0001));
            Assert.That(left, Is.EqualTo(166.3f).Within(0.05f));
            Assert.That(played.Checks.Single(), Has.Property(nameof(CheckResult.Met)).True.And.Property(nameof(CheckResult.Percent)).GreaterThan(20f));
        });
    }

    [Test]
    public void SwitchedOffNothingIsCheckedAndNoHealthMoves()
    {
        var health = new HashSet<(uint, uint)>();
        var played = Play(typeof(FruFullPullScenario), configure: c => c.DamageChecks = false, probe: p =>
        {
            foreach (var enemy in p.World.Children.OfType<SimEnemy>())
                if (enemy is { Dead: false, Proxy: { Exists: true } chara }) health.Add((chara.Health, chara.MaxHealth));
        });
        Assert.Multiple(() =>
        {
            Assert.That(played.Run.Passed, Is.True, played.Run.ToString);
            Assert.That(played.Checks, Is.Empty);
            Assert.That(health, Is.EqualTo(new[] { (UntouchedHealth, UntouchedHealth) }));
        });
    }

    private static IEnumerable<Type> ScenariosWithoutChecks()
        => ScenarioCatalog.Create().Scenarios.Where(s => s.Phase.Zone is not (FruZone or TeaZone) || s.Scope == ScenarioScope.Mechanic).Select(s => s.GetType());

    [TestCaseSource(nameof(ScenariosWithoutChecks))]
    public void MechanicsAndOtherFightsHaveNone(Type scenario)
    {
        var maxHealth = new HashSet<uint>();
        var played = Play(scenario, probe: p =>
        {
            foreach (var enemy in p.World.Children.OfType<SimEnemy>())
                if (enemy.Proxy is { Exists: true } chara) maxHealth.Add(chara.MaxHealth);
        }, userActions: false);
        Assert.Multiple(() =>
        {
            Assert.That(played.Checks, Is.Empty);
            Assert.That(maxHealth, Is.EqualTo(new[] { UntouchedHealth }));
        });
    }

    // Until an average party beats the first of them.
    [TestCase(typeof(FruP1FullScenario), 153f)]
    [TestCase(typeof(FruP2FullScenario), 228f)]
    [TestCase(typeof(FruP3FullScenario), 179f)]
    [TestCase(typeof(FruP4FullScenario), 168f)]
    [TestCase(typeof(FruP5FullScenario), 262f)]
    public void TheMechanicsAreTheSameWithAndWithout(Type scenario, float until)
    {
        string[] Rows(bool on)
        {
            var path = Path.Combine(TestContext.CurrentContext.WorkDirectory, $"damage-{scenario.Name}-{on}.csv");
            Play(scenario, configure: c => c.DamageChecks = on, stopAt: until, timeline: path);
            // Neither the source line nor the running number of a packet is behaviour.
            return File.ReadAllLines(path).Select(row => System.Text.RegularExpressions.Regex.Replace(row, @"\w+\.cs:\d+|(?<=,0xF1,.*),0x\w+(?="")", "")).ToArray();
        }
        Assert.That(Rows(true), Is.EqualTo(Rows(false)));
    }

    [TestCase(true, 262f, 276f)]
    [TestCase(false, 276f, 277f)]
    public void PandoraDiesAndTheFightEnds(bool checks, float from, float to)
    {
        float? died = null;
        int castsAfter = 0, attacksAfter = 0;
        var played = Play(typeof(FruP5FullScenario), configure: c => c.DamageChecks = checks, probe: p =>
        {
            if (p.World.Children.OfType<SimEnemy>().FirstOrDefault(e => e.BNpcBaseId == BNpcBaseId.Pandora) is not { Dead: true }) return;
            died ??= p.Time;
            if (p.World.Children.OfType<SimEnemy>().Any(e => e.IsCasting)) castsAfter++;
            if (p.World.Party.ActiveMembers().OfType<SimPartyNpc>().Any(b => b.Casting.IsCasting)) attacksAfter++;
        });
        Assert.Multiple(() =>
        {
            Assert.That(played.Run.Passed, Is.True, played.Run.ToString);
            Assert.That(died, Is.InRange(from, to));
            Assert.That((castsAfter, attacksAfter), Is.EqualTo((0, 0)));
            Assert.That(played.Checks, Has.Count.EqualTo(checks ? 1 : 0));
            Assert.That(played.Checks, Has.All.Matches<CheckResult>(c => c is { Met: true, Percent: > 2f and < 6f }));
        });
    }

    [Test]
    public void APauseStopsTheDamage()
    {
        uint before = 0, after = 0;
        var frames = 0;
        var played = Play(typeof(FruP3FullScenario), stopAt: 41f, probe: p =>
        {
            if (p.Crossed(40f))
            {
                before = Boss(p, BNpcBaseId.OracleP3)!.Proxy!.Health;
                p.Game.TogglePause();
            }
            if (p.Game.Held && ++frames == 300)
            {
                after = Boss(p, BNpcBaseId.OracleP3)!.Proxy!.Health;
                p.Game.TogglePause();
            }
        });
        Assert.That(frames, Is.GreaterThan(300));
        Assert.That(after, Is.EqualTo(before).And.LessThan((uint)FruDamageChecks.OracleHealth));
    }

    // The player's presses and every bot's, each under who made it.
    [Test]
    public void HitsOnTheBossShowTheirNumbers()
    {
        var shown = new List<(uint ActionId, int Amount, uint By)>();
        uint me = 0;
        var bots = new HashSet<uint>();
        Play(typeof(FruP1FullScenario), idle: true, mortalFrom: float.PositiveInfinity, stopAt: 14f, probe: p =>
        {
            if (Bosses(p).FirstOrDefault() is not { } boss) return;
            if (p.Crossed(8f)) Press(7384, boss);
            me = p.World.Party.Player!.Proxy!.EntityId;
            foreach (var member in p.World.Party.ActiveMembers()) if (member != p.World.Party.Player) bots.Add(member.Proxy!.EntityId);
            shown = ((FakeBattleChara)boss.Proxy!).ShownHits;
        });
        Assert.That(shown.Where(s => s.By == me).Select(s => s.ActionId), Is.EqualTo(new[] { 7384u }));
        Assert.That(shown.Select(s => s.By).Distinct().Where(by => by != me), Is.EquivalentTo(bots), "every bot");
        Assert.That(shown.Select(s => s.Amount), Is.All.InRange(500, 400_000));
    }

    private static IEnumerable<SimEnemy> Bosses(ScenarioProbe p) => p.World.Children.OfType<SimEnemy>().Where(e => e is { IsActive: true, Targetable: true, Dead: false });

    [Test]
    public void PressesDuringAPauseDoNoDamage()
    {
        var frames = 0;
        double Lost(bool pressing)
        {
            double from = 0, to = 0;
            frames = 0;
            Play(typeof(FruP3FullScenario), idle: true, mortalFrom: float.PositiveInfinity, stopAt: 41f, probe: p =>
            {
                if (Boss(p, BNpcBaseId.OracleP3) is not { } oracle) return;
                if (p.Crossed(39f)) from = oracle.Proxy!.Health;
                if (p.Crossed(40f)) p.Game.TogglePause();
                if (p.Game.Held && ++frames <= 300)
                {
                    if (pressing && frames % 60 == 0) Press(3538, oracle);
                    if (frames == 300) p.Game.TogglePause();
                }
                if (p.Crossed(40.5f)) to = oracle.Proxy!.Health;
            });
            return from - to;
        }
        Assert.That(Lost(true), Is.EqualTo(Lost(false)).Within(3));
        Assert.That(frames, Is.GreaterThan(300));
    }

    [Test]
    public void ARestartStartsOver()
    {
        var restarted = false;
        double before = 1, after = 0;
        Play(typeof(FruP3FullScenario), stopAt: 100f, probe: p =>
        {
            if (!restarted && p.Time > 60f)
            {
                restarted = true;
                before = Share(Boss(p, BNpcBaseId.OracleP3)!);
                p.Game.StartScenario(new RunScenarioParams(p.Game.ActiveScenario!, new LocalPartyProvider { RoleOverride = PartyRole.OffTank }, 0, 0, 5));
            }
            else if (restarted && p.Crossed(4f)) after = Share(Boss(p, BNpcBaseId.OracleP3)!);
        });
        Assert.That((before < 0.8, after), Is.EqualTo((true, 1.0)));
    }

    [Test]
    public void NothingBeforeThePullCounts()
    {
        double atPull = 0, soonAfter = 0;
        Play(typeof(FruFullPullScenario), idle: true, mortalFrom: float.PositiveInfinity, configure: c => c.PullCountdownSeconds = 16, stopAt: 3f, probe: p =>
        {
            var boss = Boss(p, BNpcBaseId.Fatebreaker)!;
            if (p.Time is > -10f and < -3f) Press(36922, boss);
            if (p.Crossed(-2.7f)) atPull = Share(boss);
            if (p.Crossed(2f)) soonAfter = Share(boss);
        });
        Assert.That(atPull, Is.EqualTo(1.0));
        Assert.That(soonAfter, Is.InRange(0.95, 0.99));
    }

    // Three seconds of the player's presses, less what the party does meanwhile.
    private static double Damage(Action<ScenarioProbe, SimEnemy> act, bool userActions = true, float forSeconds = 3f)
    {
        double Lost(bool pressing)
        {
            double from = 0, to = 0;
            Play(typeof(FruP3FullScenario), idle: true, mortalFrom: float.PositiveInfinity, stopAt: 31f + forSeconds, userActions: userActions, probe: p =>
            {
                if (Boss(p, BNpcBaseId.OracleP3) is not { } oracle) return;
                if (p.Crossed(30f)) from = oracle.Proxy!.Health;
                if (pressing && p.Crossed(30.1f))
                {
                    p.World.Party.Player!.SetPosition(oracle.Position + new Vector3(3f, 0, 0));
                    act(p, oracle);
                }
                if (p.Crossed(30f + forSeconds)) to = oracle.Proxy!.Health;
            });
            return from - to;
        }
        return Lost(true) - Lost(false);
    }

    [Test]
    public void WhatAPaladinPressesIsWhatTheyDo()
    {
        var paladin = ActionDamage.Of((byte)JobId.Paladin)!;
        float Of(uint action, bool buffed = false) => paladin.Amount(paladin.Actions[action], buffed);
        Assert.Multiple(() =>
        {
            Assert.That(Damage((_, boss) => Press(3538, boss)), Is.EqualTo(Of(3538)).Within(3));
            Assert.That(Damage((p, boss) => { p.World.Party.Player!.AddStatus(ActionDamage.FightOrFlight, 20f); Press(3538, boss); }), Is.EqualTo(Of(3538, true)).Within(3));
            Assert.That(Damage((_, boss) => { Press(9, boss); Press(15, boss); Press(3539, boss); }), Is.EqualTo(Of(9) + Of(15) + Of(3539)).Within(3), "a combo");
            Assert.That(Damage((_, boss) => Press(3539, boss)), Is.EqualTo(Of(3539) * 0.43f).Within(3), "out of its combo");
            Assert.That(Damage((_, boss) => Press(7384, boss)), Is.EqualTo(Of(7384)).Within(3));
            Assert.That(Damage((p, boss) => { p.World.Party.Player!.AddStatus(ActionDamage.DivineMight, 20f); Press(7384, boss); }), Is.EqualTo(28809).Within(3), "Divine Might");
            Assert.That(Damage((_, _) => Press(23, null), forSeconds: 17f), Is.EqualTo(Of(23) + 5 * 1626).Within(3), "around the player, then its ticks");
            Assert.That(Damage((_, _) => Press(3538, null)), Is.EqualTo(0).Within(3), "aimed at nothing");
            Assert.That(Damage((p, _) => { p.World.Party.Player!.SetPosition(new Vector3(0, 0, 19f)); Press(23, null); }), Is.EqualTo(0).Within(3), "too far away");
            Assert.That(Damage((_, boss) => Press(20, boss)), Is.EqualTo(0).Within(3), "no attack");
        });
    }

    private static void Become(JobId job) => ((FakeBattleCharas)Natives.BattleCharas).Player.ClassJob = (byte)job;

    [Test]
    public void ARefreshTakesThePlaceOfTheTicksItRefreshes()
    {
        var bard = ActionDamage.Of((byte)JobId.Bard)!.Actions;
        var done = Damage((_, boss) => { Become(JobId.Bard); Press(7406, boss); Press(7407, boss); Press(3560, boss); }, forSeconds: 5f);
        Assert.That(done, Is.EqualTo(bard[7406].Damage + bard[7407].Damage + bard[3560].Damage + bard[3560].Dot!.Value.Tick).Within(3));
    }

    [Test]
    public void BanefulImpactionIsAllTicks()
    {
        var done = Damage((_, boss) => { Become(JobId.Scholar); Press(37012, boss); }, forSeconds: 20f);
        Assert.That(done, Is.EqualTo(5 * ActionDamage.Of((byte)JobId.Scholar)!.Actions[37012].Dot!.Value.Tick).Within(3));
    }

    // A Queen or a shadow hits over the next seconds, all of it together what the button is worth.
    [TestCase(JobId.DarkKnight, 16472u)]
    [TestCase(JobId.Machinist, 16501u)]
    public void WhatFightsForThePlayerNeedsNoTargetAndTakesItsTime(JobId job, uint action)
    {
        var whole = ActionDamage.Of((byte)job)!.Actions[action].Damage;
        double After(float seconds) => Damage((_, _) => { Become(job); Press(action, null); }, forSeconds: seconds);
        Assert.That(After(5f), Is.EqualTo(0).Within(3));
        Assert.That(After(13f), Is.InRange(whole * 0.3, whole * 0.6));
        Assert.That(After(21f), Is.EqualTo(whole).Within(5));
    }

    [Test]
    public void QueenOverdriveSkipsToTheFinish()
    {
        var whole = ActionDamage.Of((byte)JobId.Machinist)!.Actions[16501].Damage;
        var done = Damage((_, _) => { Become(JobId.Machinist); Press(16501, null); Press(16502, null); }, forSeconds: 6f);
        Assert.That(done, Is.EqualTo(whole * 730 / 1330).Within(5));
        Assert.That(Damage((_, _) => { Become(JobId.Machinist); Press(16502, null); }, forSeconds: 6f), Is.EqualTo(0).Within(3), "with no Queen there");
    }

    [Test]
    public void TheQueenHitsByHerBattery()
    {
        Assert.That(Helpers.Strength(16501, 100) / Helpers.Strength(16501, 50), Is.EqualTo(2f).Within(0.001f));
        Assert.That(Helpers.Strength(16472, 100), Is.EqualTo(1f));
    }

    [Test]
    public void AJobWithoutNumbersIsAverage()
    {
        var played = Play(typeof(FruP3FullScenario), idle: true, mortalFrom: float.PositiveInfinity, probe: _ => Become(JobId.BlueMage));
        Assert.That(played.Checks.Single(), Has.Property(nameof(CheckResult.Met)).True.And.Property(nameof(CheckResult.OwnIsAverage)).True);
    }

    [Test]
    public void WithTheirActionsUnresolvedThePlayerIsAverage()
    {
        var played = Play(typeof(FruP3FullScenario), idle: true, mortalFrom: float.PositiveInfinity, userActions: false);
        Assert.That(played.Checks.Single(), Has.Property(nameof(CheckResult.Met)).True.And.Property(nameof(CheckResult.OwnIsAverage)).True);
    }

    [Test]
    public void AHitOnTwoBossesSplashes()
    {
        double usurper = 0, oracle = 0;
        void Watch(bool pressing)
        {
            var sign = pressing ? 1 : -1;
            Play(typeof(FruP4FullScenario), idle: true, mortalFrom: float.PositiveInfinity, stopAt: 60f, probe: p =>
            {
                if (Boss(p, BNpcBaseId.UsurperP4) is not { } first || Boss(p, BNpcBaseId.OracleP4) is not { Targetable: true } second || !p.Crossed(50f)) return;
                var before = (first.Proxy!.Health, second.Proxy!.Health);
                second.SetPosition(first.Position + new Vector3(2f, 0, 0));
                if (pressing) Press(16459, first);
                p.World.Damage.Tick(0f);
                usurper += sign * ((double)before.Item1 - first.Proxy.Health);
                oracle += sign * ((double)before.Item2 - second.Proxy.Health);
            });
        }
        Watch(true);
        Watch(false);
        Assert.That((usurper, oracle), Is.EqualTo((54775d, 54775d * 0.42)).Using<(double, double)>((a, b) => Math.Abs(a.Item1 - b.Item1) < 3 && Math.Abs(a.Item2 - b.Item2) < 3));
    }
}
