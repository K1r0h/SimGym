using System;
using System.Collections.Generic;
using System.Linq;
using AnoMech.Core.Game.Ai;
using AnoMech.Core.Game.Party;

namespace AnoMech.Windows.Menu;

public abstract record PluginSetting(string Label, string Tooltip)
{
    public Func<bool> IsShown { get; init; } = () => true;
    public Func<bool> IsEnabled { get; init; } = () => true;
    // Only means something to the old menu, so only its settings window has it.
    public bool ClassicOnly { get; init; }
    // Never beside the setting before it.
    public bool StartsRow { get; init; }
}

public sealed record CheckSetting(string Label, string Tooltip, Func<bool> Get, Action<bool> Set) : PluginSetting(Label, Tooltip);
public sealed record ChoiceSetting(string Label, string Tooltip, IReadOnlyList<string> Choices, Func<int> Get, Action<int> Set) : PluginSetting(Label, Tooltip);
public sealed record NumberSetting(string Label, string Tooltip, (int Min, int Max, int Step) Range, Func<int> Get, Action<int> Set) : PluginSetting(Label, Tooltip);
public sealed record ButtonSetting(string Label, string Tooltip, Action Click) : PluginSetting(Label, Tooltip);

public sealed record PluginSettingGroup(string Title, IReadOnlyList<PluginSetting> Settings);

// What changing a setting does besides saving it.
public sealed record PluginSettingEffects(
    Action<bool> StopRestartOnFailure, Action<bool> ResolveActions, Action<bool> LogEvents, Action OpenLogs, Action ReportBug, Action OpenBugReports, Action OldMenu);

// The plugin's settings, for both the game-style window and the old one.
public sealed class PluginSettings
{
    private readonly Action save;

    public IReadOnlyList<PluginSettingGroup> Groups { get; }

    public PluginSettings(Configuration config, Action save, PluginSettingEffects effects)
    {
        this.save = save;
        Groups =
        [
            new("Menu",
            [
                Check("Open when entering an inn", "Opens the menu when you enter an inn room.", () => config.OpenSimMenuOnInn, on => config.OpenSimMenuOnInn = on),
                Check("Game-style menu",
                    "On: the game's own window style. Off: the old look.\nFalls back by itself if it has a problem; toggle to retry.",
                    () => config.GameStyleMenu, on => config.GameStyleMenu = on),
                Check("Small menu in the sim", "Shrinks the menu during a sim so you can see the arena.", () => config.SmallMenuInSim, on => config.SmallMenuInSim = on),
                Check("Shrink the old menu while running", "Folds the old menu up during a run.", () => config.AutoCollapseWhileRunning, on => config.AutoCollapseWhileRunning = on)
                    with { ClassicOnly = true },
                new ButtonSetting("Old menu", "Shows the old menu until you close it.", effects.OldMenu) { IsShown = () => config.GameStyleMenu },
            ]),
            new("Bots",
            [
                Choice("Looks", "What the bots look like; new looks each time you enter the sim.",
                    LookLabel, () => config.BotLooks, look => config.BotLooks = look),
                Choice("Difficulty",
                    "Easy: bots follow the strat exactly.\n" +
                    "Normal: a bit late and off, but survive. Party Finder: sloppier, with real mistakes.\n" +
                    "Chat names a bot whose mistake ended the run.\n" +
                    "Next start; host's choice counts in multiplayer.",
                    LevelLabel, () => config.BotMovement, level => config.BotMovement = level),
                Check("Bots attack",
                    "Bots run their rotation on the boss for show: no damage, no mechanical effect. Applies at once; local only.",
                    () => config.BotAttacks, on => config.BotAttacks = on),
            ]),
            new("Realism",
            [
                Choice("Ping",
                    "Off: hits and actions count where you stand, at once.\n" +
                    $"On: hits check where the server would still have you; mitigation, Sprint and knockback immunity count late.\n" +
                    $"{Configuration.TypicalPingMs} ms is typical. Applies at once; not used in multiplayer, which has a real delay.",
                    PingLabel, () => config.Ping, ping => config.Ping = ping),
                new NumberSetting("Custom ping (ms)", "", (0, Configuration.MaxPingMs, 10), () => config.CustomPingMs,
                    ms => Save(() => config.CustomPingMs = Math.Clamp(ms, 0, Configuration.MaxPingMs))) { IsShown = () => config.Ping == PingSetting.Custom },
                Check("Resolve your own actions", "Your own skills take effect: casts, gauges, buffs and mitigation.", () => config.EnableUserActions,
                    on => config.EnableUserActions = on, effects.ResolveActions) with { StartsRow = true },
                Check("Require tank mitigation", "Some tankbusters check that you used enough mitigation.",
                    () => config.EnableTankMitigation, on => config.EnableTankMitigation = on) with { IsEnabled = () => config.EnableUserActions },
                Check("Damage checks",
                    "Bosses lose HP and enrage if the phase takes too long.\nYour buttons count; bots do an average party's damage.\nFull phases and pulls only; next start; local only.",
                    () => config.DamageChecks, on => config.DamageChecks = on),
                new NumberSetting("Slidecast window (ms)", "How early you can move before a cast ends without losing it.", (0, 5000, 50),
                    () => (int)MathF.Round(config.CastInterruptThreshold * 1000), ms => Save(() => config.CastInterruptThreshold = Math.Clamp(ms, 0, 5000) / 1000f))
                    { IsEnabled = () => config.EnableUserActions },
            ]),
            new("Runs",
            [
                Check("Mute the fight's music", "Plays no fight music.", () => config.SuppressBgm, on => config.SuppressBgm = on),
                Check("Success/failure marks", "Uses the game's own marks instead of the failure text.",
                    () => config.EnableMechanicResultMarks, on => config.EnableMechanicResultMarks = on),
                Check(StopRestartLabel, "Turns auto-restart off when a run fails.",
                    () => config.AutoDisableAutoRestart, on => config.AutoDisableAutoRestart = on, effects.StopRestartOnFailure),
            ]),
            new("Logs",
            [
                Check("Event logging", "Writes map effects and duty start/end to a file, for scenario making.",
                    () => config.EnableEventLogging, on => config.EnableEventLogging = on, effects.LogEvents),
                new ButtonSetting("Open logs folder", "Where event logging writes to.", effects.OpenLogs) { StartsRow = true },
                new ButtonSetting("Report a bug", "Tell us what broke. You see everything before it's sent.", effects.ReportBug),
                new ButtonSetting("Open bug report folder", "Every run's full log, to send by hand. Leave the sim first so the run is saved.",
                    effects.OpenBugReports),
            ]),
        ];
    }

    public const string StopRestartLabel = "Turn auto-restart off after a failure";

    private void Save(Action change)
    {
        change();
        save();
    }

    // then: what else the change does, once it is saved.
    private CheckSetting Check(string label, string tooltip, Func<bool> get, Action<bool> set, Action<bool>? then = null) => new(label, tooltip, get, on =>
    {
        Save(() => set(on));
        then?.Invoke(on);
    });

    private ChoiceSetting Choice<T>(string label, string tooltip, Func<T, string> name, Func<T> get, Action<T> set) where T : struct, Enum
    {
        var values = Enum.GetValues<T>();
        return new(label, tooltip, values.Select(name).ToList(), () => Array.IndexOf(values, get()), index => Save(() => set(values[index])));
    }

    private static string LookLabel(BotLookChoice look) => look switch
    {
        BotLookChoice.Miqote => "Miqo'te",
        BotLookChoice.AuRa => "Au Ra",
        _ => look.ToString(),
    };

    private static string LevelLabel(BotMovement level) => level switch
    {
        BotMovement.Perfect => "Easy",
        BotMovement.Human => "Normal",
        _ => "Party Finder",
    };

    private static string PingLabel(PingSetting setting) => setting == PingSetting.Typical ? $"{Configuration.TypicalPingMs} ms" : setting.ToString();

    private const float Width = 530;

    public PanelView View()
    {
        var layout = new PanelLayout(40, Width);
        foreach (var group in Groups)
        {
            layout.Group(group.Title);
            foreach (var setting in group.Settings.Where(setting => !setting.ClassicOnly && setting.IsShown()))
            {
                if (setting.StartsRow) layout.EndRow();
                var enabled = setting.IsEnabled();
                switch (setting)
                {
                    case CheckSetting check:
                        layout.Check(check.Label, check.Get(), check.Set, check.Tooltip, enabled);
                        break;
                    case ChoiceSetting choice:
                        layout.Choice(choice.Label, choice.Choices, choice.Get(), choice.Set, choice.Tooltip);
                        break;
                    case NumberSetting number:
                        layout.Number(number.Label, number.Get(), number.Range, number.Set, number.Tooltip, enabled);
                        break;
                    case ButtonSetting button:
                        layout.Button(button.Label, button.Click, button.Tooltip);
                        break;
                }
            }
        }
        return new("SimGym settings", Width, layout.Bottom + 18, layout.Items);
    }
}
