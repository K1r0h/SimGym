using System.Numerics;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Party;
using AnoMech.Core.SimObjects;
using AnoMech.Core.UserActions;
using AnoMech.Scenarios;
using AnoMech.Scenarios.Fru.P5Pandora;
using static AnoMech.Core.Game.Party.PartyRole;
using static AnoMech.Scenarios.Fru.FruConstants;
using static AnoMech.Tests.NegativeRun;

namespace AnoMech.Tests;

//    4.51 Pandora appears; Fulgent Blade at 10.00, 122.88 and 213.42, its Akh Morn hits 32.95 later.
//   47.13 Paradise Regained: towers at 61.5, 65.0 and 68.5, the wings over the first two; again at 164.07.
//   75.98 Polarizing Strikes, and at 187.79.
//  104.69 Pandora's Box, on everyone at 116.4.
//  254.81 the enrage, which ends at 276.3 with nobody hurt.
public class FruP5FullScenarioTests
{
    private const uint HallowedGround = 30, Holmgang = 43, LastBastion = 199;
    private const ushort HallowedGroundStatus = 82;
    private static readonly ushort[] TankLimitBreaks = [196, 863, 864, 1931];

    private static SimEnemy? Pandora(SimWorld world) => world.Children.OfType<SimEnemy>().FirstOrDefault(e => e.BNpcBaseId == BNpcBaseId.Pandora && e.IsActive);

    private static ScenarioRun Play(int strat, int seed, Action<ScenarioProbe>? probe, Func<ScenarioRunOptions, ScenarioRunOptions>? tweak = null)
    {
        var options = new ScenarioRunOptions { Probe = probe, WriteArtifactsOnFailure = false };
        return ScenarioRun.Execute(typeof(FruP5FullScenario), strat, seed, tweak?.Invoke(options) ?? options);
    }

    [TestCase(0)]
    [TestCase(1)]
    public void PandoraCastsOnRetailsTimesToTheEndOfTheEnrage(int strat)
    {
        var casts = new List<(uint Id, float At)>();
        uint current = 0;
        float? appears = null;
        var run = Play(strat, 1, p =>
        {
            if (Pandora(p.World) is not { } boss) return;
            appears ??= p.Time;
            var id = boss.IsCasting ? boss.CastActionId : 0;
            if (id != 0 && id != current) casts.Add((id, p.Time));
            current = id;
        });
        (uint Id, float At)[] retail =
        [
            (ActionId.FulgentBlade, 10f), (ActionId.AkhMornPandora, 34.82f), (ActionId.ParadiseRegained, 47.13f), (0, 54.27f), (ActionId.PolarizingStrikes, 75.98f),
            (ActionId.PandorasBox, 104.69f), (ActionId.FulgentBlade, 122.88f), (ActionId.AkhMornPandora, 147.71f), (ActionId.ParadiseRegained, 164.07f), (0, 171.22f),
            (ActionId.PolarizingStrikes, 187.79f), (ActionId.FulgentBlade, 213.42f), (ActionId.AkhMornPandora, 238.33f), (ActionId.ParadiseLostCast, 254.81f),
        ];
        var played = casts.Where(c => c.Id != ActionId.PolarizingPaths).ToList();
        Assert.Multiple(() =>
        {
            Assert.That(run.Passed, Is.True, run.ToString);
            Assert.That(appears, Is.EqualTo(4.6f).Within(0.2f));
            Assert.That(casts.Count(c => c.Id == ActionId.PolarizingPaths), Is.EqualTo(6));
            Assert.That(played, Has.Count.EqualTo(retail.Length));
            foreach (var (at, real) in played.Zip(retail))
            {
                if (real.Id == 0) Assert.That(at.Id, Is.EqualTo(ActionId.WingsDarkThenLight).Or.EqualTo(ActionId.WingsLightThenDark));
                else Assert.That(at.Id, Is.EqualTo(real.Id));
                Assert.That(at.At, Is.EqualTo(real.At).Within(0.25f), $"action {real.Id}");
            }
        });
    }

    [Test]
    public void ARunThatReachesTheEnrageIsCompleted()
    {
        SessionStatus status = default;
        var alive = 0;
        var run = Play(0, 1, p =>
        {
            status = p.Game.Status;
            alive = PerRole.All.Count(role => p.Member(role)!.IsAlive());
        });
        Assert.Multiple(() =>
        {
            Assert.That(run.Passed, Is.True, run.ToString);
            Assert.That(status, Is.EqualTo(SessionStatus.Succeeded));
            Assert.That(alive, Is.EqualTo(8));
            Assert.That(run.Elapsed, Is.InRange(271f, 276.2f), "she dies before the enrage");
        });
    }

    [Test]
    public void EveryRepeatRollsAnew()
    {
        var states = Enumerable.Range(1, 40).Select(seed => new FruP5State(new(seed), new FruP5StateOverrides())).ToList();
        Assert.Multiple(() =>
        {
            Assert.That(states.Count(s => s.ParadiseRegained[0].DarkFirst != s.ParadiseRegained[1].DarkFirst), Is.InRange(8, 32));
            Assert.That(states.Count(s => s.FulgentBlade[0].Origin != s.FulgentBlade[1].Origin), Is.GreaterThan(20));
            Assert.That(states.Count(s => s.FulgentBlade[1].Origin != s.FulgentBlade[2].Origin), Is.GreaterThan(20));
        });
    }

    // -- the wings on the off tank: a buster and then a cleave in both rounds --

    private static Action<ScenarioProbe> Press(uint action, float at, PartyRole role = OffTank)
        => p => { if (p.Crossed(at)) JobActions.ApplyEffects(p.Member(role)!, action, 0, new Random(1)); };

    // By the rules' thresholds; what the numbers do is in FruP5HealthTests.
    private static ScenarioRunOptions AsThePlayer(ScenarioRunOptions options, bool darkFirst, int pingMs) => options with
    {
        PlayerRole = OffTank,
        UserActionsEnabled = true,
        Configure = c => { c.Ping = pingMs > 0 ? PingSetting.Custom : PingSetting.Off; c.CustomPingMs = pingMs; c.RealHealth = false; },
        Overrides = o => { foreach (var paradise in ((FruP5StateOverrides)o).ParadiseRegained) (paradise.Rotation, paradise.DarkFirst) = (0, darkFirst); },
    };

    // Stood in both cleaves the off tank dies, unless an invulnerability holds.
    private static ScenarioRun TakeBothCleaves(float round, uint? press, float pressAt, int pingMs, bool darkFirst = true, bool mitigated = false)
        => Play(0, 3, p =>
        {
            if (press is { } action) Press(action, round + pressAt)(p);
            if (!mitigated) return;
            Press(Rampart, round - 3f)(p);
            Press(Guardian, round - 2f)(p);
        }, o => AsThePlayer(o, darkFirst, pingMs) with
        {
            StopAt = round + 6f,
            Takeovers =
            [
                new(round - 1f, new Vector2(darkFirst ? -6.5f : 6.5f, -3.5f)),
                new(round + 1.7f, new Vector2(darkFirst ? -6f : 6f, 3.5f)),
            ],
        });

    private const float FirstWings = 61.5f, SecondWings = 178.4f;

    [Test]
    public void HallowedGroundHoldsThroughBothWings([Values(FirstWings, SecondWings)] float round, [Values(0, 80, 300)] int pingMs, [Values] bool darkFirst)
    {
        var run = TakeBothCleaves(round, HallowedGround, -3f, pingMs, darkFirst);
        Assert.That(run.Deaths.Select(d => d.Role), Does.Not.Contain(OffTank), run.ToString);
    }

    [TestCase(HallowedGround)]
    [TestCase(Holmgang)]
    public void AnyTanksInvulnerabilityDoes(uint action)
        => Assert.That(TakeBothCleaves(FirstWings, action, -2f, 0).Deaths.Select(d => d.Role), Does.Not.Contain(OffTank));

    [Test]
    public void WithoutItTheFirstCleaveKills([Values(FirstWings, SecondWings)] float round, [Values(0, 80)] int pingMs, [Values] bool darkFirst)
        => Assert.That(TakeBothCleaves(round, null, 0f, pingMs, darkFirst).Deaths.Select(d => (d.Role, d.ActionId)),
            Does.Contain((OffTank, (uint?)(darkFirst ? ActionId.WingsCleaveDark : ActionId.WingsCleaveLight))));

    // Pressed 0.1s before the second cleave: the server hears of it in time only on a short trip.
    [TestCase(0, true)]
    [TestCase(80, true)]
    [TestCase(300, false)]
    public void PressedAtTheLastMomentItDependsOnThePing(int pingMs, bool lives)
    {
        var run = TakeBothCleaves(FirstWings, HallowedGround, 3.6f, pingMs, mitigated: true);
        Assert.That(run.Deaths.Any(d => d.Role == OffTank), Is.EqualTo(!lives), run.ToString);
    }

    [Test]
    public void NobodyNeedsTheOffTanksHallowedGround([Values(0, 1)] int strat, [Values] bool darkFirst, [Values] bool pressed, [Values(0, 80)] int pingMs)
    {
        var held = false;
        var run = Play(strat, 5, p =>
        {
            if (pressed) Press(HallowedGround, 58f)(p);
            held |= p.Member(OffTank)!.HasStatus(HallowedGroundStatus);
        }, o => AsThePlayer(o, darkFirst, pingMs));
        Assert.Multiple(() =>
        {
            Assert.That(run.Passed, Is.True, run.ToString);
            Assert.That(held, Is.EqualTo(pressed));
        });
    }

    private const uint Rampart = 7531, Guardian = 36920, HolySheltron = 25746, Bulwark = 22;

    // The wings hit for about twice a tank's HP: the off tank needs half of it gone, both times.
    [TestCase(false)]
    [TestCase(false, Rampart)]
    [TestCase(false, Rampart, HolySheltron)]
    [TestCase(true, Rampart, Guardian)]
    [TestCase(true, Rampart, Guardian, HolySheltron, Bulwark)]
    public void TheWingsWantRealMitigation(bool lives, params uint[] pressed)
    {
        foreach (var hitAt in new[] { 62.3f, 65.2f })
        foreach (var darkFirst in new[] { true, false })
        foreach (var pingMs in new[] { 0, 80 })
        {
            var run = Play(0, 5, p =>
            {
                for (var i = 0; i < pressed.Length; i++) Press(pressed[i], 58.5f + 0.7f * i)(p);
            }, o => AsThePlayer(o, darkFirst, pingMs) with { StopAt = hitAt + 1.4f, Takeovers = [new(hitAt - 0.3f, null)] });
            Assert.That(run.Deaths.Any(d => d.Role == OffTank), Is.EqualTo(!lives), () => $"{hitAt} dark first {darkFirst} ping {pingMs}: {run}");
        }
    }

    // -- Pandora's Box --

    private static (ScenarioRun Run, List<int> Protected) PandorasBox(PartyRole player, Action<ScenarioProbe>? probe = null)
    {
        var covered = new List<int>();
        var run = Play(0, 2, p =>
        {
            probe?.Invoke(p);
            if (p.Crossed(116.3f)) covered.Add(PerRole.All.Count(role => TankLimitBreaks.Any(p.Member(role)!.HasStatus)));
        }, o => o with { PlayerRole = player, UserActionsEnabled = true, StopAt = 121f, Takeovers = [new(110f, null)] });
        return (run, covered);
    }

    [TestCase(OffTank)]
    [TestCase(MainTank)]
    [TestCase(CasterDps)]
    public void ATankBotAnswersPandorasBoxWithItsLimitBreak(PartyRole player)
    {
        var (run, covered) = PandorasBox(player);
        Assert.Multiple(() =>
        {
            Assert.That(run.Passed, Is.True, run.ToString);
            Assert.That(covered, Is.EqualTo(new[] { 8 }));
        });
    }

    [Test]
    public void ThePlayersOwnLimitBreakCoversEveryoneToo()
    {
        var (run, covered) = PandorasBox(OffTank, Press(LastBastion, 111f));
        Assert.Multiple(() =>
        {
            Assert.That(run.Passed, Is.True, run.ToString);
            Assert.That(covered, Is.EqualTo(new[] { 8 }));
        });
    }

    [Test]
    public void WithoutALimitBreakItKills()
    {
        var (run, _) = PandorasBox(OffTank, p => { if (p.Crossed(112f)) p.World.Party.LimitBreak.Set(0f); });
        Assert.That(run.Deaths.Select(d => (d.Role, d.ActionId)), Is.EquivalentTo(PerRole.All.Select(role => (role, (uint?)ActionId.PandorasBox))));
    }

    // Retail's swings, hits 0.7s after each: five in every Fulgent Blade and eleven between the mechanics.
    [Test]
    public void HerAutoAttacksAreOnBothTanks()
    {
        var path = Path.Combine(TestContext.CurrentContext.WorkDirectory, "p5-auto-attacks.csv");
        var run = Play(0, 1, null, o => o with { TimelinePath = path, PlayerRole = CasterDps });
        var hits = File.ReadLines(path).Select(line => line.Split(',')).Where(row => row[1] == "ability" && row[4] == $"{ActionId.PandoraAutoAttack}").ToList();
        File.Delete(path);
        var times = hits.GroupBy(row => row[0]).ToList();
        Assert.Multiple(() =>
        {
            Assert.That(run.Passed, Is.True, run.ToString);
            Assert.That(times, Has.Count.EqualTo(26));
            Assert.That(times.Select(hit => hit.Count()), Is.All.EqualTo(2));
            Assert.That(hits.Select(row => row[7]).Distinct(), Is.EquivalentTo(new[] { "Warrior", "Paladin" }));
        });
    }

    // -- the pieces keep their own clocks --

    [TestCase(26.5f)]
    [TestCase(139.38f)]
    [TestCase(229.92f)]
    public void EveryFulgentBladeKillsWhoeverStandsInIt(float at)
        => Negative<FruP5FullScenario>(CasterDps)
            .Overrides<FruP5StateOverrides>(o =>
            {
                foreach (var blade in o.FulgentBlade)
                    (blade.PositionIndex, blade.RotationIndex, blade.Mirrored, blade.CardinalDarkInward) = (0, 0, false, [true, true, true]);
            })
            .TeleportAt(at, to: new(-3, 18.5f))
            .ShouldKill(ActionId.PathOfLightFirst, CasterDps);

    [TestCase(61.2f)]
    [TestCase(178.1f)]
    public void ATowerSoakedAloneWipesInBothRounds(float at)
        => Negative<FruP5FullScenario>(ShieldHealer)
            .Overrides<FruP5StateOverrides>(o => { foreach (var paradise in o.ParadiseRegained) paradise.Rotation = 0; })
            .TeleportAt(at, to: new(3, 12))
            .ShouldKill(ActionId.ParadiseTowerFailure, PerRole.All);

    [TestCase(82.5f)]
    [TestCase(194.3f)]
    public void ALineShortABodyKillsInBothRounds(float at)
        => Negative<FruP5FullScenario>(PhysRangedDps)
            .TeleportAt(at, to: new(-8, 0))
            .ShouldKill(ActionId.CruelPathOfLight, MainTank, RegenHealer, MeleeDpsA);
}
