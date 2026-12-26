using System.Numerics;
using AnoMech.Core.Game.Party;
using AnoMech.Scenarios.Fru.P1Fatebreaker;
using static AnoMech.Core.Game.Party.PartyRole;
using static AnoMech.Scenarios.Fru.FruConstants;
using static AnoMech.Tests.NegativeRun;

namespace AnoMech.Tests;

// Run time is the phase clock less 78s. Holders stand at x -5.4 (first, third) and 5.4 (second,
// fourth) with their three baits further out.
//
//   12.56 / 15.72 / 18.23 / 20.75  the tethers.
//   25.74 / 28.77 / 31.28 / 33.80  each goes off; a lightning one's Bow Shocks 0.31s later.
public class FruP1FallOfFaithScenarioTests
{
    private static NegativeRun<FruP1FallOfFaithScenario> Faith(PartyRole player, FruP1PlayerFaithTether tether, bool fire)
        => Negative<FruP1FallOfFaithScenario>(player)
            .Overrides<FruP1FatebreakerStateOverrides>(o =>
            {
                o.FaithFire1 = o.FaithFire2 = o.FaithFire3 = o.FaithFire4 = fire;
                o.PlayerFaithTether = tether;
            });

    [Test]
    public void ThePartyLinesUpWestToEastBeforeTheFirstTether()
    {
        var line = new List<PartyRole>();
        ScenarioRun.Execute(typeof(FruP1FallOfFaithScenario), 0, 1, new ScenarioRunOptions
        {
            StopAt = 12.5f,
            Probe = p => line = Enum.GetValues<PartyRole>().Where(r => r != MainTank).OrderBy(r => p.World.Party.Get(r)!.Position.X).ToList(),
        });
        Assert.That(line, Is.EqualTo(new[] { PhysRangedDps, RegenHealer, MeleeDpsA, OffTank, MeleeDpsB, ShieldHealer, CasterDps }));
    }

    [Test]
    public void LeavingTheFireShareKillsTheRest()
        => Faith(OffTank, FruP1PlayerFaithTether.Third, fire: true)
            .TeleportAt(25.4f, to: new Vector2(0, 15))
            .ShouldKillSomeone(ActionId.FaithSinblaze);

    [Test]
    public void StackingWithAnotherLightningBaitKillsBoth()
        => Faith(OffTank, FruP1PlayerFaithTether.Third, fire: false)
            .TeleportAt(25.4f, to: new Vector2(-5.5f, -1.9f))
            .ShouldKillSomeone(ActionId.FaithBowShock);

    [Test]
    public void TakingTheOtherSidesBaitDies()
        => Faith(OffTank, FruP1PlayerFaithTether.Third, fire: false)
            .TeleportAt(28.4f, to: new Vector2(5.4f, -1f))
            .ShouldKillSomeone(ActionId.FaithBowShock);

    [Test]
    public void BeingHitRightBeforeYourOwnTetherDies()
        => Faith(OffTank, FruP1PlayerFaithTether.Second, fire: true)
            .TeleportAt(25.4f, to: new Vector2(-6.4f, 0f))
            .ShouldKillSomeone(ActionId.FaithSinblaze);
}
