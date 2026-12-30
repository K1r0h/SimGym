using AnoMech.Core.SimObjects;

namespace AnoMech.Tests;

// The HP and shield buckets a character carries. Every number is the sim's own, not the client's.
public class HealthStateTests
{
    private static HealthState Full(uint maxHp = 100_000) => new(maxHp, maxHp);

    [Test]
    public void NewStartsAtFullHpClampedToMax()
    {
        var health = new HealthState(100_000, 250_000);
        Assert.Multiple(() =>
        {
            Assert.That(health.Hp, Is.EqualTo(100_000));
            Assert.That(health.MaxHp, Is.EqualTo(100_000));
            Assert.That(health.Dead, Is.False);
            Assert.That(health.Absorbs, Is.Empty);
        });
    }

    [Test]
    public void DamageTakesHpDownAndStopsAtZero()
    {
        var health = Full();
        var first = health.Damage(70_000);
        Assert.Multiple(() =>
        {
            Assert.That(first.HpLoss, Is.EqualTo(70_000));
            Assert.That(first.Absorbed, Is.Zero);
            Assert.That(first.Emptied, Is.Empty);
            Assert.That(health.Hp, Is.EqualTo(30_000));
        });
        var second = health.Damage(80_000);
        Assert.That(second.HpLoss, Is.EqualTo(30_000));
        Assert.That(health.Hp, Is.Zero);
        Assert.That(health.Dead, Is.True);
    }

    [Test]
    public void ShieldsAbsorbBeforeHpAndAreSpentInGrantOrder()
    {
        var health = Full();
        health.AddAbsorb(1178, 25_000);
        health.AddAbsorb(297, 10_000);
        var (hpLoss, absorbed, emptied) = health.Damage(60_000);
        Assert.Multiple(() =>
        {
            Assert.That(hpLoss, Is.EqualTo(25_000));
            Assert.That(absorbed, Is.EqualTo(35_000));
            Assert.That(emptied, Is.EqualTo(new ushort[] { 1178, 297 }));
            Assert.That(health.Hp, Is.EqualTo(75_000));
            Assert.That(health.Absorbs, Is.Empty);
        });
    }

    [Test]
    public void AHitSmallerThanAShieldLeavesHpUntouched()
    {
        var health = Full();
        health.AddAbsorb(297, 20_000);
        var (hpLoss, absorbed, emptied) = health.Damage(12_000);
        Assert.Multiple(() =>
        {
            Assert.That(hpLoss, Is.Zero);
            Assert.That(absorbed, Is.EqualTo(12_000));
            Assert.That(emptied, Is.Empty);
            Assert.That(health.Absorbs.Single().Amount, Is.EqualTo(8_000));
            Assert.That(health.Hp, Is.EqualTo(100_000));
            Assert.That(health.AbsorbTotal, Is.EqualTo(8_000));
        });
    }

    [Test]
    public void SameStatusAddsToItsBucketAndADamagedBucketKeepsItsRemainder()
    {
        var health = Full();
        health.AddAbsorb(1178, 30_000);
        health.AddAbsorb(297, 5_000);
        health.AddAbsorb(297, 7_000);
        Assert.That(health.Absorbs.Select(a => (a.StatusId, a.Amount)), Is.EqualTo(new[] { (1178, 30_000), (297, 12_000) }));
        health.Damage(31_000);
        Assert.That(health.Absorbs.Select(a => (a.StatusId, a.Amount)), Is.EqualTo(new[] { (297, 11_000) }));
    }

    [Test]
    public void RemovingAShieldDropsTheWholeBucket()
    {
        var health = Full();
        health.AddAbsorb(1178, 30_000);
        Assert.That(health.RemoveAbsorb(1178), Is.EqualTo(30_000));
        Assert.That(health.RemoveAbsorb(1178), Is.Zero);
        health.AddAbsorb(1178, 0);
        health.AddAbsorb(1178, -5);
        Assert.That(health.Absorbs, Is.Empty);
    }

    [Test]
    public void HealClampsAtMaxAndNeverRaisesTheDead()
    {
        var health = Full();
        Assert.That(health.Damage(30_000).HpLoss, Is.EqualTo(30_000));
        Assert.That(health.Heal(10_000), Is.EqualTo(10_000));
        Assert.That(health.Hp, Is.EqualTo(80_000));
        Assert.That(health.Heal(50_000), Is.EqualTo(20_000));
        Assert.That(health.Hp, Is.EqualTo(100_000));
        health.Damage(100_000);
        Assert.That(health.Heal(10_000), Is.Zero);
        Assert.That(health.Hp, Is.Zero);
    }

    [Test]
    public void ZeroOrNegativeDamageDoesNothing()
    {
        var health = Full();
        health.AddAbsorb(297, 5_000);
        Assert.That(health.Damage(0).HpLoss, Is.Zero);
        Assert.That(health.Damage(-100).HpLoss, Is.Zero);
        Assert.That(health.Hp, Is.EqualTo(100_000));
        Assert.That(health.Absorbs.Single().Amount, Is.EqualTo(5_000));
    }

    [Test]
    public void ResetRestoresFullHpAndClearsShields()
    {
        var health = Full();
        health.AddAbsorb(297, 30_000);
        health.Damage(90_000);
        health.Reset();
        Assert.That(health.Hp, Is.EqualTo(100_000));
        Assert.That(health.Absorbs, Is.Empty);
    }

    [Test]
    public void SetMaxHpClampsHpDown()
    {
        var health = new HealthState(150_000, 150_000);
        health.Damage(120_000);
        health.SetMaxHp(100_000);
        Assert.That(health.MaxHp, Is.EqualTo(100_000));
        Assert.That(health.Hp, Is.EqualTo(30_000));
    }

    [Test]
    public void SetHpClampsToMax()
    {
        var health = Full();
        health.SetHp(200_000);
        Assert.That(health.Hp, Is.EqualTo(100_000));
        health.SetHp(4_000);
        Assert.That(health.Hp, Is.EqualTo(4_000));
    }
}
