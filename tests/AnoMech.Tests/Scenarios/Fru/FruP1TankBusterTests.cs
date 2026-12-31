using AnoMech.Core.Game.Party;
using AnoMech.Core.SimObjects;
using AnoMech.Core.UserActions;
using AnoMech.Scenarios.Fru.P1Fatebreaker;
using static AnoMech.Core.Game.Party.PartyRole;
using static AnoMech.Scenarios.Fru.FruConstants;

namespace AnoMech.Tests;

// P1's busters with real HP: what lands is the number after the tank's mitigation, and it kills by emptying the HP.
public class FruP1TankBusterTests
{
    private const uint Rampart = 7531, Damnation = 36923, Bloodwhetting = 25751, Holmgang = 43;
    private const float Trail = 21.7f, Marks = 38.06f;

    // The main tank's HP lost to the hit at `hitAt`, with nobody else mitigating; null if it killed them.
    private static int? Lost(float hitAt, params uint[] pressed)
    {
        uint before = 0, lowest = uint.MaxValue;
        var run = ScenarioRun.Execute(typeof(FruP1FullScenario), 0, 3, new ScenarioRunOptions
        {
            PlayerRole = MainTank,
            UserActionsEnabled = true,
            WriteArtifactsOnFailure = false,
            StopAt = hitAt + 1.2f,
            Takeovers = [new Takeover(hitAt - 0.3f, null)],
            Probe = p =>
            {
                p.World.HealerBot.Mitigates = false;
                var tank = p.Member(MainTank)!;
                if (p.Time < hitAt - 2.1f && hitAt > Trail) tank.Health!.SetHp(tank.Health.MaxHp);
                if (p.Crossed(3f) && hitAt > Trail) p.Game.GodMode = true;
                if (p.Crossed(hitAt - 2f)) p.Game.GodMode = false;
                for (var i = 0; i < pressed.Length; i++)
                    if (p.Crossed(hitAt - 2f + 0.1f * i)) JobActions.ApplyEffects(tank, pressed[i], 0, new Random(1));
                if (p.Crossed(hitAt - 0.1f)) before = tank.Health!.Hp;
                if (p.Time > hitAt) lowest = Math.Min(lowest, tank.Health!.Hp);
            },
        });
        Assert.That(run.Failure, Is.Null);
        return run.Deaths.Any(d => d.Role == MainTank) ? null : (int)(before - lowest);
    }

    [Test]
    public void PowderMarkTrailKillsABareTankAndOneWithRampartAlone()
    {
        Assert.That(Lost(Trail), Is.Null);
        Assert.That(Lost(Trail, Rampart), Is.Null);
    }

    [Test]
    public void EachMitigationTakesItsShareOffABurnMark()
    {
        var one = Lost(Marks, Rampart);
        var two = Lost(Marks, Rampart, Damnation);
        TestContext.Out.WriteLine($"BM {Lost(Marks)} {one} {two} trail {Lost(Trail, Rampart, Damnation, Bloodwhetting)}");
        Assert.That(one, Is.EqualTo(274_250 * 0.8).Within(1).Percent);
        Assert.That(two, Is.EqualTo(274_250 * 0.8 * 0.6).Within(1).Percent);
    }

    [Test]
    public void ABareTankDiesToABurnMark() => Assert.That(Lost(Marks), Is.Null);

    // At 1 HP, and healed from there.
    [Test]
    public void HolmgangKeepsTheTankUpAndTheHealersHealThem()
    {
        uint low = uint.MaxValue, later = 0;
        var run = ScenarioRun.Execute(typeof(FruP1FullScenario), 0, 3, new ScenarioRunOptions
        {
            PlayerRole = MainTank,
            UserActionsEnabled = true,
            WriteArtifactsOnFailure = false,
            StopAt = Trail + 6f,
            Probe = p =>
            {
                p.World.HealerBot.Mitigates = false;
                var tank = p.Member(MainTank)!;
                if (p.Crossed(Trail - 2f)) JobActions.ApplyEffects(tank, Holmgang, 0, new Random(1));
                if (p.Time > Trail) low = Math.Min(low, tank.Health!.Hp);
                later = tank.Health!.Hp;
            },
        });
        Assert.That(run.Deaths.Where(d => d.Role == MainTank), Is.Empty, run.ToString);
        Assert.That(low, Is.EqualTo(1));
        Assert.That(later, Is.GreaterThan(50_000));
    }

    // The Trail stays on the tank it was cast at: the bot saves itself though the player has taken the boss since.
    [Test]
    public void AProvokeDuringTheCastDoesntStopTheBotsCooldowns([Values(17.5f, 19.3f, 124f, 125.2f)] float provokeAt)
    {
        var run = ScenarioRun.Execute(typeof(FruP1FullScenario), 0, 3, new ScenarioRunOptions
        {
            PlayerRole = OffTank,
            UserActionsEnabled = true,
            WriteArtifactsOnFailure = false,
            StopAt = provokeAt + 6f,
            Probe = p =>
            {
                if (!p.Crossed(provokeAt)) return;
                var boss = p.World.Children.OfType<SimEnemy>().First(e => e is { IsActive: true, Targetable: true, Dead: false });
                JobActions.ApplyEffects(p.Member(OffTank)!, JobActions.Provoke, (ulong)boss.GameObjectId, new Random(1));
            },
        });
        Assert.That(run.Deaths.Where(d => d.Role == MainTank), Is.Empty, run.ToString);
    }

    // His sheet for the Paladin: provoke and Intervention for the second Trail. What it adds is what the Warrior has left.
    [Test]
    public void ThePlayersInterventionCounts()
    {
        int Taken(bool helps)
        {
            uint before = 0, low = uint.MaxValue;
            var run = ScenarioRun.Execute(typeof(FruP1FullScenario), 0, 3, new ScenarioRunOptions
            {
                PlayerRole = OffTank,
                UserActionsEnabled = true,
                WriteArtifactsOnFailure = false,
                StopAt = 129.2f,
                Takeovers = [new Takeover(124f, null)],
                Probe = p =>
                {
                    var tank = p.Member(MainTank)!;
                    if (helps && p.Crossed(126.5f)) JobActions.ApplyEffects(p.Member(OffTank)!, 7382, (ulong)tank.GameObjectId, new Random(1));
                    if (p.Crossed(127.7f)) before = tank.Health!.Hp + (uint)tank.Health.AbsorbTotal;
                    if (p.Time > 128.4f) low = Math.Min(low, tank.Health!.Hp + (uint)tank.Health.AbsorbTotal);
                },
            });
            Assert.That(run.Deaths.Where(d => d.Role == MainTank), Is.Empty, run.ToString);
            return (int)(before - low);
        }
        var (alone, helped) = (Taken(false), Taken(true));
        TestContext.Out.WriteLine($"alone {alone} helped {helped}");
        Assert.That(helped, Is.LessThan(alone * 0.9f));
    }
}
