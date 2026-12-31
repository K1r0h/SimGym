using System.Numerics;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.SimObjects;
using AnoMech.Core.UserActions;
using AnoMech.Scenarios.Fru.P1Fatebreaker;
using AnoMech.Scenarios.Fru.P2MirrorMirror;
using AnoMech.Scenarios.Fru.P2Usurper;
using AnoMech.Scenarios.Fru.P3Oracle;
using AnoMech.Scenarios.Fru.P4UsurperAndOracle;
using AnoMech.Scenarios.Fru.P5ParadiseRegained;
using AnoMech.Scenarios.Fru.P5Pandora;
using static AnoMech.Core.Game.Party.PartyRole;
using static AnoMech.Scenarios.Fru.FruConstants;

namespace AnoMech.Tests;

// Who each boss faces, targets and aims its tank hits at, as tanks provoke and die.
public class FruTankHoldTests
{
    // Off everyone else's line, so that what is aimed at the human is aimed at nobody else.
    private static readonly Vector2 HumanSpot = new(7f, 1.5f);

    private sealed class Listener(IWorldEventListener inner, Action<ActionResolved> resolved) : IWorldEventListener
    {
        public void OnActionResolved(ActionResolved e) { resolved(e); inner.OnActionResolved(e); }
        public void OnStatusAdded(StatusAdded e) => inner.OnStatusAdded(e);
        public void OnStatusLost(StatusLost e) => inner.OnStatusLost(e);
        public void OnTetherEnded(TetherEnded e) => inner.OnTetherEnded(e);
    }

    private static SimEnemy Boss(ScenarioProbe p, uint baseId)
        => p.World.Children.OfType<SimEnemy>().Last(e => e.BNpcBaseId == baseId);

    private static PartyRole Other(PartyRole tank) => tank == MainTank ? OffTank : MainTank;

    private static float AngleTo(Vector3 from, float rotation, Vector3 to)
        => MathF.Abs(MathF.IEEERemainder(MathF.Atan2(to.X - from.X, to.Z - from.Z) - rotation, MathF.Tau));

    // On whom an action was: the one it was centered on, or the one it was turned to.
    private static bool AimedAt(ActionResolved hit, SimCharacter who)
        => Vector3.Distance(hit.Origin.Position, who.Position) < 0.1f
           || hit.Caster is SimEnemy { SpawnConfig.Visibility: not SpawnVisibility.InvisibleHelper }
              && AngleTo(hit.Origin.Position, hit.Origin.Rotation, who.Position) < 0.02f;

    private static void Provoke(ScenarioProbe p, PartyRole tank, uint boss)
        => JobActions.ApplyEffects(p.Member(tank)!, JobActions.Provoke, (ulong)Boss(p, boss).GameObjectId, new Random(1));

    private static void Play(Type scenario, PartyRole human, float until, Action<ScenarioProbe> probe, Action<ScenarioProbe, ActionResolved>? hit = null,
        float? takeoverAt = null, object? stand = null)
    {
        var listening = false;
        var run = ScenarioRun.Execute(scenario, 0, 3, new ScenarioRunOptions
        {
            PlayerRole = human,
            WriteArtifactsOnFailure = false,
            StopAt = until,
            Takeovers = takeoverAt is { } at ? [new Takeover(at, stand as Vector2?)] : [],
            Probe = p =>
            {
                if (!listening)
                {
                    listening = true;
                    p.Game.GodMode = true;
                    p.World.SimEvents.Listener = new Listener(p.World.SimEvents.Listener!, e => hit?.Invoke(p, e));
                }
                probe(p);
            },
        });
        Assert.That(run.Failure, Is.Null);
        Assert.That(run.Elapsed, Is.GreaterThanOrEqualTo(until), "the run ended early");
    }

    private static IEnumerable<TestCaseData> TankHits()
    {
        TestCaseData Hit(string name, Type scenario, uint boss, uint action, float provokeAt, float from, float to)
            => new TestCaseData(scenario, boss, action, provokeAt, from, to).SetArgDisplayNames(name);

        yield return Hit("P1 Powder Mark Trail", typeof(FruP1FullScenario), BNpcBaseId.Fatebreaker, ActionId.PowderMarkTrail, 16f, 17f, 23f);
        yield return Hit("P1 Burn Mark", typeof(FruP1FullScenario), BNpcBaseId.Fatebreaker, ActionId.BurnMark, 16f, 38f, 38.2f);
        yield return Hit("P1 auto-attack", typeof(FruP1FullScenario), BNpcBaseId.Fatebreaker, ActionId.FatebreakerAutoAttack, 142f, 143f, 145f);
        yield return Hit("P2 first slap", typeof(FruP2FullScenario), BNpcBaseId.UsurperP2, ActionId.QuadrupleSlapFirst, 4f, 5f, 11f);
        yield return Hit("P2 second slap", typeof(FruP2FullScenario), BNpcBaseId.UsurperP2, ActionId.QuadrupleSlapSecond, 11f, 11.6f, 16f);
        yield return Hit("P2 auto-attack", typeof(FruP2FullScenario), BNpcBaseId.UsurperP2, ActionId.UsurperAutoAttack, 71f, 72.5f, 73.5f);
        yield return Hit("P3 auto-attack", typeof(FruP3FullScenario), BNpcBaseId.OracleP3, ActionId.OracleAutoAttack, 73f, 74f, 75f);
        yield return Hit("P3 Black Halo", typeof(FruP3FullScenario), BNpcBaseId.OracleP3, ActionId.BlackHalo, 80f, 82f, 90f);
        yield return Hit("P4 Usurper's auto-attack", typeof(FruP4FullScenario), BNpcBaseId.UsurperP4, ActionId.UsurperAutoAttackP4, 25f, 27f, 28f);
        yield return Hit("P4 Usurper's Akh Morn", typeof(FruP4FullScenario), BNpcBaseId.UsurperP4, ActionId.AkhMornUsurperHit, 60f, 70f, 80f);
        yield return Hit("P4 Oracle's Akh Morn", typeof(FruP4FullScenario), BNpcBaseId.OracleP4, ActionId.AkhMornOracleHit, 60f, 70f, 80f);
        yield return Hit("P4 Usurper's last Akh Morn", typeof(FruP4FullScenario), BNpcBaseId.UsurperP4, ActionId.AkhMornUsurperHit, 154f, 155f, 162f);
    }

    [TestCaseSource(nameof(TankHits))]
    public void TheNextTankHitIsOnTheHumanWhoProvoked(Type scenario, uint boss, uint action, float provokeAt, float from, float to)
    {
        Assert.Multiple(() =>
        {
            foreach (var human in new[] { MainTank, OffTank })
            {
                var hits = new List<bool>();
                Play(scenario, human, to, p =>
                {
                    // The other tank first, so that the human takes the boss from someone in either seat.
                    if (p.Crossed(provokeAt)) Provoke(p, Other(human), boss);
                    if (p.Crossed(provokeAt + 0.3f)) Provoke(p, human, boss);
                    if (p.Crossed(provokeAt + 0.4f)) Assert.That(Boss(p, boss).Target, Is.EqualTo(p.Member(human)), $"{human} target");
                }, (p, e) =>
                {
                    if (e.Action.ActionId == action && p.Time >= from) hits.Add(AimedAt(e, p.Member(human)!));
                }, provokeAt - 0.5f, HumanSpot);
                Assert.That(hits, Is.Not.Empty, $"{human}: nothing hit");
                // Burn Mark also goes to whoever stands nearest.
                Assert.That(action == ActionId.BurnMark ? hits.Any(h => h) : hits.All(h => h), Is.True, $"{human}: {string.Join(", ", hits)}");
            }
        });
    }

    private static IEnumerable<TestCaseData> Facings()
    {
        TestCaseData At(string name, Type scenario, uint boss, PartyRole holder, params float[] times)
            => new TestCaseData(scenario, boss, holder, times).SetArgDisplayNames(name);

        yield return At("P1", typeof(FruP1FullScenario), BNpcBaseId.Fatebreaker, MainTank, 4f, 16.5f, 28f, 122f);
        yield return At("P1 after the swap", typeof(FruP1FullScenario), BNpcBaseId.Fatebreaker, OffTank, 130.9f, 146f);
        yield return At("P2 at the pull", typeof(FruP2FullScenario), BNpcBaseId.UsurperP2, OffTank, 4.5f);
        yield return At("P2", typeof(FruP2FullScenario), BNpcBaseId.UsurperP2, MainTank, 17.5f, 84f, 166.5f, 172f);
        yield return At("P2 Mirror, Mirror", typeof(FruP2MirrorMirrorScenario), BNpcBaseId.UsurperP2, MainTank, 4.5f);
        yield return At("P3", typeof(FruP3FullScenario), BNpcBaseId.OracleP3, MainTank, 76f, 82f, 92f, 147f);
        yield return At("P4", typeof(FruP4FullScenario), BNpcBaseId.UsurperP4, MainTank, 9f, 20f, 31f);
        yield return At("P5", typeof(FruP5FullScenario), BNpcBaseId.Pandora, MainTank, 9f, 46f, 99f, 159f);
    }

    [TestCaseSource(nameof(Facings))]
    public void TheBossFacesItsTank(Type scenario, uint boss, PartyRole holder, float[] times)
    {
        var facing = 0;
        Assert.Multiple(() =>
            Play(scenario, RegenHealer, times.Max() + 0.5f, p =>
            {
                foreach (var time in times)
                {
                    if (!p.Crossed(time)) continue;
                    var her = Boss(p, boss);
                    var tank = p.Member(holder)!;
                    Assert.That(her.Target, Is.EqualTo(tank), $"target at {time}");
                    // Held by a cast, the boss doesn't follow a step the tank takes meanwhile.
                    if (her.AnimationLock) continue;
                    facing++;
                    Assert.That(AngleTo(her.Position, her.Rotation, tank.Position), Is.LessThan(0.02f), $"facing at {time}");
                }
            }));
        Assert.That(facing, Is.Not.Zero);
    }

    [Test]
    public void ACastInProgressKeepsItsDirection()
    {
        var before = 0f;
        Play(typeof(FruP3FullScenario), OffTank, 86.5f, p =>
        {
            if (p.Crossed(83.5f)) before = Boss(p, BNpcBaseId.OracleP3).Rotation;
            if (p.Crossed(84f)) Provoke(p, OffTank, BNpcBaseId.OracleP3);
            if (p.Crossed(86f)) Assert.That(Boss(p, BNpcBaseId.OracleP3).Rotation, Is.EqualTo(before));
        }, (p, e) =>
        {
            if (e.Action.ActionId == ActionId.BlackHalo) Assert.That(AimedAt(e, p.Member(MainTank)!), Is.True);
        }, 80f, HumanSpot);
    }

    // The line of the last towers and the wings of Darklit go by the boss's heading.
    [TestCase(typeof(FruP1FullScenario), BNpcBaseId.Fatebreaker, 131.5f, 143f)]
    [TestCase(typeof(FruP4FullScenario), BNpcBaseId.UsurperP4, 34f, 54f)]
    public void AProvokeLeavesAScriptedHeadingAlone(Type scenario, uint boss, float from, float to)
        => Play(scenario, OffTank, to, p =>
        {
            if (p.Crossed(from)) Provoke(p, MainTank, boss);
            if (p.Crossed(from + 0.3f)) Provoke(p, OffTank, boss);
            if (p.Time > from) Assert.That(MathF.Abs(MathF.IEEERemainder(Boss(p, boss).Rotation - MathF.PI, MathF.Tau)), Is.LessThan(0.01f), $"at {p.Time}");
        }, takeoverAt: from - 1f);

    [TestCase(MainTank)]
    [TestCase(OffTank)]
    public void ADeadHolderHandsTheBossToTheOtherTank(PartyRole dies)
    {
        var hits = 0;
        Play(typeof(FruP3FullScenario), RegenHealer, 84f, p =>
        {
            if (p.Crossed(73f)) Provoke(p, dies, BNpcBaseId.OracleP3);
            if (p.Crossed(80f))
            {
                p.Game.GodMode = false;
                p.Game.Kill((ISimPartyMember)p.Member(dies)!, "test");
                p.Game.GodMode = true;
            }
            if (p.Crossed(80.2f)) Assert.That(Boss(p, BNpcBaseId.OracleP3).Target, Is.EqualTo(p.Member(Other(dies))));
        }, (p, e) =>
        {
            if (p.Time < 81f || e.Action.ActionId != ActionId.OracleAutoAttack) return;
            hits++;
            Assert.That(AimedAt(e, p.Member(Other(dies))!), Is.True);
        });
        Assert.That(hits, Is.Not.Zero);
    }

    [Test]
    public void AShirkGivesTheBossToTheOtherTank([Values(MainTank, OffTank)] PartyRole human)
    {
        void Shirk(ScenarioProbe p, PartyRole from, PartyRole to)
            => JobActions.ApplyEffects(p.Member(from)!, JobActions.Shirk, (ulong)p.Member(to)!.GameObjectId, new Random(1));

        var hits = 0;
        Play(typeof(FruP3FullScenario), human, 84f, p =>
        {
            var boss = BNpcBaseId.OracleP3;
            void HeldBy(PartyRole role, string why) => Assert.That(Boss(p, boss).Target, Is.EqualTo(p.Member(role)), why);
            if (p.Crossed(74.5f)) Provoke(p, Other(human), boss);
            if (p.Crossed(75f)) Provoke(p, human, boss);
            if (p.Crossed(76f)) Shirk(p, Other(human), RegenHealer);
            if (p.Crossed(76.2f)) HeldBy(human, "a healer gets nowhere near it");
            if (p.Crossed(78f)) Shirk(p, human, Other(human));
            if (p.Crossed(78.2f)) HeldBy(Other(human), "handed over");
        }, (p, e) =>
        {
            if (p.Time < 79f || e.Action.ActionId != ActionId.OracleAutoAttack) return;
            hits++;
            Assert.That(AimedAt(e, p.Member(Other(human))!), Is.True);
        }, 74f, HumanSpot);
        Assert.That(hits, Is.Not.Zero);
    }

    // -- auto-attacks --

    private static IEnumerable<TestCaseData> AutoAttacks()
    {
        TestCaseData Phase(string name, Type scenario, uint action, float until, params (float At, PartyRole On)[] expected)
            => new TestCaseData(scenario, action, until, expected).SetArgDisplayNames(name);

        yield return Phase("P1", typeof(FruP1FullScenario), ActionId.FatebreakerAutoAttack, 150f,
            (24.37f, MainTank), (27.41f, MainTank), (79.02f, MainTank), (87.08f, MainTank), (90.11f, MainTank), (113.46f, MainTank),
            (121.49f, MainTank), (130.44f, OffTank), (143.67f, OffTank), (146.71f, OffTank));
        yield return Phase("P1 Fall of Faith", typeof(FruP1FallOfFaithScenario), ActionId.FatebreakerAutoAttack, 38f,
            (1.02f, MainTank), (9.08f, MainTank), (12.11f, MainTank), (35.46f, MainTank));
        yield return Phase("P2", typeof(FruP2FullScenario), ActionId.UsurperAutoAttack, 172f,
            new[] { 17.18f, 20.22f, 72.95f, 81f, 84.04f, 90.11f, 93.14f, 102.2f, 105.24f, 108.27f, 111.29f, 119.35f, 122.39f, 130.43f, 159.54f, 167.58f, 170.6f }
                .Select(at => (at, MainTank)).ToArray());
        yield return Phase("P3", typeof(FruP3FullScenario), ActionId.OracleAutoAttack, 152f,
            new[] { 74.49f, 82.52f, 90.58f, 93.61f, 98.66f, 106.7f, 113.75f, 142.95f, 151.02f }.Select(at => (at, MainTank)).ToArray());
        yield return Phase("P4 Usurper", typeof(FruP4FullScenario), ActionId.UsurperAutoAttackP4, 70f,
            (27.16f, MainTank), (30.19f, MainTank), (33.23f, MainTank), (68.16f, MainTank));
        yield return Phase("P4 wyrm", typeof(FruP4FullScenario), ActionId.GreatWyrmAutoAttack, 70f,
            (27.16f, OffTank), (30.19f, OffTank), (33.23f, OffTank), (68.16f, OffTank));
        yield return Phase("P5 hits both", typeof(FruP5FullScenario), ActionId.PandoraAutoAttack, 48f,
            new[] { 8.58f, 19.85f, 23.05f, 26.2f, 29.3f, 32.45f, 46.67f }.SelectMany(at => new[] { (at, MainTank), (at, OffTank) }).ToArray());
    }

    // The human in either tank seat stands there without pressing anything.
    [TestCaseSource(nameof(AutoAttacks))]
    public void AutoAttacksGoToTheHolderAndKillNoTank(Type scenario, uint action, float until, (float At, PartyRole On)[] expected)
    {
        Assert.Multiple(() =>
        {
            foreach (var human in new[] { MainTank, OffTank })
            {
                var hits = new List<(float At, PartyRole On)>();
                var killed = 0;
                Play(scenario, human, until, _ => { }, (p, e) =>
                {
                    if (e.Action.ActionId != action) return;
                    killed += e.Killed.Count;
                    hits.AddRange(e.Hits.Select(who => (p.Time, ((ISimPartyMember)who).Role)));
                });
                Assert.That(killed, Is.Zero);
                Assert.That(hits.Select(h => h.On), Is.EqualTo(expected.Select(h => h.On)), $"{human}: {string.Join(", ", hits)}");
                foreach (var (hit, wanted) in hits.Zip(expected)) Assert.That(hit.At, Is.EqualTo(wanted.At).Within(0.05f));
            }
        });
    }

    // -- scripted swaps --

    private static void AssertHolder(Type scenario, uint boss, PartyRole human, float at, PartyRole expected, params (float At, PartyRole By)[] provokes)
    {
        var seen = false;
        Play(scenario, human, at + 0.1f, p =>
        {
            foreach (var (time, by) in provokes)
                if (p.Crossed(time)) Provoke(p, by, boss);
            if (!p.Crossed(at)) return;
            seen = true;
            Assert.That(Boss(p, boss).Target, Is.EqualTo(p.Member(expected)), $"{human} playing");
        }, takeoverAt: at - 25f);
        Assert.That(seen);
    }

    [TestCase(MainTank)]
    [TestCase(OffTank)]
    [TestCase(RegenHealer)]
    public void TheStratSwapsWhenNobodyProvokes(PartyRole human)
        => Assert.Multiple(() =>
        {
            AssertHolder(typeof(FruP1FullScenario), BNpcBaseId.Fatebreaker, human, 127f, MainTank);
            AssertHolder(typeof(FruP1FullScenario), BNpcBaseId.Fatebreaker, human, 128f, OffTank);
            AssertHolder(typeof(FruP2FullScenario), BNpcBaseId.UsurperP2, human, 14.5f, OffTank);
            AssertHolder(typeof(FruP2FullScenario), BNpcBaseId.UsurperP2, human, 15.5f, MainTank);
        });

    [Test]
    public void ProvokingEarlyIsTheSwapAndNobodySwapsBack()
        => Assert.Multiple(() =>
        {
            AssertHolder(typeof(FruP1FullScenario), BNpcBaseId.Fatebreaker, OffTank, 145f, OffTank, (125f, OffTank));
            AssertHolder(typeof(FruP2FullScenario), BNpcBaseId.UsurperP2, MainTank, 17f, MainTank, (13f, MainTank));
        });

    [Test]
    public void ATankWhoTookTheBossByHandKeepsIt()
    {
        AssertHolder(typeof(FruP1FullScenario), BNpcBaseId.Fatebreaker, MainTank, 146f, MainTank, (145f, MainTank));
        // Stolen after the second wing's swap: she isn't handed back to the main tank.
        AssertHolder(typeof(FruP5ParadiseRegainedScenario), BNpcBaseId.Pandora, OffTank, 24f, OffTank, (19.5f, MainTank), (20f, OffTank));
    }

    // -- P5's wings --

    [TestCase(MainTank, null)]
    [TestCase(OffTank, null)]
    [TestCase(OffTank, 17.5f)]
    // During the cast: the first stays on who held her as it began.
    [TestCase(OffTank, 9f)]
    [TestCase(OffTank, 15f)]
    public void EachWingFacesItsTank(PartyRole human, float? provokesAt)
    {
        var faced = new List<PartyRole>();
        Play(typeof(FruP5ParadiseRegainedScenario), human, 24f, p =>
        {
            if (provokesAt is { } at && p.Crossed(at)) Provoke(p, human, BNpcBaseId.Pandora);
            if (p.Crossed(23.5f)) Assert.That(Boss(p, BNpcBaseId.Pandora).Target, Is.EqualTo(p.Member(MainTank)));
        }, (p, e) =>
        {
            if (e.Action.ActionId is not (ActionId.WingsCleaveDark or ActionId.WingsCleaveLight)) return;
            faced.Add(new[] { MainTank, OffTank }.MinBy(t => AngleTo(e.Caster.Position, e.Caster.Rotation, p.Member(t)!.Position)));
        }, provokesAt is null ? null : 17f);
        Assert.That(faced, Is.EqualTo(new[] { MainTank, OffTank }));
    }

    [Test]
    public void TheFirstWingTurnsToAHumanWhoTookHerBeforeTheCast()
    {
        var angles = new List<float>();
        Play(typeof(FruP5ParadiseRegainedScenario), OffTank, 17f, p =>
        {
            if (p.Crossed(7.5f)) Provoke(p, OffTank, BNpcBaseId.Pandora);
        }, (p, e) =>
        {
            if (e.Action.ActionId is ActionId.WingsCleaveDark or ActionId.WingsCleaveLight)
                angles.Add(AngleTo(e.Caster.Position, e.Caster.Rotation, p.Member(OffTank)!.Position));
        }, 7f, HumanSpot);
        Assert.That(angles, Has.Count.EqualTo(1));
        Assert.That(angles[0], Is.LessThan(0.02f));
    }

    // Knocked back by the towers' line, the human tank stays out there: the boss comes to them.
    [Test]
    public void AfterTheTowersFatebreakerRunsToHisTank()
    {
        float before = 0f, after = float.MaxValue;
        ScenarioRun.Execute(typeof(FruP1FullScenario), 0, 1, new ScenarioRunOptions
        {
            PlayerRole = OffTank,
            UserActionsEnabled = true,
            WriteArtifactsOnFailure = false,
            StopAt = 147.5f,
            Takeovers = [new Takeover(143f, null)],
            Probe = p =>
            {
                p.Game.GodMode = true;
                var boss = p.World.Children.OfType<SimEnemy>().FirstOrDefault(e => e is { IsActive: true, Targetable: true, Dead: false });
                var tank = p.Member(OffTank)!;
                if (boss is null) return;
                if (p.Crossed(143.3f)) tank.SetPosition(new System.Numerics.Vector3(0f, 0f, 17f));
                if (p.Crossed(143.5f)) before = boss.Position.Length();
                if (p.Crossed(147f)) after = System.Numerics.Vector3.Distance(boss.Position, tank.Position) - boss.HitboxRadius;
            },
        });
        Assert.That(before, Is.LessThan(0.5f), "stays in the middle for the towers");
        Assert.That(after, Is.LessThan(4f), "in reach of his tank");
    }

    // At the messiest, whoever the boss is on stands where a perfect bot would, wherever the strat has them stay a while.
    [Test]
    public void TheTankDoesntSidestep([Range(1, 6)] int seed)
    {
        Dictionary<int, System.Numerics.Vector3> Stands(AnoMech.Core.Game.Ai.BotMovement level)
        {
            Dictionary<int, System.Numerics.Vector3> at = [];
            ScenarioRun.Execute(typeof(FruP1FullScenario), 0, seed, new ScenarioRunOptions
            {
                PlayerRole = MeleeDpsA,
                WriteArtifactsOnFailure = false,
                StopAt = 126f,
                Configure = c => c.BotMovement = level,
                Probe = p =>
                {
                    p.Game.GodMode = true;
                    if (p.Crossed(at.Count)) at[at.Count] = p.Member(MainTank)!.Position;
                },
            });
            return at;
        }
        var perfect = Stands(AnoMech.Core.Game.Ai.BotMovement.Perfect);
        var messy = Stands(AnoMech.Core.Game.Ai.BotMovement.Messy);
        // From the pull to the mark's explosion spread, and from Burnished Glory to the second Trail. There for 3 s already.
        var stays = perfect.Keys.Where(t => t is > 4 and < 33 or > 84 and < 126 && t > 3)
            .Where(t => Enumerable.Range(t - 3, 5).All(u => perfect.TryGetValue(u, out var there) && System.Numerics.Vector3.Distance(there, perfect[t]) < 0.1f)).ToList();
        Assert.That(stays, Has.Count.GreaterThan(15));
        foreach (var t in stays)
            Assert.That(System.Numerics.Vector3.Distance(messy[t], perfect[t]), Is.LessThan(0.7f), $"t={t}");
    }

    // -- enmity --

    // The player in the off tank's seat, standing there with their buttons on and pressing nothing but what `probe` has them.
    private static List<(float At, PartyRole On)> HitsOnAnIdleTank(Type scenario, uint action, float until, bool stance, Action<ScenarioProbe>? probe = null)
    {
        var hits = new List<(float At, PartyRole On)>();
        var listening = false;
        var run = ScenarioRun.Execute(scenario, 0, 3, new ScenarioRunOptions
        {
            PlayerRole = OffTank,
            UserActionsEnabled = true,
            WriteArtifactsOnFailure = false,
            StopAt = until,
            Configure = c => c.RealHealth = true,
            Takeovers = [new Takeover(0.1f, null)],
            Probe = p =>
            {
                if (!listening)
                {
                    listening = true;
                    p.Game.GodMode = true;
                    p.World.SimEvents.Listener = new Listener(p.World.SimEvents.Listener!, e =>
                    {
                        if (e.Action.ActionId == action) hits.AddRange(e.Hits.Select(who => (p.Time, ((ISimPartyMember)who).Role)));
                    });
                    if (stance) p.Member(OffTank)!.AddStatus(79);
                }
                probe?.Invoke(p);
            },
        });
        Assert.That(run.Failure, Is.Null);
        Assert.That(run.Elapsed, Is.GreaterThanOrEqualTo(until), "the run ended early");
        Assert.That(hits, Is.Not.Empty);
        return hits;
    }

    [Test]
    public void PandoraHitsBothTanksInStance()
        => Assert.That(HitsOnAnIdleTank(typeof(FruP5FullScenario), ActionId.PandoraAutoAttack, 48f, stance: true).Select(h => h.On).Distinct(),
            Is.EquivalentTo(new[] { MainTank, OffTank }));

    [Test]
    public void WithoutAStancePandoraHitsSomeoneElse()
    {
        var hits = HitsOnAnIdleTank(typeof(FruP5FullScenario), ActionId.PandoraAutoAttack, 48f, stance: false);
        TestContext.Out.WriteLine(string.Join(" ", hits));
        Assert.That(hits.Count(h => h.On == MainTank), Is.EqualTo(hits.Count / 2));
        Assert.That(hits.Select(h => h.On), Has.None.EqualTo(OffTank));
    }

    [Test]
    public void WithADeadTankPandoraHitsTheNextInEnmity()
    {
        var hits = HitsOnAnIdleTank(typeof(FruP5FullScenario), ActionId.PandoraAutoAttack, 34f, stance: true, p =>
        {
            if (!p.Crossed(30f)) return;
            p.Game.GodMode = false;
            p.Game.Kill((ISimPartyMember)p.Member(MainTank)!, "test");
            p.Game.GodMode = true;
        }).Where(h => h.At > 31f).Select(h => h.On).ToList();
        Assert.That(hits, Has.Some.EqualTo(OffTank));
        Assert.That(hits, Has.None.EqualTo(MainTank));
        Assert.That(hits, Has.Some.Matches<PartyRole>(role => role is not (MainTank or OffTank)));
    }

    // The strat has the off tank take him at 127.4 s: a player has to do it.
    [TestCase(false, MainTank)]
    [TestCase(true, OffTank)]
    public void TheSwapIsThePlayersToMake(bool provokes, PartyRole holds)
    {
        var hits = HitsOnAnIdleTank(typeof(FruP1FullScenario), ActionId.FatebreakerAutoAttack, 132f, stance: true, p =>
        {
            if (provokes && p.Crossed(126f)) Provoke(p, OffTank, BNpcBaseId.Fatebreaker);
        });
        Assert.That(hits.Last(), Is.EqualTo((hits.Last().At, holds)));
        Assert.That(hits.Where(h => h.At < 125f).Select(h => h.On), Has.All.EqualTo(MainTank));
    }

    // What the party list shows for the boss the player has targeted.
    [Test]
    public void ThePartyListShowsWhoHasTheBoss()
    {
        List<PartyRole> early = [], provoked = [];
        var untargeted = -1;
        HitsOnAnIdleTank(typeof(FruP1FullScenario), ActionId.FatebreakerAutoAttack, 40f, stance: true, p =>
        {
            var list = (FakeHaterList)Natives.HaterList;
            List<PartyRole> Shown() => list.Party.Party.Select(h => Enum.GetValues<PartyRole>().First(r => p.Member(r)!.EntityId == h.EntityId)).ToList();
            if (p.Crossed(5f)) list.PlayerTarget = Boss(p, BNpcBaseId.Fatebreaker).EntityId;
            if (p.Crossed(25f))
            {
                early = Shown();
                Assert.That(list.Party.Party[0].Enmity, Is.EqualTo(100));
                Assert.That(list.Party.Party.Select(h => h.Enmity), Is.Ordered.Descending);
                Provoke(p, OffTank, BNpcBaseId.Fatebreaker);
            }
            if (p.Crossed(25.2f)) provoked = Shown();
            if (p.Crossed(30f)) list.PlayerTarget = 0;
            if (p.Crossed(30.2f)) untargeted = list.Party.Party.Count;
        });
        Assert.That(early.Take(2), Is.EqualTo(new[] { MainTank, OffTank }));
        Assert.That(early, Has.Count.GreaterThan(2), "whoever hits it is on it too");
        Assert.That(provoked.Take(2), Is.EqualTo(new[] { OffTank, MainTank }), "at once, not at the next second");
        Assert.That(untargeted, Is.Zero);
    }
}
