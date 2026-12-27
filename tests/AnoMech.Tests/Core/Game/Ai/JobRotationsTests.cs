using AnoMech.Core.Game.Ai;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.UserActions;

namespace AnoMech.Tests;

public class JobRotationsTests
{
    private const uint Spell = 2, Weaponskill = 3, Ability = 4;

    // The game puts these on another action's button, so the sheet doesn't call them the player's.
    private static readonly HashSet<uint> OnAnothersButton = [16465, 36924, 36925, 25748, 25749, 25750, 36918, 36919, 36922, 16479, 25768, 25769, 36948, 25784, 25797];

    [SetUp]
    public void SetUp() => FakeGame.Install();

    private static IEnumerable<JobId> Jobs() => PartyPresets.Standard.Select(p => (JobId)p.ClassJob);

    private static IEnumerable<RotationStep> Steps(JobRotation rotation)
        => rotation.Opener.Concat(rotation.Bursts.SelectMany(s => s)).Concat(rotation.Loop.SelectMany(s => s));

    [TestCaseSource(nameof(Jobs))]
    public void EveryActionIsTheJobsOwn(JobId job)
    {
        var rotation = JobRotations.Of((byte)job)!;
        var rounds = Steps(rotation).Select(step => step.Action).Concat(rotation.OnTheMove).Distinct().ToList();
        var weaves = Steps(rotation).SelectMany(step => step.Weaves).Distinct().ToList();
        Assert.Multiple(() =>
        {
            foreach (var id in rounds.Concat(weaves))
            {
                var row = Natives.Data.Action(id);
                Assert.That(row, Is.Not.Null, $"{id}");
                Assert.That(row!.Name, Is.Not.Empty, $"{id}");
                Assert.That(row.IsPlayerAction || OnAnothersButton.Contains(id), $"{id} {row.Name} is a player's");
                Assert.That(Natives.Data.CanUse((byte)job, id), $"{id} {row.Name} is {job}'s");
                Assert.That(row.ClassJobLevel, Is.InRange(1, 100), $"{id} {row.Name}");
                Assert.That(row.TargetArea, Is.False, $"{id} {row.Name} needs no spot on the ground");
                Assert.That(row.ActionCategory, weaves.Contains(id) ? Is.EqualTo(Ability) : Is.AnyOf(Spell, Weaponskill), $"{id} {row.Name}");
            }
            Assert.That(rotation.OnTheMove.Select(id => Natives.Data.Action(id)!.CastSeconds), Has.All.Zero, "instants for the move");
            Assert.That(rotation.Gcd, Is.InRange(1.9f, 2.5f));
            Assert.That(Steps(rotation).Select(step => step.Weaves.Length), Has.All.LessThanOrEqualTo(2));
            Assert.That(rotation.Bursts.Concat(rotation.Loop), Has.All.Not.Empty);
        });
    }

    [TestCaseSource(nameof(Jobs))]
    public void ALowerSyncPlaysOnlyWhatItKnows(JobId job)
    {
        var rotation = JobRotations.Of((byte)job, 80)!;
        Assert.Multiple(() =>
        {
            foreach (var id in Steps(rotation).SelectMany(step => step.Weaves.Prepend(step.Action)).Concat(rotation.OnTheMove).Distinct())
            {
                var row = Natives.Data.Action(id)!;
                Assert.That(row.ClassJobLevel, Is.LessThanOrEqualTo(80), $"{id} {row.Name}");
                Assert.That(Natives.Data.CanUse((byte)job, id), $"{id} {row.Name} is {job}'s");
            }
            Assert.That(rotation.Loop.Sum(steps => steps.Length), Is.GreaterThan(5));
            Assert.That(Steps(rotation).Select(step => step.Weaves.Length), Has.All.LessThanOrEqualTo(2));
            Assert.That(JobRotations.Of((byte)job, 100), Is.SameAs(JobRotations.Of((byte)job)));
        });
    }

    // Dashes, which would take the model away from where the sim has the bot.
    [TestCaseSource(nameof(Jobs))]
    public void NothingMovesItsUser(JobId job)
    {
        uint[] dashes = [7386, 25753, 16461, 37008, 96, 16480, 36951, 94, 25762, 112, 155, 7419];
        var rotation = JobRotations.Of((byte)job)!;
        Assert.That(Steps(rotation).SelectMany(step => step.Weaves.Prepend(step.Action)).Concat(rotation.OnTheMove).Intersect(dashes), Is.Empty);
    }
}
