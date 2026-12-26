using System;
using System.Collections.Generic;
using System.Linq;
using AnoMech.Core.Game.Party;

namespace AnoMech.Scenarios;

// One roll the player may force, for whichever window shows it. Choice 0 leaves it to the fight.
public sealed record ScenarioSetting(string Heading, IReadOnlyList<string> Choices, Func<int> Read, Action<int> Write)
{
    public const string Random = "Random";

    // The mechanic it belongs to. A setting with the same heading is that mechanic's own roll.
    public string Section { get; init; } = "";
    public Func<bool> IsShown { get; init; } = () => true;

    // -1 for a value none of the choices stands for.
    public int Selected
    {
        get => Read();
        set => Write(value);
    }

    public bool Forced => Selected != 0;

    public static ScenarioSetting Of<T>(string heading, Func<T?> get, Action<T?> set, params (string Label, T Value)[] choices) where T : struct
        => new(heading, [Random, .. choices.Select(choice => choice.Label)],
            () => get() is { } value ? Array.FindIndex(choices, choice => EqualityComparer<T>.Default.Equals(choice.Value, value)) is var at and >= 0 ? at + 1 : -1 : 0,
            index => set(index <= 0 ? null : choices[index - 1].Value));

    // For an override that is an index into the labels.
    public static ScenarioSetting Indexed(string heading, Func<int?> get, Action<int?> set, params string[] labels)
        => Of(heading, get, set, labels.Select((label, index) => (label, index)).ToArray());

    public static ScenarioSetting Role(string heading, Func<PartyRole?> get, Action<PartyRole?> set)
        => Of(heading, get, set, PerRole.All.Select(role => (SettingsGrid.RoleLabel(role), role)).ToArray());
}

// A phase of a full pull, or all there is of anything shorter.
public sealed record SettingsPage(string Name, IReadOnlyList<ScenarioSetting> Settings)
{
    public IReadOnlyList<ScenarioSetting> Shown => Settings.Where(setting => setting.IsShown()).ToList();
    public IReadOnlyList<ScenarioSetting> Forced => Shown.Where(setting => setting.Forced).ToList();
}

public sealed record ScenarioSettings(IReadOnlyList<SettingsPage> Pages)
{
    public ScenarioSettings(IEnumerable<ScenarioSetting> settings) : this([new SettingsPage("", settings.ToList())]) { }

    public int ForcedCount => Pages.Sum(page => page.Forced.Count);

    public void Reset()
    {
        foreach (var setting in Pages.SelectMany(page => page.Settings)) setting.Selected = 0;
    }
}

internal static class ScenarioSettingExtensions
{
    public static IEnumerable<ScenarioSetting> Under(this IEnumerable<ScenarioSetting> settings, string section)
        => settings.Select(setting => setting with { Section = section });
}
