using AnoMech.Core.Game;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.SimObjects;
using AnoMech.Scenarios.Fru.P1Fatebreaker;
using static AnoMech.Core.Game.Party.PartyRole;

namespace AnoMech.Tests;

// A bot who dies with nobody to blame is raised and the run goes on.
public class PartyRaisesTests
{
    private const ushort Weakness = 43, BrinkOfDeath = 44, Transcendent = 418;

    private static ScenarioRun Run(float until, Action<ScenarioProbe> probe, int seed = 3, bool raises = true, float killable = 0f)
        => ScenarioRun.Execute(typeof(FruP1FullScenario), 0, seed, new ScenarioRunOptions
        {
            PlayerRole = OffTank,
            WriteArtifactsOnFailure = false,
            StopAt = until,
            Configure = c => { c.RealHealth = true; c.BotRaises = raises; },
            Probe = probe,
        });

    private static void Kill(ScenarioProbe p, PartyRole role) => p.Game.Kill((ISimPartyMember)p.Member(role)!, "test");

    [Test]
    public void ABotIsRaisedAndPlaysOn()
    {
        float? upAt = null;
        float share = 0f, distance = float.MaxValue;
        bool weak = false;
        var run = Run(50f, p =>
        {
            var bot = p.Member(PhysRangedDps)!;
            if (p.Crossed(8f)) Kill(p, PhysRangedDps);
            if (p.Time < 8.1f || bot.Dead || upAt is not null) return;
            upAt = p.Time;
            share = (float)bot.Health!.Hp / bot.Health.MaxHp;
            weak = bot.HasStatus(Weakness) && bot.HasStatus(Transcendent);
            distance = new[] { RegenHealer, ShieldHealer }.Min(h => System.Numerics.Vector3.Distance(p.Member(h)!.Position, bot.Position));
        });
        Assert.That(run.Failure, Is.Null);
        Assert.That(run.Elapsed, Is.GreaterThanOrEqualTo(50f), "the run plays on");
        Assert.That(upAt, Is.InRange(11f, 14f));
        Assert.That(share, Is.InRange(0.15f, 0.65f));
        Assert.That(weak);
        Assert.That(distance, Is.LessThan(6f), "beside whoever raised them");
    }

    [Test]
    public void ASecondDeathInWeaknessLeavesBrinkOfDeath()
    {
        var brink = false;
        Run(40f, p =>
        {
            if (p.Crossed(8f) || p.Crossed(24f)) Kill(p, PhysRangedDps);
            brink |= p.Member(PhysRangedDps)!.HasStatus(BrinkOfDeath);
        });
        Assert.That(brink);
    }

    [Test]
    public void NothingHurtsThemAsTheyGetUp()
    {
        var tried = false;
        Run(20f, p =>
        {
            if (p.Crossed(8f)) Kill(p, PhysRangedDps);
            if (tried || !p.Member(PhysRangedDps)!.HasStatus(Transcendent)) return;
            tried = true;
            Kill(p, PhysRangedDps);
            Assert.That(p.Member(PhysRangedDps)!.Dead, Is.False);
        });
        Assert.That(tried);
    }

    [Test]
    public void WithoutHealersTheRunEnds()
        => Assert.That(Run(40f, p => { if (p.Crossed(8f)) { Kill(p, RegenHealer); Kill(p, ShieldHealer); } }).Elapsed, Is.LessThan(20f));

    // The drill: a bot walks into the player's lightning, both die, and the player is asked.
    [TestCase(true)]
    [TestCase(false)]
    public void ThePlayerIsAskedAndDecides(bool accepts)
    {
        RaiseDrill.Armed = true;
        string? from = null;
        float diedAt = 0f, upAt = 0f;
        var weak = false;
        try
        {
            var run = Run(75f, p =>
            {
                var player = p.World.Party.Player!;
                if (p.Crossed(46f)) DebugBotControl.Enabled = false;
                if (player.Dead && diedAt == 0f) diedAt = p.Time;
                if (p.World.Raises.Offer is { } offer && from is null)
                {
                    from = offer.From;
                    if (accepts) ((FakeLocalPlayerInput)Natives.PlayerInput).AnswerRaise(); else p.World.Raises.Decline();
                }
                if (diedAt == 0f || player.Dead || upAt != 0f) return;
                upAt = p.Time;
                weak = player.HasStatus(Weakness);
                DebugBotControl.Enabled = true;
            });
            TestContext.Out.WriteLine($"DRILL died {diedAt} up {upAt} from {from} ended {run.Elapsed} deaths {string.Join("; ", run.Deaths.Select(d => $"{d.Role} {d.Time:F1} {d.Cause}"))}");
            Assert.That(run.Failure, Is.Null);
            Assert.That(diedAt, Is.InRange(47.5f, 49.5f));
            Assert.That(from, Is.Not.Null.And.Not.Empty);
            Assert.That(weak, Is.EqualTo(accepts));
            Assert.That(run.Elapsed, accepts ? Is.GreaterThan(60f) : Is.LessThan(58f), "Cyclonic Break right after it may still lose the pull");
        }
        finally
        {
            RaiseDrill.Armed = false;
            DebugBotControl.Enabled = true;
        }
    }

    [Test]
    public void LeavingTheArenaIsThePlayersOwnFault()
        => Assert.That(Run(40f, p =>
        {
            if (p.Crossed(8f)) p.Member(OffTank)!.Die(SimCharacterDeathExtensions.Environment, "Fell off the arena");
        }).Elapsed, Is.LessThan(20f));

    [Test]
    public void SwitchedOffADeathEndsTheRun()
        => Assert.That(Run(40f, p => { if (p.Crossed(8f)) Kill(p, PhysRangedDps); }, raises: false).Elapsed, Is.LessThan(20f));

    // Whoever dies and whenever, the phase copes: no exception, and the bot is up again unless the pull was lost over it.
    [Test]
    public void ADeathAnywhereInThePhaseIsSurvivable([Values(12f, 30f, 45f, 62f, 84f, 100f, 118f, 133f, 146f)] float at, [Values(MainTank, RegenHealer, MeleeDpsB, CasterDps)] PartyRole who)
    {
        var killed = false;
        var up = false;
        var run = Run(155f, p =>
        {
            if (p.Crossed(at)) { Kill(p, who); killed = true; }
            else if (killed && !p.Member(who)!.Dead) up = true;
        });
        TestContext.Out.WriteLine($"RAISE {who} {at} up={up} ended={run.Elapsed:F0} deaths={run.Deaths.Count}: {string.Join("; ", run.Deaths.Skip(1).Select(d => $"{d.Role} {d.Time:F0} {d.Cause}"))}");
        Assert.That(run.Failure, Is.Null);
        Assert.That(up || run.Deaths.Count > 1, run.ToString);
    }
}
