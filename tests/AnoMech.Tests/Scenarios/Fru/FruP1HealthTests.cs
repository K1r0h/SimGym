using AnoMech.Core.Game;
using AnoMech.Core.Game.Party;
using AnoMech.Scenarios;
using AnoMech.Scenarios.Fru.P1Fatebreaker;

namespace AnoMech.Tests;

// FRU P1 on the strat's AI, with RealHealth on: the boss's hits take the profile's numbers off the
// player's HP, cut by the mitigation they hold and soaked by their shields first.
public class FruP1HealthTests
{
    private const ushort Rampart = 1191;          // 20% off everything
    private const ushort BlackestNight = 1178;    // a shield: 25% of max HP

    private static ScenarioRun Run(PartyRole role, Action<ScenarioProbe>? probe = null, Action<Configuration>? configure = null)
        => ScenarioRun.Execute(typeof(FruP1FatebreakerScenario), 0, 3, new ScenarioRunOptions
        {
            PlayerRole = role,
            WriteArtifactsOnFailure = false,
            StopAt = 30f,
            Probe = probe,
            Configure = configure,
        });

    // The player's HP each frame, and every drop in it.
    private sealed class HpLog
    {
        private readonly List<uint> points = [];
        public uint Start => points.Count > 0 ? points[0] : 0;

        public List<int> Drops
        {
            get
            {
                var drops = new List<int>();
                for (var i = 1; i < points.Count; i++)
                    if (points[i] < points[i - 1]) drops.Add((int)(points[i - 1] - points[i]));
                return drops;
            }
        }

        public void Sample(ScenarioProbe p, PartyRole role)
        {
            if (p.Member(role) is { Health: { } health }) points.Add(health.Hp);
        }
    }

    [Test]
    public void TheDpsPlayerTakesCyclonicBreaksNumberOffTheirPool()
    {
        var log = new HpLog();
        var run = Run(PartyRole.MeleeDpsA, p => log.Sample(p, PartyRole.MeleeDpsA), c => c.RealHealth = true);
        Assert.Multiple(() =>
        {
            Assert.That(run.Failure, Is.Null);
            Assert.That(log.Start, Is.EqualTo(162_000), "the DPS pool");
            // The DPS Cyclonic Break: 73,650 unmitigated.
            Assert.That(log.Drops, Has.Some.EqualTo(73_650));
        });
    }

    [Test]
    public void RampartCutsTheHitByAFifth()
    {
        var log = new HpLog();
        var up = false;
        var run = Run(PartyRole.MeleeDpsA, p =>
        {
            if (!up && p.Member(PartyRole.MeleeDpsA) is { } me && p.Time > 1f)
            {
                me.AddStatus(Rampart, 30f);
                up = true;
            }
            log.Sample(p, PartyRole.MeleeDpsA);
        }, c => c.RealHealth = true);
        Assert.Multiple(() =>
        {
            Assert.That(run.Failure, Is.Null);
            // 73,650 × 0.8 = 58,920.
            Assert.That(log.Drops, Has.Some.EqualTo(58_920));
        });
    }

    [Test]
    public void AShieldSoaksTheHitBeforeHp()
    {
        var log = new HpLog();
        var up = false;
        var run = Run(PartyRole.MeleeDpsA, p =>
        {
            if (!up && p.Member(PartyRole.MeleeDpsA) is { } me && me.Health is { } h && p.Time > 1f)
            {
                // The Blackest Night's shield: its status, and the bucket the status's amount goes into.
                me.AddStatus(BlackestNight, 30f);
                h.AddAbsorb(BlackestNight, 20_000);
                up = true;
            }
            log.Sample(p, PartyRole.MeleeDpsA);
        }, c => c.RealHealth = true);
        Assert.Multiple(() =>
        {
            Assert.That(run.Failure, Is.Null);
            // 73,650 less the 20,000 shield.
            Assert.That(log.Drops, Has.Some.EqualTo(53_650));
        });
    }

    [Test]
    public void OffTheHitStaysOnTheLegacyPath()
    {
        uint hp = 0;
        var run = Run(PartyRole.MeleeDpsA, p => hp = p.Member(PartyRole.MeleeDpsA) is { } me ? me.Proxy?.Health ?? hp : hp);
        Assert.Multiple(() =>
        {
            Assert.That(run.Failure, Is.Null);
            // The plain 100k doppel, untouched: the hit is only the legacy flytext.
            Assert.That(hp, Is.EqualTo(100_000));
            Assert.That(run.Deaths.Where(d => d.Role == PartyRole.MeleeDpsA && d.ActionId == 40145), Is.Empty);
        });
    }
}
