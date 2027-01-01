using System.Reflection;
using AnoMech.Core.Game.Ai;
using AnoMech.Core.Game.Party;
using AnoMech.Windows.Menu;

namespace AnoMech.Tests.Windows;

public class PluginSettingsTests
{
    private Configuration config = null!;
    private List<string> log = null!;
    private PluginSettings settings = null!;

    [SetUp]
    public void SetUp()
    {
        config = new Configuration();
        log = [];
        settings = new PluginSettings(config, () => log.Add("save"), new(
            on => log.Add($"restart {on}"), on => log.Add($"actions {on}"), on => log.Add($"events {on}"),
            () => log.Add("logs"), () => log.Add("report"), () => log.Add("reports"), () => log.Add("old menu")));
    }

    private Dictionary<string, object?> Values()
        => typeof(Configuration).GetProperties(BindingFlags.Public | BindingFlags.Instance).ToDictionary(p => p.Name, p => p.GetValue(config));

    // The one setting `change` touched.
    private string Changed(Action change)
    {
        var before = Values();
        change();
        return Values().Single(value => !Equals(value.Value, before[value.Key])).Key;
    }

    private void Check(string label, bool on) => settings.View().Item(PanelKind.Check, label).Act!(on ? 1 : 0);

    [Test]
    public void EverySettingIsInTheWindow()
    {
        config.Ping = PingSetting.Custom;
        var changed = new List<string>();
        foreach (var item in settings.View().Items)
        {
            if (item.Kind == PanelKind.Check) changed.Add(Changed(() => item.Act!(item.Selected ? 0 : 1)));
            if (item.Kind == PanelKind.Number) changed.Add(Changed(() => item.Act!(item.Value + item.Range.Step)));
        }
        changed.Add(Changed(() => settings.View().Pick("Looks", "Au Ra")));
        changed.Add(Changed(() => settings.View().Pick("Difficulty", "Party Finder")));
        changed.Add(Changed(() => settings.View().Pick("Ping", "80 ms")));
        Assert.That(changed, Is.EquivalentTo(new[]
        {
            nameof(Configuration.OpenSimMenuOnInn), nameof(Configuration.GameStyleMenu), nameof(Configuration.SmallMenuInSim),
            nameof(Configuration.BotLooks), nameof(Configuration.BotMovement), nameof(Configuration.BotAttacks),
            nameof(Configuration.Ping), nameof(Configuration.CustomPingMs), nameof(Configuration.EnableUserActions),
            nameof(Configuration.CastInterruptThreshold), nameof(Configuration.EnableTankMitigation), nameof(Configuration.DamageChecks),
            nameof(Configuration.RealHealth), nameof(Configuration.BotRaises),
            nameof(Configuration.SuppressBgm), nameof(Configuration.EnableMechanicResultMarks), nameof(Configuration.AutoDisableAutoRestart),
            nameof(Configuration.EnableEventLogging),
        }));
        Assert.That((config.BotLooks, config.BotMovement, config.Ping), Is.EqualTo((BotLookChoice.AuRa, BotMovement.Messy, PingSetting.Typical)));
        Assert.That(log.Count(entry => entry == "save"), Is.EqualTo(changed.Count));
    }

    // Configs save the level's own name, whatever the window calls it.
    [TestCase("Easy", BotMovement.Perfect)]
    [TestCase("Normal", BotMovement.Human)]
    [TestCase("Party Finder", BotMovement.Messy)]
    public void EachDifficultyIsItsLevel(string shown, BotMovement level)
    {
        settings.View().Pick("Difficulty", shown);
        Assert.That(config.BotMovement, Is.EqualTo(level));
    }

    [Test]
    public void WhatASettingDoesBesidesComesAfterSavingIt()
    {
        Check("Resolve your own actions", false);
        Check("Resolve your own actions", true);
        Check("Event logging", true);
        Check("Event logging", false);
        Check(PluginSettings.StopRestartLabel, false);
        Assert.That(log, Is.EqualTo(new[] { "save", "actions False", "save", "actions True", "save", "events True", "save", "events False", "save", "restart False" }));
    }

    [Test]
    public void ButtonsOpenThings()
    {
        foreach (var label in new[] { "Old menu", "Open logs folder", "Report a bug", "Open bug report folder" }) settings.View().Item(PanelKind.Button, label).Act!(0);
        Assert.That(log, Is.EqualTo(new[] { "old menu", "logs", "report", "reports" }));
    }

    [Test]
    public void SettingsThatNeedAnotherOneGoWithIt()
    {
        Assert.That(settings.View().Items.Any(item => item.Text == "Custom ping (ms)"), Is.False);
        settings.View().Pick("Ping", "Custom");
        Assert.That(settings.View().Under("Custom ping (ms)").Single().Value, Is.EqualTo(150));

        Assert.That(settings.View().Item(PanelKind.Check, "Require tank mitigation").Enabled, Is.True);
        config.EnableUserActions = false;
        Assert.That(settings.View().Item(PanelKind.Check, "Require tank mitigation").Enabled, Is.False);
        Assert.That(settings.View().Under("Slidecast window (ms)").Single().Enabled, Is.False);
    }

    [TestCase(-20, 0, 0f)]
    [TestCase(650, 400, 0.65f)]
    [TestCase(99999, 400, 5f)]
    public void NumbersStayInRange(int typed, int ping, float slidecast)
    {
        config.Ping = PingSetting.Custom;
        config.CustomPingMs = 1;
        settings.View().Under("Custom ping (ms)").Single().Act!(typed);
        settings.View().Under("Slidecast window (ms)").Single().Act!(typed);
        Assert.That((config.CustomPingMs, config.CastInterruptThreshold), Is.EqualTo((ping, slidecast)));
    }

    [Test]
    public void OnlyTheOldWindowHasTheOldMenusOwnSetting()
    {
        const string label = "Shrink the old menu while running";
        Assert.That(settings.View().Items.Any(item => item.Text == label), Is.False);
        var old = (CheckSetting)settings.Groups.SelectMany(group => group.Settings).Single(setting => setting.Label == label);
        old.Set(true);
        Assert.That(config.AutoCollapseWhileRunning, Is.True);
    }

    [Test]
    public void ItIsLaidOutCleanlyInEveryState([Values] PingSetting ping, [Values] bool actions)
    {
        config.Ping = ping;
        config.EnableUserActions = actions;
        PanelChecks.AssertLaidOut(settings.View());
    }
}
