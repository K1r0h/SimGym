using AnoMech.Core.EnemyActions;
using AnoMech.Core.Game.Party;
using AnoMech.Core.SimObjects;
using AnoMech.Core.UserActions;
using AnoMech.Scenarios.Tea.P1LivingLiquid;
using static AnoMech.Core.Game.Party.PartyRole;
using static AnoMech.Scenarios.Tea.TeaConstants;

namespace AnoMech.Tests;

// On Living Liquid, whose first Cascade (a raidwide, cast from 14.3 s) hits everybody once.
public class CoverAndWalkingDeadTests
{
    private const float CascadeStarts = 14f, CascadeIsOver = 21f;

    private static ScenarioRun Run(float until, Action<ScenarioProbe> probe, PartyRole player = OffTank)
        => ScenarioRun.Execute(typeof(TeaP1LivingLiquidScenario), 0, 3, new ScenarioRunOptions
        {
            PlayerRole = player,
            WriteArtifactsOnFailure = false,
            StopAt = until,
            Configure = c => c.RealHealth = true,
            Probe = probe,
        });

    // The hits that took HP during Cascade, by who lost it.
    private static List<PartyRole> HitsOfCascade(bool covered)
    {
        var lost = new List<PartyRole>();
        var listens = false;
        void OnDamaged(SimCharacter who, int loss)
        {
            if (listens && loss > 1_000 && who is ISimPartyMember member) lost.Add(member.Role);
        }
        DamageModel.Damaged += OnDamaged;
        try
        {
            Run(CascadeIsOver, p =>
            {
                listens = p.Time > CascadeStarts + 2f;
                if (!covered || !p.Crossed(CascadeStarts)) return;
                p.Member(OffTank)!.AddStatus(Cover.Covering, 12f);
                p.Member(PhysRangedDps)!.AddStatus(Cover.Covered, 12f).ShownAsFrom(p.Member(OffTank)!);
            });
        }
        finally
        {
            DamageModel.Damaged -= OnDamaged;
        }
        return lost;
    }

    [Test]
    public void ThePaladinTakesTheCoveredOnesHitOnTopOfTheirOwn()
    {
        int Of(List<PartyRole> hits, PartyRole who) => hits.Count(role => role == who);
        var without = HitsOfCascade(covered: false);
        var with = HitsOfCascade(covered: true);
        Assert.That(Of(without, PhysRangedDps), Is.GreaterThan(0));
        Assert.That(Of(with, PhysRangedDps), Is.Zero);
        Assert.That(Of(with, OffTank), Is.EqualTo(Of(without, OffTank) + Of(without, PhysRangedDps)));
        Assert.That(Of(with, CasterDps), Is.EqualTo(Of(without, CasterDps)));
    }

    [Test]
    public void CoverNeedsItsPaladinAliveAndWithinTwentyYalms()
    {
        var seen = new List<bool>();
        Run(6f, p =>
        {
            if (!p.Crossed(5f)) return;
            var boss = p.World.Children.OfType<SimEnemy>().First(e => e.BNpcBaseId == BNpcBaseId.LivingLiquid);
            var (paladin, ally) = (p.Member(OffTank)!, p.Member(PhysRangedDps)!);
            bool Takes() => Cover.TakerFor(boss, ally) == paladin;
            var covered = ally.AddStatus(Cover.Covered, 12f).ShownAsFrom(paladin);
            seen.Add(Takes());   // not covering
            paladin.AddStatus(Cover.Covering, 12f);
            paladin.SetPosition(ally.Position + new System.Numerics.Vector3(19f, 0f, 0f));
            seen.Add(Takes());
            paladin.SetPosition(ally.Position + new System.Numerics.Vector3(21f, 0f, 0f));
            seen.Add(Takes());
            paladin.SetPosition(ally.Position);
            covered.ShownAsFrom(p.Member(MainTank)!);
            seen.Add(Takes());   // somebody else's
            seen.Add(Cover.TakerFor(ally, ally) is not null);   // not an enemy's
        });
        Assert.That(seen, Is.EqualTo(new[] { false, true, false, false, false }));
    }

    [Test]
    public void WalkingDeadBecomesUndeadRebirthWithAFullBarOfHealing()
    {
        var states = new List<(bool Walking, bool Rebirth)>();
        uint hp = 0;
        var run = Run(18f, p =>
        {
            var tank = p.Member(MainTank)!;
            if (p.Crossed(3f))
            {
                tank.AddStatus(LivingDead.Status, 10f);
                LivingDead.Turn(tank);
                hp = tank.Health!.Hp;
                var half = (int)tank.Health.MaxHp / 2;
                tank.HealBy(half);
                states.Add((tank.HasStatus(LivingDead.WalkingDead), tank.HasStatus(LivingDead.UndeadRebirth)));
                tank.Health.SetHp(1);
                tank.HealBy(half + 1);
                states.Add((tank.HasStatus(LivingDead.WalkingDead), tank.HasStatus(LivingDead.UndeadRebirth)));
            }
            if (p.Crossed(14f)) states.Add((tank.HasStatus(LivingDead.WalkingDead), tank.HasStatus(LivingDead.UndeadRebirth)));
        }, MainTank);
        Assert.That(hp, Is.EqualTo(1), "on the last HP");
        Assert.That(states, Is.EqualTo(new[] { (true, false), (false, true), (false, false) }));
        Assert.That(run.Deaths.Where(d => d.ToString()!.Contains("Walking Dead")), Is.Empty);
    }

    // At a full bar every heal is wasted, so none of it counts.
    [TestCase(MainTank, true)]
    [TestCase(OffTank, false)]
    public void WithoutTheHealingThePlayerDiesAsItRunsOut(PartyRole player, bool dies)
    {
        float? diedAt = null;
        Run(16f, p =>
        {
            var tank = p.Member(MainTank)!;
            if (p.Crossed(3f))
            {
                tank.AddStatus(LivingDead.Status, 10f);
                LivingDead.Turn(tank);
            }
            if (p.Time >= 3f && p.Time < 13.5f && tank.Health is { } health && tank.IsAlive()) health.SetHp(health.MaxHp);
            if (diedAt is null && !tank.IsAlive()) diedAt = p.Time;
        }, player);
        if (dies) Assert.That(diedAt, Is.EqualTo(13f).Within(0.2f));
        else Assert.That(diedAt, Is.Null, "a bot always gets there");
    }
}
