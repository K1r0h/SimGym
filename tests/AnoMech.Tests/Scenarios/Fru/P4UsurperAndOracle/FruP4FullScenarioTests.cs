using System.Numerics;
using AnoMech.Core.Game.Party;
using AnoMech.Core.SimObjects;
using AnoMech.Scenarios.Fru.P4UsurperAndOracle;
using static AnoMech.Core.Game.Party.PartyRole;
using static AnoMech.Scenarios.Fru.FruConstants;
using static AnoMech.Tests.NegativeRun;

namespace AnoMech.Tests;

//   10.00 Materialization, from north or south; the Fragment of Fate is there at 16.35.
//   17.60 Darklit Dragonsong's own clock begins; its Akh Morn hits from 75.35 on.
//   78.76 Morn Afah, on the whole party at 85.63.
//   89.32 Crystallize Time's own clock begins; its Akh Morn hits from 158.32 on.
//  161.41 Morn Afah again, at 168.28.
//  170.79 the enrage, cut at 173.24 and 173.87; at 187.03 everyone is gone.
public class FruP4FullScenarioTests
{
    private static readonly uint[] Everyone =
    [
        BNpcBaseId.UsurperP4, BNpcBaseId.OracleP4, BNpcBaseId.GreatWyrm, BNpcBaseId.FragmentOfFate, BNpcBaseId.VisionOfGaia, BNpcBaseId.VisionOfRyne,
        BNpcBaseId.SorrowsHourglassP4, BNpcBaseId.DrachenWanderer,
    ];

    private static NegativeRun<FruP4FullScenario> FullPhase(PartyRole player, Action<FruP4StateOverrides>? tweak = null)
        => Negative<FruP4FullScenario>(player).Overrides<FruP4StateOverrides>(o => tweak?.Invoke(o));

    private static SimEnemy? Find(SimWorld world, uint id) => world.Children.OfType<SimEnemy>().FirstOrDefault(e => e.BNpcBaseId == id && e.IsActive);

    [TestCase(0, false)]
    [TestCase(0, true)]
    [TestCase(2, false)]
    [TestCase(2, true)]
    public void BothBossesCastOnRetailsTimes(int strat, bool sixTwo)
    {
        var casts = new List<(uint Id, float At)>();
        var current = new Dictionary<uint, uint>();
        var run = ScenarioRun.Execute(typeof(FruP4FullScenario), strat, 1, new ScenarioRunOptions
        {
            Overrides = o => ((FruP4StateOverrides)o).SixTwoAkhMorn = sixTwo,
            Configure = c => c.DamageChecks = false,
            Probe = p =>
            {
                foreach (var boss in new[] { BNpcBaseId.UsurperP4, BNpcBaseId.OracleP4 })
                {
                    var id = Find(p.World, boss) is { IsCasting: true } enemy ? enemy.CastActionId : 0;
                    if (id != 0 && id != current.GetValueOrDefault(boss)) casts.Add((id, p.Time));
                    current[boss] = id;
                }
            },
        });
        (uint Id, float At)[] retail =
        [
            (ActionId.Materialization, 10f), (ActionId.DarklitDragonsong, 33.8f), (ActionId.AkhMornUsurper, 70.58f), (ActionId.AkhMornOracle, 70.58f),
            (ActionId.MornAfahUsurper, 78.76f), (ActionId.MornAfahOracle, 78.76f), (ActionId.CrystallizeTimeUsurper, 90.32f),
            (ActionId.CrystallizeTimeOracle, 90.32f), (ActionId.AkhMornUsurper, 153.2f), (ActionId.AkhMornOracle, 153.2f),
            (ActionId.MornAfahUsurper, 161.41f), (ActionId.MornAfahOracle, 161.41f), (ActionId.AbsoluteZeroP4, 170.79f), (ActionId.MemorysEndP4, 170.79f),
        ];
        Assert.Multiple(() =>
        {
            Assert.That(run.Passed, Is.True, run.ToString);
            foreach (var group in retail.GroupBy(r => r.Id))
            {
                var played = casts.Where(c => c.Id == group.Key).Select(c => c.At).ToList();
                Assert.That(played, Has.Count.EqualTo(group.Count()), $"action {group.Key}");
                foreach (var (at, real) in played.Zip(group)) Assert.That(at, Is.EqualTo(real.At).Within(0.25f), $"action {group.Key}");
            }
        });
    }

    [Test]
    public void OneAkhMornChoiceDrivesBothOfThem([Values(0, 2)] int strat, [Values] bool sixTwo, [Range(1, 4)] int seed)
    {
        var together = new List<bool>();
        var run = ScenarioRun.Execute(typeof(FruP4FullScenario), strat, seed, new ScenarioRunOptions
        {
            Overrides = o => ((FruP4StateOverrides)o).SixTwoAkhMorn = sixTwo,
            Probe = p =>
            {
                if (!p.Crossed(75.6f) && !p.Crossed(158.5f)) return;
                var tanks = Vector3.Distance(p.Member(MainTank)!.Position, p.Member(OffTank)!.Position) < 2f;
                var away = Vector3.Distance(p.Member(MainTank)!.Position, p.Member(RegenHealer)!.Position) > 5f;
                together.Add(tanks && away);
            },
        });
        Assert.Multiple(() =>
        {
            Assert.That(run.Passed, Is.True, run.ToString);
            Assert.That(together, Is.EqualTo(new[] { sixTwo, sixTwo }));
        });
    }

    [Test]
    public void TheMechanicsOwnAkhMornSettingsDontOverrideIt()
    {
        var overrides = new FruP4StateOverrides { SixTwoAkhMorn = true };
        overrides.Darklit.SixTwoAkhMorn = null;
        overrides.Crystallize.SixTwoAkhMorn = false;
        var state = new FruP4State(new(1), MainTank, overrides);
        Assert.That((state.Darklit.SixTwoAkhMorn, state.Crystallize.SixTwoAkhMorn), Is.EqualTo((true, true)));
    }

    [TestCase(84f)]
    [TestCase(167f)]
    public void MornAfahKillsWhoeverItIsOnAlone(float at)
    {
        var deaths = 0;
        for (var seed = 1; seed <= 12; seed++)
        {
            var run = ScenarioRun.Execute(typeof(FruP4FullScenario), 0, seed, new ScenarioRunOptions
            {
                StopAt = at + 4f,
                PlayerRole = CasterDps,
                WriteArtifactsOnFailure = false,
                Takeovers = [new(at, new(0, 13))],
            });
            if (run.Deaths.Count == 0) continue;
            deaths++;
            Assert.That(run.Deaths.Select(d => (d.Role, d.ActionId)), Is.EqualTo(new[] { (CasterDps, (uint?)ActionId.MornAfah) }));
        }
        Assert.That(deaths, Is.InRange(1, 6), "only when it is on the one who left");
    }

    [TestCase(true)]
    [TestCase(false)]
    public void TheUsurperComesInOnEitherSideAndFacesNorthForDarklit(bool north)
    {
        var seen = new List<float>();
        float? heading = null;
        FullPhaseProbe(o => o.UsurperArrivesNorth = north, 62f, p =>
        {
            if (p.Crossed(10.5f) || p.Crossed(18f)) seen.Add(Find(p.World, BNpcBaseId.UsurperP4)!.Position.Z);
            if (p.Crossed(53f)) heading = MathF.Abs(Find(p.World, BNpcBaseId.UsurperP4)!.Rotation);
        });
        Assert.Multiple(() =>
        {
            Assert.That(seen[0], Is.EqualTo(north ? -10f : 10f).Within(0.1f));
            Assert.That(seen[1], Is.EqualTo(0f).Within(0.2f));
            Assert.That(heading, Is.EqualTo(MathF.PI).Within(0.05f));
        });
    }

    private static void FullPhaseProbe(Action<FruP4StateOverrides> tweak, float? stopAt, Action<ScenarioProbe> probe)
    {
        var run = ScenarioRun.Execute(typeof(FruP4FullScenario), 0, 1, new ScenarioRunOptions { StopAt = stopAt, Configure = c => c.DamageChecks = false, Overrides = o => tweak((FruP4StateOverrides)o), Probe = probe });
        Assert.That(run.Passed, Is.True, run.ToString);
    }

    [Test]
    public void EveryoneComesAndGoesAsInRetail()
    {
        var first = new Dictionary<uint, float>();
        var last = new Dictionary<uint, float>();
        FullPhaseProbe(_ => { }, null, p =>
        {
            foreach (var enemy in p.World.Children.OfType<SimEnemy>().Where(e => e.IsActive))
            {
                first.TryAdd(enemy.BNpcBaseId, p.Time);
                last[enemy.BNpcBaseId] = p.Time;
            }
        });
        Assert.Multiple(() =>
        {
            Assert.That(first.Keys, Is.SupersetOf(Everyone));
            Assert.That(first[BNpcBaseId.UsurperP4], Is.EqualTo(0.1f).Within(0.2f));
            Assert.That(first[BNpcBaseId.OracleP4], Is.EqualTo(0.1f).Within(0.2f));
            Assert.That(first[BNpcBaseId.FragmentOfFate], Is.EqualTo(16.35f).Within(0.2f));
            Assert.That(first[BNpcBaseId.GreatWyrm], Is.EqualTo(19.3f).Within(0.3f));
            Assert.That(last[BNpcBaseId.DrachenWanderer], Is.LessThan(152f));
            Assert.That(last[BNpcBaseId.SorrowsHourglassP4], Is.EqualTo(152.02f).Within(0.3f));
            foreach (var id in new[] { BNpcBaseId.UsurperP4, BNpcBaseId.OracleP4, BNpcBaseId.GreatWyrm, BNpcBaseId.FragmentOfFate, BNpcBaseId.VisionOfGaia, BNpcBaseId.VisionOfRyne })
                Assert.That(last[id], Is.EqualTo(187.03f).Within(0.1f), $"{id}");
        });
    }

    [Test]
    public void BothBossesAreBeatenBeforeTheEnrageGoesOff()
    {
        var targetable = new List<(bool Usurper, bool Oracle)>();
        var casting = new List<bool>();
        FullPhaseProbe(_ => { }, null, p =>
        {
            if (Find(p.World, BNpcBaseId.UsurperP4) is not { } usurper || Find(p.World, BNpcBaseId.OracleP4) is not { } oracle) return;
            if (p.Crossed(4f) || p.Crossed(6f) || p.Crossed(172f) || p.Crossed(173.5f) || p.Crossed(174f)) targetable.Add((usurper.Targetable, oracle.Targetable));
            if (p.Crossed(172f) || p.Crossed(174f)) casting.Add(usurper.IsCasting || oracle.IsCasting);
        });
        Assert.Multiple(() =>
        {
            Assert.That(targetable, Is.EqualTo(new[] { (false, false), (true, false), (true, true), (false, true), (false, false) }));
            Assert.That(casting, Is.EqualTo(new[] { true, false }));
        });
    }

    [Test]
    public void TheWyrmStaysOnTheUsurperThroughCrystallizeTime()
        => FullPhaseProbe(_ => { }, 170f, p =>
        {
            if (p.Time < 91f || Find(p.World, BNpcBaseId.GreatWyrm) is not { } wyrm || Find(p.World, BNpcBaseId.UsurperP4) is not { } usurper) return;
            if (p.Crossed(100f) || p.Crossed(120f) || p.Crossed(140f) || p.Crossed(160f))
                Assert.That(Vector3.Distance(wyrm.Position, usurper.Position), Is.LessThan(0.5f), $"at {p.Time:F1}");
        });

    // Akh Rhai is placed at 6.6 on Darklit's own clock and goes off from 9.15 on.
    [Test]
    public void DarklitKeepsItsClockInTheFullPhase()
        => FullPhase(CasterDps)
            .TeleportAt(24f, to: new(0, 0))
            .ShouldKill(ActionId.AkhRhai, CasterDps)
            .ShouldKillNoOneElse();
}
