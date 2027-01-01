using AnoMech.Core.Game;
using AnoMech.Core.Game.Party;
using AnoMech.Scenarios.Fru.P3Oracle;
using static AnoMech.Core.Game.Party.PartyRole;

namespace AnoMech.Tests;

// FRU P3 on real numbers: the plan from the mit sheet carries the party, and what each hit does.
public class FruP3HealthTests
{
    private static ScenarioRun Run(float until, Action<ScenarioProbe>? probe = null, int strat = 0, int seed = 8000)
        => ScenarioRun.Execute(typeof(FruP3FullScenario), strat, seed, new ScenarioRunOptions
        {
            PlayerRole = OffTank,
            WriteArtifactsOnFailure = false,
            StopAt = until,
            Configure = c => { c.RealHealth = true; c.BotRaises = true; },
            Probe = probe,
        });

    [Test]
    public void ThePlannedMitigationCarriesThePartyThroughThePhase([Values(0, 1, 2)] int strat, [Range(8000, 8003)] int seed)
    {
        var run = Run(172f, strat: strat, seed: seed);
        Assert.That(run.Failure, Is.Null);
        Assert.That(run.Elapsed, Is.GreaterThanOrEqualTo(171f));
        Assert.That(run.Deaths, Is.Empty, run.ToString);
    }

    [Test]
    public void HellsJudgmentLeavesEveryoneOnOneHpAndNobodyDead()
    {
        var onOne = new HashSet<PartyRole>();
        var run = Run(12f, p =>
        {
            foreach (var role in Enum.GetValues<PartyRole>())
                if (p.Member(role)?.Health is { Hp: 1 }) onOne.Add(role);
        });
        Assert.That(onOne, Is.EquivalentTo(Enum.GetValues<PartyRole>()));
        Assert.That(run.Deaths, Is.Empty);
    }

    // The healers have from Hell's Judgment until then.
    [Test]
    public void NobodyIsHealedInTimeForUltimateRelativityWithoutHealers()
    {
        var run = Run(26f, p => p.World.HealerBot.Enabled = false);
        Assert.That(run.Deaths.Select(d => d.Role), Is.SupersetOf(new[] { MeleeDpsA, MeleeDpsB, PhysRangedDps, CasterDps }));
    }

    // JP and LPDU have both tanks take Black Halo, NA the main tank alone.
    [Test]
    public void BothTanksKeepAMarginOnBlackHalo([Values(0, 1, 2)] int strat)
    {
        var lowest = 1f;
        Run(90f, p =>
        {
            if (p.Time < 86f) return;
            foreach (var role in new[] { MainTank, OffTank })
                if (p.Member(role)?.Health is { } health) lowest = MathF.Min(lowest, (float)health.Hp / health.MaxHp);
        }, strat);
        Assert.That(lowest, Is.GreaterThan(0.2f));
    }
}
