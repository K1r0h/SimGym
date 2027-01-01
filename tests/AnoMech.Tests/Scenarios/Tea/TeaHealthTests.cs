using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.EnemyActions;
using AnoMech.Core.Game.Party;
using AnoMech.Core.SimObjects;
using AnoMech.Scenarios.Tea;
using AnoMech.Scenarios.Tea.P2BjCc;
using AnoMech.Scenarios.Tea.P3AlexanderPrime;
using static AnoMech.Core.Game.Party.PartyRole;
using static AnoMech.Scenarios.Tea.TeaConstants;

namespace AnoMech.Tests;

// TEA on real numbers, at level 80.
public class TeaHealthTests
{
    private static ScenarioRun Run(Type scenario, int strat = 0, int seed = 8000, float until = float.PositiveInfinity, PartyRole player = OffTank, Action<ScenarioProbe>? probe = null)
        => ScenarioRun.Execute(scenario, strat, seed, new ScenarioRunOptions
        {
            PlayerRole = player,
            WriteArtifactsOnFailure = false,
            StopAt = until,
            Configure = c => { c.RealHealth = true; c.BotRaises = true; },
            Probe = probe,
        });

    [Test]
    public void ThePlannedMitigationCarriesThePartyThroughTheWholeFight([Range(0, 2)] int strat, [Range(8000, 8002)] int seed)
    {
        var run = Run(typeof(TeaFullPullScenario), strat, seed);
        Assert.That(run.Failure, Is.Null);
        Assert.That(run.Deaths, Is.Empty, run.ToString);
    }

    // The player's own actor keeps its level 100 pool.
    [Test]
    public void EveryoneHasTheirLevelEightyHp()
    {
        var seen = new Dictionary<PartyRole, uint>();
        Run(typeof(TeaP2BjCcScenario), until: 2f, probe: p =>
        {
            foreach (var role in Enum.GetValues<PartyRole>())
                if (p.Member(role)?.Health is { } health) seen[role] = health.MaxHp;
        });
        Assert.That(seen, Is.EquivalentTo(Enum.GetValues<PartyRole>().ToDictionary(role => role, role => DoppelHealth.MaxHealthFor(role, DoppelHealth.Level80))));
    }

    // Left at 46k, the client would go on showing it after the run.
    [Test]
    public void ThePlayersOwnBarIsSyncedForTheRunAndGivenBack()
    {
        uint before = 0, during = 0;
        AnoMech.Core.Native.Interfaces.IBattleCharaProxy? player = null;
        Run(typeof(TeaP2BjCcScenario), until: 2f, probe: p =>
        {
            player ??= Natives.BattleCharas.LocalPlayer;
            if (p.Crossed(1f)) during = player.MaxHealth;
        });
        before = DoppelHealth.MaxHealthFor(OffTank);
        Assert.That(during, Is.EqualTo(DoppelHealth.TankMaxHealth80));
        Assert.That(player!.MaxHealth, Is.EqualTo(before));
        Assert.That(player.Health, Is.EqualTo(before));
    }

    [Test]
    public void DivineSpearIsFiveTimesAsMuchOnAVulnerableTank()
    {
        int clean = 0, vulnerable = 0;
        Run(typeof(TeaP3AlexanderPrimeScenario), until: 3f, probe: p =>
        {
            if (!p.Crossed(1f)) return;
            var tank = p.Member(OffTank)!;
            clean = DamageModel.Unmitigated(TeaActions.DivineSpear, tank, 1);
            tank.AddStatus(StatusId.MagicVulnerabilityUp, 5f);
            vulnerable = DamageModel.Unmitigated(TeaActions.DivineSpear, tank, 1);
        });
        Assert.That(clean, Is.EqualTo(39_500));
        Assert.That(vulnerable, Is.EqualTo(192_400).Within(200));
    }

    // Both Photons leave their targets on 1 HP, and a swing before the heals would be a death nobody can help.
    [Test]
    public void TanksAreHealedUpBeforeTheFirstSwingAfterAPhoton([Range(8000, 8003)] int seed)
    {
        var run = Run(typeof(TeaP2BjCcScenario), seed: seed);
        Assert.That(run.Deaths, Is.Empty, run.ToString);
    }

    // With a human tank who never presses it, the bot tank does.
    [Test]
    public void DivineJudgmentIsSurvivedWithAHumanTank([Values(MainTank, OffTank)] PartyRole player)
        => Assert.That(Run(typeof(TeaP3AlexanderPrimeScenario), player: player).Deaths, Is.Empty);
}
