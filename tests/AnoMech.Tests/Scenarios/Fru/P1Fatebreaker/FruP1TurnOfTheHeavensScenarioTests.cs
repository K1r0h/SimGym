using AnoMech.Core.Game.Party;
using AnoMech.Scenarios.Fru.P1Fatebreaker;
using static AnoMech.Core.Game.Party.PartyRole;
using static AnoMech.Scenarios.Fru.FruConstants;
using static AnoMech.Tests.NegativeRun;

namespace AnoMech.Tests;

// Pinned: the large circles east, so west is safe. Run time is the phase clock less 43s.
//
//   19.22 the west-east line, 10y wide; 20.92 again, 20y wide. The party at z -13.5 and 13.5.
//   25.25 the north-south line, 10y wide; everyone at x -7.
//   27.25 the knockback, 15y away from that line, from x -3 to x -18; it lands by 29.
//   29.3  the circles: 5y ones at 15y out N, NW, W, SW, 10y ones on the rest.
//   30.17 both tethered players are fettered; 33.53 a stack on each, at z -5.4 and 5.4.
public class FruP1TurnOfTheHeavensScenarioTests
{
    private static NegativeRun<FruP1TurnOfTheHeavensScenario> Turn(PartyRole player, FruP1PlayerTether tether = FruP1PlayerTether.None)
        => Negative<FruP1TurnOfTheHeavensScenario>(player)
            .Overrides<FruP1FatebreakerStateOverrides>(o =>
            {
                o.SafeSideWest = true;
                o.PlayerTether = tether;
            });

    [Test]
    public void StandingInTheFirstLineDies()
        => Turn(OffTank)
            .TeleportAt(19f, to: new(0, -4))
            .ShouldKill(ActionId.TurnBurntStrikeLightning, OffTank);

    [Test]
    public void LeavingTheWideLineTooLateDies()
        => Turn(OffTank)
            .TeleportAt(20.7f, to: new(0, -9))
            .ShouldKill(ActionId.TurnBurnout, OffTank);

    [Test]
    public void StandingInTheKnockbackLineDies()
        => Turn(OffTank)
            .TeleportAt(25f, to: new(-4, -5.4f))
            .ShouldKill(ActionId.TurnBurntStrikeFire, OffTank);

    [Test]
    public void KnockbackFromTooFarOutHitsTheWall()
        => Turn(OffTank)
            .TeleportAt(27f, to: new(-7, -5.4f))
            .ShouldKill(TheEnvironment, OffTank);

    [TestCase((ushort)1209)]
    [TestCase((ushort)160)]
    public void KnockbackImmunityDoesNotHelp(ushort immunity)
        => Turn(OffTank)
            .TeleportAt(27f, to: new(-7, -5.4f))
            .At(27.1f, probe => probe.Member(OffTank)?.AddStatus(immunity, 6f))
            .ShouldKill(TheEnvironment, OffTank);

    [Test]
    public void KnockedToTheWrongSideDies()
        => Turn(OffTank)
            .TeleportAt(27f, to: new(3, -5.4f))
            .ShouldKill(ActionId.BrightfireLarge, OffTank);

    [Test]
    public void LandingInASmallCircleDies()
        => Turn(OffTank)
            .TeleportAt(27f, to: new(-2, -1))
            .ShouldKill(ActionId.BrightfireSmall, OffTank);

    [Test]
    public void LeavingYourStackKillsTheOthers()
        => Turn(OffTank)
            .TeleportAt(33.3f, to: new(10, 0))
            .ShouldKillSomeone(ActionId.BoundSinsmoke);

    [Test]
    public void ATetheredDeathExplodesOnEveryone()
        => Turn(OffTank, FruP1PlayerTether.Long)
            .TeleportAt(23f, to: new(0, -21))
            .ShouldKill(TheEnvironment, OffTank)
            .ShouldKillSomeone(ActionId.FatedBurnMark);

    [Test]
    public void WalkingPastTheEdgeDies()
        => Turn(OffTank)
            .TeleportAt(35f, to: new(-19.4f, -6.9f))
            .ShouldKill(TheEnvironment, OffTank);
}
