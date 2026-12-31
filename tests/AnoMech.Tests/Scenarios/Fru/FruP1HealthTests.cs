using AnoMech.Scenarios.Fru;
using AnoMech.Core.SimObjects;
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

    private static ScenarioRun Run(PartyRole role, Action<ScenarioProbe>? probe = null, Action<Configuration>? configure = null, bool userActions = false,
        IReadOnlyList<Takeover>? takeovers = null, float? stopAt = 30f)
        => ScenarioRun.Execute(typeof(FruP1FatebreakerScenario), 0, 3, new ScenarioRunOptions
        {
            PlayerRole = role,
            UserActionsEnabled = userActions,
            WriteArtifactsOnFailure = false,
            StopAt = stopAt,
            Takeovers = takeovers ?? [],
            // The numbers are the bare hits': nobody mitigates for the party.
            Probe = p =>
            {
                p.World.HealerBot.Mitigates = false;
                probe?.Invoke(p);
            },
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
        var run = Run(PartyRole.MeleeDpsA, p => hp = p.Member(PartyRole.MeleeDpsA) is { } me ? me.Proxy?.Health ?? hp : hp, c => c.RealHealth = false);
        Assert.Multiple(() =>
        {
            Assert.That(run.Failure, Is.Null);
            // The plain 100k doppel, untouched: the hit is only the legacy flytext.
            Assert.That(hp, Is.EqualTo(100_000));
            Assert.That(run.Deaths.Where(d => d.Role == PartyRole.MeleeDpsA && d.ActionId == 40145), Is.Empty);
        });
    }

    [Test]
    public void AShieldStatusThatRunsOutLeavesNoBucketBehind()
    {
        var log = new HpLog();
        var up = false;
        var run = Run(PartyRole.MeleeDpsA, p =>
        {
            if (!up && p.Member(PartyRole.MeleeDpsA) is { } me && me.Health is { } h && p.Time > 0.1f)
            {
                // The Blackest Night: status and the bucket it opens, timed to run out before the hit.
                me.AddStatus(BlackestNight, 1f);
                h.AddAbsorb(BlackestNight, 20_000);
                up = true;
            }
            log.Sample(p, PartyRole.MeleeDpsA);
        }, c => c.RealHealth = true);
        Assert.Multiple(() =>
        {
            Assert.That(run.Failure, Is.Null);
            // The shield expired before Cyclonic Break landed, so it soaks nothing: the whole 73,650 lands.
            Assert.That(log.Drops, Has.Some.EqualTo(73_650));
        });
    }

    [Test]
    public void ABucketWhoseStatusIsGoneIsNotCounted()
    {
        var log = new HpLog();
        var up = false;
        var removed = false;
        var run = Run(PartyRole.MeleeDpsA, p =>
        {
            if (!up && p.Member(PartyRole.MeleeDpsA) is { } me && me.Health is { } h && p.Time > 0.1f)
            {
                me.AddStatus(BlackestNight, 30f);
                h.AddAbsorb(BlackestNight, 20_000);
                up = true;
            }
            else if (up && !removed && p.Member(PartyRole.MeleeDpsA) is { } m2 && m2.Health is { } h2 && p.Time > 0.2f)
            {
                // Taken off without the bucket being drained (the status ends; its bucket goes with it).
                m2.RemoveStatus(BlackestNight);
                removed = true;
            }
            log.Sample(p, PartyRole.MeleeDpsA);
        }, c => c.RealHealth = true);
        Assert.Multiple(() =>
        {
            Assert.That(run.Failure, Is.Null);
            Assert.That(log.Drops, Has.Some.EqualTo(73_650));
        });
    }

    [Test]
    public void APoolTooSmallForTheHitDiesFromIt()
    {
        var log = new HpLog();
        var run = Run(PartyRole.MeleeDpsA, p =>
        {
            // Leave the DPS 50k: a 73,650 hit empties the pool.
            if (p.Member(PartyRole.MeleeDpsA) is { Health: { } h } me && p.Time > 0.1f && h.Hp > 50_000) h.SetHp(50_000);
            log.Sample(p, PartyRole.MeleeDpsA);
        }, c => c.RealHealth = true);
        Assert.Multiple(() =>
        {
            Assert.That(run.Failure, Is.Null);
            Assert.That(run.Deaths.Where(d => d.Role == PartyRole.MeleeDpsA && d.ActionId == 40145), Is.Not.Empty, "the hit emptied the pool");
        });
    }

    [Test]
    public void GodModeLeavesThePoolAtItsLastState()
    {
        var log = new HpLog();
        var run = Run(PartyRole.MeleeDpsA, p =>
        {
            p.Game.GodMode = true;
            log.Sample(p, PartyRole.MeleeDpsA);
        }, c => c.RealHealth = true);
        Assert.Multiple(() =>
        {
            Assert.That(run.Failure, Is.Null);
            Assert.That(run.Deaths, Is.Empty, "godmode saves them");
            // Each hit still takes its number off the pool: the first is Cyclonic Break's 73,650.
            Assert.That(log.Drops, Has.Some.EqualTo(73_650));
            Assert.That(log.Drops, Has.All.Positive, "the pool never goes past 0 or wraps");
        });
    }

    [Test]
    public void AnEmptyPoolIsStillAZeroHpNotAZombie()
    {
        // Overkill lands on HP as the full hit: a 162k DPS untouched by shields dies to the 73,650.
        var log = new HpLog();
        var run = Run(PartyRole.MeleeDpsA, p =>
        {
            if (p.Member(PartyRole.MeleeDpsA) is { Health: { } h } me && p.Time > 0.1f && h.Hp > 20_000) h.SetHp(20_000);
            log.Sample(p, PartyRole.MeleeDpsA);
        }, c => c.RealHealth = true);
        Assert.Multiple(() =>
        {
            Assert.That(run.Failure, Is.Null);
            Assert.That(run.Deaths.Where(d => d.Role == PartyRole.MeleeDpsA && d.ActionId == 40145), Is.Not.Empty);
            Assert.That(log.Drops, Has.Some.EqualTo(20_000), "the drop is clamped to the pool, not the hit");
        });
    }

    [Test]
    public void AShieldWhoseStatusBreaksAtResolveStillSoaksTheHit()
    {
        // UserActions on and a shield status with a Broken hook: a hit the pool would take down to 0 is
        // worked out against the bucket, and the bucket still soaks it at impact even though the shared
        // status list saw the shield there at resolve.
        var log = new HpLog();
        var up = false;
        var run = Run(PartyRole.MeleeDpsA, p =>
        {
            if (!up && p.Member(PartyRole.MeleeDpsA) is { } me && me.Health is { } h && p.Time > 1f)
            {
                var status = me.AddStatus(BlackestNight, 30f);
                status.Broken = () => { };
                h.AddAbsorb(BlackestNight, 20_000);
                up = true;
            }
            log.Sample(p, PartyRole.MeleeDpsA);
        }, c => c.RealHealth = true, userActions: true);
        Assert.Multiple(() =>
        {
            Assert.That(run.Failure, Is.Null);
            // 73,650 less the 20,000 bucket.
            Assert.That(log.Drops, Has.Some.EqualTo(53_650));
        });
    }

    [Test]
    public void AShieldStatusWithAReductionDoesNotAlsoPayTwice()
    {
        // A shield that is a reduction too: the bucket soaks and the reduction cuts, once each.
        var log = new HpLog();
        var up = false;
        var run = Run(PartyRole.MeleeDpsA, p =>
        {
            if (!up && p.Member(PartyRole.MeleeDpsA) is { } me && me.Health is { } h && p.Time > 1f)
            {
                me.AddStatus(Rampart, 30f);
                h.AddAbsorb(BlackestNight, 20_000);
                me.AddStatus(BlackestNight, 30f);
                up = true;
            }
            log.Sample(p, PartyRole.MeleeDpsA);
        }, c => c.RealHealth = true);
        Assert.Multiple(() =>
        {
            Assert.That(run.Failure, Is.Null);
            // 73,650 × 0.8 = 58,920, less the 20,000 bucket.
            Assert.That(log.Drops, Has.Some.EqualTo(38_920));
        });
    }

    [Test]
    public void DiesAtZero()
    {
        var froze = false;
        uint? hpAtDeath = null;
        var run = Run(PartyRole.OffTank, p =>
        {
            // Leave the human tank 30k with no mit: Cyclonic Break's 44,100 empties their pool.
            if (p.Crossed(11.6f) && p.Member(PartyRole.OffTank) is { Health: { } h }) h.SetHp(30_000);
            if (p.Member(PartyRole.OffTank) is { Dead: true, Health: { } dead } && hpAtDeath is null) hpAtDeath = dead.Hp;
            if (p.Game.Paused) froze = true;
        }, c => c.RealHealth = true, userActions: true, takeovers: [new Takeover(11.5f, null)]);
        Assert.Multiple(() =>
        {
            Assert.That(run.Failure, Is.Null);
            Assert.That(run.Deaths.Where(d => d.Role == PartyRole.OffTank && d.ActionId == 40145), Is.Not.Empty);
            Assert.That(hpAtDeath, Is.EqualTo(0u));
            Assert.That(froze, Is.True, "freeze fires after HP-based death");
        });
    }

    [Test]
    public void GodModeSurvivesWithOneHp()
    {
        uint hp = 0;
        uint proxyHp = 0;
        var dead = true;
        var froze = false;
        List<string> issues = [];
        var run = Run(PartyRole.OffTank, p =>
        {
            p.Game.GodMode = true;
            p.World.HealerBot.Enabled = false;
            if (p.Crossed(11.6f) && p.Member(PartyRole.OffTank) is { Health: { } h }) h.SetHp(30_000);
            if (p.Member(PartyRole.OffTank) is { Health: { } cur } me)
            {
                hp = cur.Hp;
                proxyHp = me.Proxy?.Health ?? 0;
                dead = me.Dead;
            }
            if (p.Game.LastRun is { } session) issues = session.Issues.Select(i => i.Description).ToList();
            if (p.Game.Paused) froze = true;
        }, c => c.RealHealth = true, userActions: true, takeovers: [new Takeover(11.5f, null)], stopAt: 13.5f);
        Assert.Multiple(() =>
        {
            Assert.That(run.Failure, Is.Null);
            Assert.That(run.Deaths, Is.Empty, "godmode prevents death");
            Assert.That(dead, Is.False);
            Assert.That(hp, Is.EqualTo(1u));
            Assert.That(proxyHp, Is.EqualTo(1u));
            Assert.That(issues, Is.Not.Empty, "OnDeathReported still fires so the user learns");
            Assert.That(froze, Is.False);
        });
    }

    // Burnished Glory bleeds for five ticks, each cut by what was up as it landed and not by what comes after.
    [Test]
    public void TheBleedTicksFiveTimesByTheMitigationItLandedOn()
    {
        List<(float At, int Loss)> ticks = [];
        uint before = 0;
        float? shown = null;
        var run = ScenarioRun.Execute(typeof(FruP1FullScenario), 0, 3, new ScenarioRunOptions
        {
            PlayerRole = PartyRole.MeleeDpsA,
            WriteArtifactsOnFailure = false,
            StopAt = 104f,
            Probe = p =>
            {
                // Only the test's own mitigation from here, and what came before has run out by the cast.
                if (p.Crossed(48f)) p.World.HealerBot.Mitigates = p.World.HealerBot.Enabled = false;
                var me = p.Member(PartyRole.MeleeDpsA)!;
                var bleed = me.FindStatus(FruConstants.StatusId.BurnishedGloryBleeding);
                if (p.Crossed(79.5f))
                    p.World.Children.OfType<SimEnemy>().First(e => e is { IsActive: true, Targetable: true, Dead: false }).AddStatus(1193, 10f);
                if (shown is null && bleed is { Hidden: false })
                {
                    shown = p.Time;
                    me.AddStatus(1873, 20f);
                }
                // The hit itself lands as the bleed shows.
                else if (shown is { } since && p.Time > since + 0.1f && me.Health!.Hp < before) ticks.Add((p.Time - since, (int)(before - me.Health.Hp)));
                foreach (var role in Enum.GetValues<PartyRole>())
                    if (p.Member(role)?.Health is { } health) health.SetHp(health.MaxHp);
                before = me.Health!.Hp;
            },
        });
        var seen = $"shown {shown}: " + string.Join(" ", ticks);
        TestContext.Out.WriteLine("BLEED " + seen);
        Assert.That(run.Failure, Is.Null);
        Assert.That(run.Deaths, Is.Empty, run.ToString);
        Assert.That(ticks, Has.Count.EqualTo(5), seen);
        Assert.That(ticks.Select(t => t.Loss), Has.All.EqualTo(78_300).Within(1), seen);
    }
}
