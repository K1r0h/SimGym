using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.UserActions;

namespace AnoMech.Tests;

public class ActionDamageTests
{
    // Base classes and Blue Mage don't get into either duty.
    private static readonly JobId[] CombatJobs = Enum.GetValues<JobId>()
        .Where(job => job >= JobId.Paladin && job is not (JobId.Arcanist or JobId.Rogue or JobId.BlueMage)).ToArray();

    [SetUp]
    public void SetUp() => FakeGame.Install();

    [Test]
    public void EveryCombatJobHasNumbersAtBothLevels()
    {
        Assert.That(CombatJobs, Has.Length.EqualTo(21));
        foreach (var level in new byte[] { 80, 100 })
            Assert.That(CombatJobs.Where(job => ActionDamage.Of((uint)job, level) is null), Is.Empty, $"level {level}");
    }

    [Test]
    public void EveryNumberIsAnActionOfTheJobsThatDoesDamage([ValueSource(nameof(CombatJobs))] JobId job, [Values((byte)80, (byte)100)] byte level)
    {
        var actions = ActionDamage.Of((uint)job, level)!.Actions;
        Assert.That(actions, Has.Count.GreaterThan(4));
        Assert.Multiple(() =>
        {
            foreach (var (id, hit) in actions)
            {
                var row = Natives.Data.Action(id);
                Assert.That(row?.Name, Is.Not.Null.And.Not.Empty, $"{id}");
                if (!AutoAttackHandler.IsAutoAttack(id))
                {
                    Assert.That(Natives.Data.CanUse((byte)job, id), $"{id} {row!.Name} is {job}'s");
                    Assert.That(row.ClassJobLevel, Is.LessThanOrEqualTo(level), $"{id} {row.Name}");
                }
                Assert.That(hit.Damage + (hit.Dot is { } dot ? dot.Tick * dot.Ticks : 0f), Is.GreaterThan(0f), $"{id} {row!.Name}");
                Assert.That(hit.Damage, Is.GreaterThanOrEqualTo(0f), $"{id} {row.Name}");
                Assert.That(hit.Splash, Is.InRange(0f, 1f), $"{id} {row.Name}");
                Assert.That(hit.Dot?.Ends ?? [], Is.SubsetOf(actions.Keys), $"{id} {row.Name}");
            }
        });
    }

    // Its auto-attack is the one the sim swings for it.
    [Test]
    public void AnAutoAttackIsTheOneTheJobSwings([ValueSource(nameof(CombatJobs))] JobId job, [Values((byte)80, (byte)100)] byte level)
        => Assert.That(ActionDamage.Of((uint)job, level)!.Actions.Keys.Where(AutoAttackHandler.IsAutoAttack), Is.SubsetOf(new[] { AutoAttackHandler.ActionIdOf(job) }));

    [TestCase(JobId.BlueMage, (byte)100)]
    [TestCase(JobId.BlueMage, (byte)80)]
    [TestCase(JobId.Gladiator, (byte)100)]
    [TestCase(JobId.Warrior, (byte)90)]
    public void AJobOrLevelWithoutNumbersHasNone(JobId job, byte level)
        => Assert.That(ActionDamage.Of((uint)job, level), Is.Null, "counts as an average player");
}
