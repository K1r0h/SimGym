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
                Check("Open when entering an inn", "Shows the menu whenever you enter an inn room.", () => config.OpenSimMenuOnInn, on => config.OpenSimMenuOnInn = on),
                Check("Game-style menu",
                    "On: the menu and settings look like the game's own windows.\nOff: the old ones. They also take over by themselves if the game-style ones have a problem;\n" +
                    "turn this off and on again to give those another try.",
                    () => config.GameStyleMenu, on => config.GameStyleMenu = on),
                Check("Small menu in the sim", "Shrinks the game-style menu while you are in the sim, so you see the arena.", () => config.SmallMenuInSim, on => config.SmallMenuInSim = on),
                Check("Shrink the old menu while running", "Folds the old menu up while a run plays.", () => config.AutoCollapseWhileRunning, on => config.AutoCollapseWhileRunning = on)
                    with { ClassicOnly = true },
                new ButtonSetting("Old menu", "Shows the old menu until you close it.", effects.OldMenu) { IsShown = () => config.GameStyleMenu },
            ]),
            new("Bots",
            [
                Choice("Looks", "What the bots look like. They get new looks each time you enter the sim,\nand keep them until you leave.",
                    LookLabel, () => config.BotLooks, look => config.BotLooks = look),
                Choice("Difficulty",
                    "Easy: bots move exactly as the strat says.\n" +
                    "Normal: they react late and stand a little off, but should still survive.\n" +
                    "Party Finder: sloppier, and now and then someone makes a real mistake.\n" +
                    "When a bot's mistake clearly ended the run, the chat says so.\n" +
                    "Applies from the next start. In multiplayer the host's choice counts.",
                    LevelLabel, () => config.BotMovement, level => config.BotMovement = level),
                Check("Bots attack",
                    "The bots play their job's rotation at the boss, for show: it does no damage and changes nothing\n" +
                    "about the mechanics. Applies at once. Not used in multiplayer.",
                    () => config.BotAttacks, on => config.BotAttacks = on),
            ]),
            new("Realism",
            [
                Choice("Ping",
                    "Off: hits check exactly where you stand, and your actions count at once.\n" +
                    "Otherwise hits check where the server would still have you, and your\n" +
                    $"mitigation, Sprint and knockback immunity count late, as in the real fight.\n{Configuration.TypicalPingMs} ms is typical.\n" +
                    "Applies at once. Not used in multiplayer, which has a real delay.",
                    PingLabel, () => config.Ping, ping => config.Ping = ping),
                new NumberSetting("Custom ping (ms)", "", (0, Configuration.MaxPingMs, 10), () => config.CustomPingMs,
                    ms => Save(() => config.CustomPingMs = Math.Clamp(ms, 0, Configuration.MaxPingMs))) { IsShown = () => config.Ping == PingSetting.Custom },
                Check("Resolve your own actions", "Your own skills take effect in the sim: casts, gauges, buffs and mitigation.", () => config.EnableUserActions,
                    on => config.EnableUserActions = on, effects.ResolveActions) with { StartsRow = true },
                Check("Require tank mitigation", "Some tankbusters (depending on scenario support) will check your mitigation.",
                    () => config.EnableTankMitigation, on => config.EnableTankMitigation = on) with { IsEnabled = () => config.EnableUserActions },
                Check("Damage checks",
                    "Bosses lose HP, and a phase you don't beat in time ends in the boss's enrage and a wipe.\n" +
                    "Your own buttons count; the bots do what an average party does. Turn on\n" +
                    "\"Resolve your own actions\" for that, or you count as an average player too.\n" +
                    "Only in full phases and full pulls. Applies from the next start. Not used in multiplayer.",
                    () => config.DamageChecks, on => config.DamageChecks = on),
                new NumberSetting("Slidecast window (ms)", "How long before a cast ends you can already move without losing it.", (0, 5000, 50),
                    () => (int)MathF.Round(config.CastInterruptThreshold * 1000), ms => Save(() => config.CastInterruptThreshold = Math.Clamp(ms, 0, 5000) / 1000f))
                    { IsEnabled = () => config.EnableUserActions },
            ]),
            new("Runs",
            [
                Check("Mute the fight's music", "The sim plays no music of its own.", () => config.SuppressBgm, on => config.SuppressBgm = on),
                Check("Success/failure marks", "Shows the game's own success and failure marks instead of the failure text.",
                    () => config.EnableMechanicResultMarks, on => config.EnableMechanicResultMarks = on),
                Check(StopRestartLabel, "On: a failed run turns auto-restart off.\nOff: auto-restart stays on and restarts after a failed run too.",
                    () => config.AutoDisableAutoRestart, on => config.AutoDisableAutoRestart = on, effects.StopRestartOnFailure),
            ]),
            new("Logs",
            [
                Check("Event logging", "Writes map effects and the start and end of duties to a file. Only useful for making scenarios.",
                    () => config.EnableEventLogging, on => config.EnableEventLogging = on, effects.LogEvents),
                new ButtonSetting("Open logs folder", "Where event logging writes to.", effects.OpenLogs) { StartsRow = true },
                new ButtonSetting("Report a bug", "Something broke? Tell us what happened. You see everything before it is sent.", effects.ReportBug),
                new ButtonSetting("Open bug report folder", "Every run's full log, to send by hand. Take the newest files, and leave the sim first,\nso the run is saved.",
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
