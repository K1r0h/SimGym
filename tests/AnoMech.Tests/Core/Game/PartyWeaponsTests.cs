using AnoMech.Core.Game.Party;
using AnoMech.Scenarios;
using AnoMech.Scenarios.Fru;
using AnoMech.Scenarios.Tea;

namespace AnoMech.Tests;

public class PartyWeaponsTests
{
    private static uint TerritoryOf<T>() where T : IZone => ScenarioCatalog.Create().Zones.OfType<T>().Single().TerritoryId;

    private static List<PartyMemberPreset> Bots(uint territory) => PartyPresets.Standard
        .Select(preset => ((BotSlot)PartyPresets.ArmedFor(territory, new BotSlot(preset))!).Preset).ToList();

    [Test]
    public void EveryBotHoldsTheWeaponOfItsFight()
    {
        Assert.That(Bots(TerritoryOf<FruZone>()), Is.EqualTo(PartyPresets.Standard));
        var tea = Bots(TerritoryOf<TeaZone>());
        Assert.That(tea.Select(bot => bot.Weapon), Is.EqualTo(new uint[] { 28291, 28289, 28297, 28300, 28292, 28290, 28293, 28298 }));
        Assert.That(tea.Where(bot => bot.Shield != 0).Select(bot => bot.Name), Is.EqualTo(new[] { "Paladin" }));
    }

    [Test]
    public void ASeatWithoutAWeaponAndThePlayerStayAsTheyAre()
    {
        var bare = new PuppetSlot(PartyPresets.Standard[0] with { ClassJob = 32, Weapon = 0 });
        Assert.That(PartyPresets.ArmedFor(887, bare), Is.EqualTo(bare));
        Assert.That(PartyPresets.ArmedFor(887, new PlayerSlot()), Is.EqualTo(new PlayerSlot()));
        Assert.That(PartyPresets.ArmedFor(887, null), Is.Null);
    }
}
