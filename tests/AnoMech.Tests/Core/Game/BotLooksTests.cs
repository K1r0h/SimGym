using AnoMech.Core.Game.Party;

namespace AnoMech.Tests;

public class BotLooksTests
{
    [Test]
    public void APickedRaceIsTheOnlyOne([Values] BotLookChoice choice)
    {
        if (choice == BotLookChoice.Random) return;
        var looks = Enumerable.Range(0, 300).SelectMany(seed => BotLooks.Party(choice, new Random(seed))).ToList();
        Assert.Multiple(() =>
        {
            Assert.That(looks.All(look => look.Race == (byte)choice), Is.True);
            // The two tribes of a race follow each other.
            Assert.That(looks.Select(look => (int)look.Tribe).Distinct().Order(), Is.EqualTo(new[] { (int)choice * 2 - 1, (int)choice * 2 }));
            Assert.That(looks.Select(look => look.Sex).Distinct().Count(), Is.EqualTo(2));
        });
    }

    [Test]
    public void ARandomPartyComesFromEveryRace()
    {
        var races = Enumerable.Range(0, 300).SelectMany(seed => BotLooks.Party(BotLookChoice.Random, new Random(seed))).Select(look => (int)look.Race);
        Assert.That(races.Distinct().Order(), Is.EqualTo(Enumerable.Range(1, 8)));
    }

    [Test]
    public void AStayKeepsItsLooks()
    {
        DalamudServices.Install(nameof(Plugin.Config), new Configuration());
        BotLooks.NewStay();
        var first = BotLooks.For(PartyRole.MainTank);
        Assert.That(BotLooks.For(PartyRole.MainTank), Is.SameAs(first));
        BotLooks.NewStay();
        Assert.That(BotLooks.For(PartyRole.MainTank), Is.Not.SameAs(first));
    }
}
