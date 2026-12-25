using AnoMech.Core.Game.Party;
using AnoMech.Core.SimObjects;
using AnoMech.Scenarios.Fru.P3Oracle;
using static AnoMech.Core.Game.Party.PartyRole;
using static AnoMech.Scenarios.Fru.FruConstants;
using static AnoMech.Tests.NegativeRun;

namespace AnoMech.Tests;

//    5.00 Hell's Judgment, from (0,10).
//   12.25 Ultimate Relativity's own clock begins; the hourglasses are gone by 74.8.
//   82.70 Black Halo on the main tank north; it hits at 87.7.
//   92.97 Apocalypse's own clock begins; its first wave goes off in the middle at 126.27.
//  152.76 Memory's End, which the party lives through at 162.8.
//  166.30 the Oracle can't be targeted; at 178.82 she is gone.
public class FruP3FullScenarioTests
{
    private const float ApocalypseStart = 92.97f;

    private static NegativeRun<FruP3FullScenario> FullPhase(PartyRole player, Action<FruP3StateOverrides>? tweak = null)
        => Negative<FruP3FullScenario>(player).Overrides<FruP3StateOverrides>(o => tweak?.Invoke(o));

    [Test]
    public void StandingWithTheMainTankForBlackHaloDies()
        => FullPhase(CasterDps)
            .TeleportAt(87f, to: new(0.5f, -6))
            .ShouldKill(ActionId.BlackHalo, CasterDps)
            .ShouldKillNoOneElse();

    [Test]
    public void TheOffTankMayShareBlackHalo()
    {
        var alive = 0;
        ScenarioRun.Execute(typeof(FruP3FullScenario), 0, 1, new ScenarioRunOptions
        {
            StopAt = 90f,
            Probe = p =>
            {
                if (p.Crossed(87f)) p.World.Party.Get(OffTank)!.SetPosition(new System.Numerics.Vector3(0.5f, 0, -6f));
                alive = p.World.Party.ActiveMembers().Count();
            },
        });
        Assert.That(alive, Is.EqualTo(8));
    }

    [Test]
    public void ApocalypseKeepsItsClockInTheFullPhase()
        => FullPhase(CasterDps, o => o.Apocalypse.Rotation = 0)
            .TeleportAt(ApocalypseStart + 33.1f, to: new(0, 1))
            .ShouldKill(ActionId.Apocalypse, CasterDps);

    [TestCase(0)]
    [TestCase(1)]
    public void SheCastsOnRetailsTimes(int strat)
    {
        var casts = new List<(uint Id, float At)>();
        uint current = 0;
        ScenarioRun.Execute(typeof(FruP3FullScenario), strat, 1, new ScenarioRunOptions
        {
            Probe = p =>
            {
                var id = p.World.Children.OfType<SimEnemy>().FirstOrDefault(e => e.BNpcBaseId == BNpcBaseId.OracleP3 && e.IsActive) is { IsCasting: true } oracle ? oracle.CastActionId : 0;
                if (id != 0 && id != current) casts.Add((id, p.Time));
                current = id;
            },
        });
        (uint Id, float At)[] retail =
        [
            (ActionId.HellsJudgment, 5f), (ActionId.UltimateRelativity, 13.25f), (ActionId.Speed, 27.39f), (ActionId.ShellCrusherCast, 68.06f),
            (ActionId.ShockwavePulsar, 74.57f), (ActionId.BlackHalo, 82.7f), (ActionId.SpellInWaitingRefrain, 95.07f), (ActionId.DarkWaterCast, 100.2f),
            (ActionId.ApocalypseCast, 108.34f), (ActionId.SpiritTakerCast, 114.47f), (ActionId.DarkEruptionCast, 123.95f), (ActionId.DarkestDanceCast, 131.63f),
            (ActionId.ShockwavePulsar, 144.07f), (ActionId.MemorysEndCast, 152.76f),
        ];
        Assert.That(casts.Select(c => c.Id), Is.EqualTo(retail.Select(c => c.Id)));
        Assert.Multiple(() =>
        {
            foreach (var ((id, at), real) in casts.Zip(retail)) Assert.That(at, Is.EqualTo(real.At).Within(0.25f), $"action {id}");
        });
    }

    [Test]
    public void TheHourglassesAreGoneBeforeBlackHalo()
    {
        var up = new List<int>();
        ScenarioRun.Execute(typeof(FruP3FullScenario), 0, 1, new ScenarioRunOptions
        {
            StopAt = 80f,
            Probe = p =>
            {
                if (p.Crossed(60f) || p.Crossed(75f))
                    up.Add(p.World.Children.OfType<SimEnemy>().Count(e => e.BNpcBaseId == BNpcBaseId.SorrowsHourglassP3 && e.IsActive));
            },
        });
        Assert.That(up, Is.EqualTo(new[] { 8, 0 }));
    }

    [Test]
    public void SheIsGoneAtTheEnd()
    {
        var targetable = new List<bool>();
        float? lastSeen = null;
        ScenarioRun.Execute(typeof(FruP3FullScenario), 0, 1, new ScenarioRunOptions
        {
            Probe = p =>
            {
                if (p.World.Children.OfType<SimEnemy>().FirstOrDefault(e => e.BNpcBaseId == BNpcBaseId.OracleP3 && e.IsActive) is not { } oracle) return;
                lastSeen = p.Time;
                if (p.Crossed(4f) || p.Crossed(6f) || p.Crossed(166f) || p.Crossed(167f)) targetable.Add(oracle.Targetable);
            },
        });
        Assert.Multiple(() =>
        {
            Assert.That(targetable, Is.EqualTo(new[] { false, true, true, false }));
            Assert.That(lastSeen, Is.EqualTo(178.82f).Within(0.1f));
        });
    }
}
