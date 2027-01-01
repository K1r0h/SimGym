using System.Numerics;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.SimObjects;
using AnoMech.Core.UserActions;
using AnoMech.Scenarios.Tea.P1LivingLiquid;
using AnoMech.Scenarios.Tea.P2BjCc;
using AnoMech.Scenarios.Tea.P3AlexanderPrime;
using AnoMech.Scenarios.Tea.P4PerfectAlexander;
using static AnoMech.Core.Game.Party.PartyRole;
using static AnoMech.Scenarios.Tea.TeaConstants;

namespace AnoMech.Tests;

// Who each of TEA's bosses is on, as tanks provoke, shirk and die and as others out-damage them.
public class TeaTankHoldTests
{
    // Longer than any of them takes to turn.
    private const float Turned = 1.5f;

    private static SimEnemy? Boss(ScenarioProbe p, uint baseId)
        => p.World.Children.OfType<SimEnemy>().FirstOrDefault(e => e.BNpcBaseId == baseId && e.Enmity is not null);

    private static PartyRole Other(PartyRole tank) => tank == MainTank ? OffTank : MainTank;

    private static void Press(ScenarioProbe p, PartyRole by, uint action, SimCharacter on)
        => JobActions.ApplyEffects(p.Member(by)!, action, (ulong)on.GameObjectId, new Random(1));

    private static void Play(Type scenario, PartyRole human, float until, Action<ScenarioProbe> probe, bool byHand = false)
    {
        var run = ScenarioRun.Execute(scenario, 0, 3, new ScenarioRunOptions
        {
            PlayerRole = human,
            UserActionsEnabled = byHand,
            WriteArtifactsOnFailure = false,
            StopAt = until,
            // In control from the start, as in the game.
            Overrides = _ => DebugBotControl.Enabled = !byHand,
            Probe = p =>
            {
                p.Game.GodMode = true;
                probe(p);
            },
        });
        Assert.That(run.Failure, Is.Null);
        Assert.That(run.Elapsed, Is.GreaterThanOrEqualTo(until), "the run ended early");
    }

    // At a time without a swap of the strat's own for the next eight seconds.
    private static IEnumerable<TestCaseData> Bosses()
    {
        TestCaseData Of(string name, Type scenario, uint boss, PartyRole holder, float at)
            => new TestCaseData(scenario, boss, holder, at).SetArgDisplayNames(name);

        yield return Of("Living Liquid", typeof(TeaP1LivingLiquidScenario), BNpcBaseId.LivingLiquid, MainTank, 5f);
        yield return Of("Liquid Hand", typeof(TeaP1LivingLiquidScenario), BNpcBaseId.LiquidHand, OffTank, 60f);
        yield return Of("Brute Justice", typeof(TeaP2BjCcScenario), BNpcBaseId.BruteJustice, MainTank, 12f);
        yield return Of("Cruise Chaser", typeof(TeaP2BjCcScenario), BNpcBaseId.CruiseChaser, OffTank, 12f);
        yield return Of("Alexander Prime", typeof(TeaP3AlexanderPrimeScenario), BNpcBaseId.AlexanderPrime, MainTank, 25f);
        yield return Of("Perfect Alexander", typeof(TeaP4PerfectAlexanderScenario), BNpcBaseId.PerfectAlexander, MainTank, 20f);
    }

    [TestCaseSource(nameof(Bosses))]
    public void AProvokeTakesItAndAShirkGivesItBack(Type scenario, uint boss, PartyRole holder, float at)
        => Play(scenario, RegenHealer, at + 7f, p =>
        {
            void On(PartyRole role, string why) => Assert.That(Boss(p, boss)!.Target, Is.EqualTo(p.Member(role)), why);
            if (p.Crossed(at))
            {
                On(holder, "the strat's tank");
                Assert.That(Boss(p, boss)!.Enmity!.Top, Is.EqualTo(p.Member(holder)));
                Press(p, Other(holder), JobActions.Provoke, Boss(p, boss)!);
            }
            if (p.Crossed(at + Turned)) On(Other(holder), "provoked");
            if (p.Crossed(at + 2f)) Press(p, Other(holder), JobActions.Shirk, p.Member(holder)!);
            if (p.Crossed(at + 2f + Turned)) On(holder, "shirked back");
        });

    [TestCaseSource(nameof(Bosses))]
    public void OneWhoOutdamagesItsTankGetsItUntilABotTankProvokesItBack(Type scenario, uint boss, PartyRole holder, float at)
    {
        var taken = false;
        Play(scenario, RegenHealer, at + 5f, p =>
        {
            if (Boss(p, boss) is not { Enmity: { } list }) return;
            if (p.Crossed(at))
            {
                list.AddDamage(p.Member(MeleeDpsA)!, 50 * list.Lead);
                taken = list.Top == p.Member(MeleeDpsA);
            }
            if (p.Crossed(at + 4f)) Assert.That(Boss(p, boss)!.Target, Is.EqualTo(p.Member(holder)));
        });
        Assert.That(taken);
    }

    [TestCaseSource(nameof(Bosses))]
    public void ADeadHolderHandsItToTheOtherTank(Type scenario, uint boss, PartyRole holder, float at)
        => Play(scenario, RegenHealer, at + 1f, p =>
        {
            if (p.Crossed(at))
            {
                p.Game.GodMode = false;
                p.Game.Kill((ISimPartyMember)p.Member(holder)!, "test");
                p.Game.GodMode = true;
            }
            if (p.Crossed(at + 0.3f)) Assert.That(Boss(p, boss)!.Target, Is.EqualTo(p.Member(Other(holder))));
        });

    // At their own buttons and without a stance, a tank opens with nothing; a Provoke in stance holds it.
    [TestCaseSource(nameof(Bosses))]
    public void ATankWithoutAStanceDoesntHoldIt(Type scenario, uint boss, PartyRole holder, float at)
        => Play(scenario, holder, at + 7f, p =>
        {
            void On(PartyRole role, string why) => Assert.That(Boss(p, boss)!.Target, Is.EqualTo(p.Member(role)), why);
            if (p.Crossed(at))
            {
                On(Other(holder), "no stance");
                foreach (var stance in TankStances.All) p.Member(holder)!.AddStatus(stance.Status);
                Press(p, holder, JobActions.Provoke, Boss(p, boss)!);
            }
            if (p.Crossed(at + Turned)) On(holder, "provoked in stance");
            if (p.Crossed(at + 6f)) On(holder, "keeps it");
        }, byHand: true);

    // The swings go where the boss looks.
    [Test]
    public void TheAutoAttacksFollowAProvokeInPhaseTwo()
    {
        var hits = new List<PartyRole>();
        Play(typeof(TeaP2BjCcScenario), RegenHealer, 24f, p =>
        {
            if (p.Crossed(12f)) Press(p, OffTank, JobActions.Provoke, Boss(p, BNpcBaseId.BruteJustice)!);
            if (p.Time > 14f && Boss(p, BNpcBaseId.BruteJustice) is { Target: ISimPartyMember on }) hits.Add(on.Role);
        });
        Assert.That(hits.Distinct(), Is.EqualTo(new[] { OffTank }));
    }
}
