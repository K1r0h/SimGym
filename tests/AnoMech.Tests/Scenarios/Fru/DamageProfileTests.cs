using AnoMech.Core.EnemyActions;
using AnoMech.Scenarios.Fru;

namespace AnoMech.Tests;

// The generated FRU P1 table: a few spot values from the extractor and every role entry well-formed.
public class DamageProfileTests
{
    [Test]
    public void CyclonicBreakHoldsEachRolesValues()
    {
        var cyclonic = FruP1Damage.Hits[40145];
        Assert.Multiple(() =>
        {
            Assert.That(cyclonic.For(PartyRoleKind.Tank).Unmitigated, Is.EqualTo(44100));
            Assert.That(cyclonic.For(PartyRoleKind.Healer).Unmitigated, Is.EqualTo(78300));
            Assert.That(cyclonic.For(PartyRoleKind.Dps).Unmitigated, Is.EqualTo(73650));
            Assert.That(cyclonic.For(PartyRoleKind.Healer).Mitigated, Is.EqualTo(29350));
        });
    }

    [Test]
    public void EveryHitHasValidNumbers()
    {
        Assert.That(FruP1Damage.Hits, Is.Not.Empty);
        foreach (var (action, roles) in FruP1Damage.Hits)
            foreach (var role in new[] { PartyRoleKind.Tank, PartyRoleKind.Healer, PartyRoleKind.Dps })
            {
                var hit = roles.For(role);
                Assert.That(hit.Unmitigated, Is.GreaterThanOrEqualTo(0), $"{action} {role}");
                Assert.That(hit.Mitigated, Is.GreaterThanOrEqualTo(0), $"{action} {role}");
                if (hit.Unmitigated != 0) Assert.That(hit.Samples, Is.GreaterThan(0), $"{action} {role}");
            }
    }

    [Test]
    public void StackTableHoldsPerTargetCountValues()
    {
        var sinsmoke = FruP1Damage.Stacks[40147];
        Assert.Multiple(() =>
        {
            Assert.That(sinsmoke[4].For(PartyRoleKind.Dps).Unmitigated, Is.EqualTo(73850));
            Assert.That(sinsmoke[8].For(PartyRoleKind.Tank).Unmitigated, Is.EqualTo(45800));
            Assert.That(sinsmoke[8].For(PartyRoleKind.Healer).Unmitigated, Is.EqualTo(67300));
        });
    }

    [Test]
    public void AutoAttackCarriesOnlyTheTankValue()
    {
        var auto = FruP1Damage.Hits[40116];
        Assert.Multiple(() =>
        {
            Assert.That(auto.For(PartyRoleKind.Tank).Unmitigated, Is.EqualTo(58300));
            Assert.That(auto.For(PartyRoleKind.Healer).Unmitigated, Is.Zero);
            Assert.That(auto.For(PartyRoleKind.Dps).Unmitigated, Is.Zero);
        });
    }
}
