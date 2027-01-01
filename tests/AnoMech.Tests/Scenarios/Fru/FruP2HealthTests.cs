using AnoMech.Core.EnemyActions;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Party;
using AnoMech.Core.SimObjects;
using AnoMech.Scenarios.Fru;
using AnoMech.Scenarios.Fru.P2Usurper;
using static AnoMech.Core.Game.Party.PartyRole;

namespace AnoMech.Tests;

// FRU P2 on real numbers: the plan from the mit sheet carries the party, and what each hit does.
public class FruP2HealthTests
{
    private const ushort HallowedGround = 82;

    private static ScenarioRun Run(float until, Action<ScenarioProbe>? probe = null, int strat = 0, int seed = 7000)
        => ScenarioRun.Execute(typeof(FruP2FullScenario), strat, seed, new ScenarioRunOptions
        {
            PlayerRole = OffTank,
            WriteArtifactsOnFailure = false,
            StopAt = until,
            Configure = c => { c.RealHealth = true; c.BotRaises = true; },
            Probe = probe,
        });

    [Test]
    public void ThePlannedMitigationCarriesThePartyThroughThePhase([Values(0, 1, 2)] int strat, [Range(7000, 7003)] int seed)
    {
        var run = Run(265f, strat: strat, seed: seed);
        Assert.That(run.Failure, Is.Null);
        Assert.That(run.Elapsed, Is.GreaterThanOrEqualTo(264f));
        Assert.That(run.Deaths, Is.Empty, run.ToString);
    }

    // Pressed after Heavenly Strike it would miss the half thrown the other way.
    [Test]
    public void TheShieldForSinboundHolyReachesBothGroups([Values(0, 1, 2)] int strat)
    {
        var covered = 0;
        Run(50f, p =>
        {
            if (p.Crossed(49f)) covered = Enum.GetValues<PartyRole>().Count(role => p.Member(role)!.HasStatus(297) && p.Member(role)!.HasStatus(2711));
        }, strat);
        Assert.That(covered, Is.EqualTo(8));
    }

    // Unmitigated it is more than a damage dealer has.
    [Test]
    public void NobodySqueezesThroughDiamondDustBare()
    {
        var run = Run(36f, p => { if (p.Time > 17f) p.World.HealerBot.Mitigates = false; });
        Assert.That(run.Deaths.Select(d => d.Role), Is.SupersetOf(new[] { MeleeDpsA, MeleeDpsB, PhysRangedDps, CasterDps }));
        Assert.That(run.Deaths.Select(d => d.Role), Has.No.Member(MainTank));
    }

    [Test]
    public void HallowedGroundTakesBothSlaps()
    {
        var had = false;
        var lowest = 1f;
        Run(17f, p =>
        {
            if (p.Member(OffTank) is not { Health: { } health } tank) return;
            had |= tank.HasStatus(HallowedGround);
            lowest = MathF.Min(lowest, (float)health.Hp / health.MaxHp);
        });
        Assert.That(had);
        Assert.That(lowest, Is.EqualTo(1f));
    }

    // Everyone falls to it: no Damage Down, no raise.
    [Test]
    public void AnEnrageSparesNobody()
    {
        var run = Run(200f, p =>
        {
            // Nobody hits her.
            foreach (var role in Enum.GetValues<PartyRole>()) p.Member(role)?.AddStatus(PartyRaises.DamageDown, 30f);
        });
        Assert.That(run.Deaths.Where(d => d.Cause.Contains("Enrage")).Select(d => d.Role), Is.EquivalentTo(Enum.GetValues<PartyRole>()));
    }

    [Test]
    public void NoHitIsInTwoPhasesTables()
        => Assert.That(() => DamageProfile.Join(FruP1Damage.Profile, FruP2Damage.Profile, FruP3Damage.Profile, FruP4Damage.Profile, FruP5Damage.Profile), Throws.Nothing);

    // One mistake of a bot's is not the enrage: they die for a raise, and the damage checks are still met. The off tank
    // has the boss while the main tank is gone.
    [Test]
    public void ABotsOneMistakeStillMeetsTheChecks([Values(30f, 200f)] float at, [Values(PartyRole.MainTank, PartyRole.MeleeDpsA, PartyRole.CasterDps)] PartyRole who)
    {
        var died = false;
        var run = ScenarioRun.Execute(typeof(AnoMech.Scenarios.Fru.P2Usurper.FruP2FullScenario), 0, 9000, new ScenarioRunOptions
        {
            PlayerRole = PartyRole.OffTank,
            WriteArtifactsOnFailure = false,
            StopAt = 265f,
            Configure = c => { c.RealHealth = true; c.BotRaises = true; },
            Probe = p =>
            {
                if (p.Crossed(at)) Assert.That(p.Member(who)!.Die(40144u, "test"), Is.False);
                died |= p.Member(who)!.Dead;
            },
        });
        Assert.That(run.Failure, Is.Null);
        Assert.That(died, "raised to be rid of Damage Down");
        Assert.That(run.Elapsed, Is.GreaterThanOrEqualTo(264f), run.ToString);
    }
}
