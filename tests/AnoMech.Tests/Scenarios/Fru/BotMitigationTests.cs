using AnoMech.Core.Game.Party;
using AnoMech.Core.SimObjects;
using AnoMech.Scenarios.Fru.P1Fatebreaker;

namespace AnoMech.Tests;

// The bots' party mitigation in FRU P1, and that a debuff on the boss counts for whoever pressed it.
public class BotMitigationTests
{
    private const ushort Reprisal = 1193, Feint = 1195, Addle = 1203, Temperance = 1873, SacredSoil = 299, Troubadour = 1934;

    private static readonly (float At, ushort[] OnBoss, ushort[] OnParty)[] Expected =
    [
        (12.1f, [Reprisal, Feint], []),
        (47.7f, [], [SacredSoil]),
        (76.3f, [], [SacredSoil]),
        (84f, [Reprisal, Feint, Addle], [SacredSoil]),
        (103.7f, [], [Temperance, Troubadour]),
        (111.8f, [], [Temperance, Troubadour, SacredSoil]),
        (119.4f, [Reprisal, Feint], [Temperance]),
    ];

    [TestCase(0)]
    [TestCase(1)]
    [TestCase(2)]
    public void ThePlanIsUpForEveryRaidwide(int strat)
    {
        List<string> missing = [];
        var run = ScenarioRun.Execute(typeof(FruP1FullScenario), strat, 5, new ScenarioRunOptions
        {
            PlayerRole = PartyRole.OffTank,
            WriteArtifactsOnFailure = false,
            Probe = p =>
            {
                foreach (var (at, onBoss, onParty) in Expected)
                {
                    if (!p.Crossed(at)) continue;
                    var boss = p.World.Children.OfType<SimEnemy>().FirstOrDefault(e => e.IsActive && onBoss.All(e.HasStatus));
                    if (onBoss.Length > 0 && boss is null)
                        missing.Add($"t={at}: boss has " + string.Join(",", p.World.Children.OfType<SimEnemy>().SelectMany(e => e.ActiveStatuses).Select(s => s.StatusId)));
                    foreach (var status in onParty)
                        foreach (var member in p.World.Party.ActiveMembers())
                            if (!member.HasStatus(status)) missing.Add($"t={at}: {((ISimPartyMember)member).Role} lacks {status}");
                }
            },
        });
        Assert.That(missing, Is.Empty);
        Assert.That(run.Passed, Is.True, run.ToString);
    }

    // Reprisal alone on the boss, put there by hand: 73,650 × 0.9.
    [Test]
    public void ReprisalOnTheBossCutsTheHit()
    {
        var before = 0u;
        List<int> drops = [];
        var run = ScenarioRun.Execute(typeof(FruP1FatebreakerScenario), 0, 3, new ScenarioRunOptions
        {
            PlayerRole = PartyRole.MeleeDpsA,
            WriteArtifactsOnFailure = false,
            StopAt = 14f,
            Probe = p =>
            {
                p.World.HealerBot.Mitigates = false;
                foreach (var enemy in p.World.Children.OfType<SimEnemy>().Where(e => e.Targetable))
                {
                    if (p.Time > 11f && !enemy.HasStatus(Reprisal)) enemy.AddStatus(Reprisal, 10f);
                }
                if (p.Member(PartyRole.MeleeDpsA) is not { Health: { } health }) return;
                if (health.Hp < before) drops.Add((int)(before - health.Hp));
                before = health.Hp;
            },
        });
        Assert.That(run.Failure, Is.Null);
        Assert.That(drops, Has.Some.EqualTo(66_285));
    }

    // The player's own share is theirs: a human tank gets no Reprisal pressed for them.
    [Test]
    public void AHumansPressesAreLeftToThem()
    {
        var seen = false;
        ScenarioRun.Execute(typeof(FruP1FatebreakerScenario), 0, 3, new ScenarioRunOptions
        {
            PlayerRole = PartyRole.MainTank,
            UserActionsEnabled = true,
            WriteArtifactsOnFailure = false,
            StopAt = 12f,
            Takeovers = [new Takeover(5f, null)],
            Probe = p => seen |= p.World.Children.OfType<SimEnemy>().Any(e => e.HasStatus(Reprisal)),
        });
        Assert.That(seen, Is.False);
    }
}
