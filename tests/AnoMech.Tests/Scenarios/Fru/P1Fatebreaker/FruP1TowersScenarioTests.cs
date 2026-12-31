using System.Numerics;
using AnoMech.Core.Game.Party;
using AnoMech.Scenarios.Fru.P1Fatebreaker;
using static AnoMech.Core.Game.Party.PartyRole;
using static AnoMech.Scenarios.Fru.FruConstants;
using static AnoMech.Tests.NegativeRun;

namespace AnoMech.Tests;

// Pinned: towers east, one soaker north, two in the middle, three south. Run time is the phase
// clock less 120s.
//
//   19.5  the line, 10y wide; 21.3 again, 20y wide, or 21.6 knocking 15y away from it.
//   23.5  the towers; a short one blows up on everyone 2.1s later.
//   24.14 Burn Mark, 10y, on the main tank and whoever is nearest.
public class FruP1TowersScenarioTests
{
    private static NegativeRun<FruP1TowersScenario> Towers(PartyRole player, bool knockback)
        => Negative<FruP1TowersScenario>(player)
            .Overrides<FruP1FatebreakerStateOverrides>(o =>
            {
                o.TowersKnockback = knockback;
                o.TowersEast = true;
                o.SoakPattern = 3;
            });

    [TestCase(true, ActionId.TowersBurntStrikeFire)]
    [TestCase(false, ActionId.TowersBurntStrikeLightning)]
    public void StandingInTheLineDies(bool knockback, uint line)
        => Towers(OffTank, knockback)
            .TeleportAt(19.3f, to: new Vector2(-3, 5))
            .ShouldKill(line, OffTank);

    [Test]
    public void StandingInTheWideLineDies()
        => Towers(OffTank, knockback: false)
            .TeleportAt(21f, to: new Vector2(-8, 5))
            .ShouldKill(ActionId.TowersBurnout, OffTank);

    [Test]
    public void KnockbackFromTooFarOutHitsTheWall()
        => Towers(OffTank, knockback: true)
            .TeleportAt(21.4f, to: new Vector2(-6.7f, 5))
            .ShouldKill(TheEnvironment, OffTank);

    [TestCase(true, ActionId.FireUnmitigatedExplosion)]
    [TestCase(false, ActionId.LightningUnmitigatedExplosion)]
    public void MissingYourTowerKills(bool knockback, uint explosion)
        => Towers(ShieldHealer, knockback)
            .TeleportAt(23.2f, to: new Vector2(6, 5))
            .ShouldKillSomeone(explosion);

    // The bot counts as mitigated enough; FruTankMitigationTests has what a human needs.
    [Test]
    public void AnUnmitigatedTankTooCloseDiesToBothBurnMarks()
        => Towers(OffTank, knockback: false)
            .WithMitigationChecks()
            .WithoutRealHealth()
            .TeleportAt(24f, to: new Vector2(-6, 0))
            .ShouldKill(ActionId.BurnMark, OffTank);

    [Test]
    public void StandingNearestTheMarkDies()
        => Towers(RegenHealer, knockback: false)
            .TeleportAt(24f, to: new Vector2(5, -6.1f))
            .ShouldKill(ActionId.BurnMark, RegenHealer);
}
