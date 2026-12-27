using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using AnoMech.Core;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Multiplayer;
using AnoMech.Scenarios;
using AnoMech.Windows.Menu;
using Dalamud.Game;
using Lumina.Excel.Sheets;

namespace AnoMech.BugReport;

// Run: null when there was none yet. Moment: changes when the run goes on or another one starts.
public sealed record ReportCapture(RunInfo? Run, IReadOnlyList<string> Log, PrivateWords Words, object? Moment)
{
    public static readonly ReportCapture Empty = new(null, [], new([], [], []), null);
}

// Reads the last run and what must not be sent with it out of the game. Main thread only.
internal sealed class ReportSource : IDisposable
{
    private readonly Game game;
    // Kept until the plugin unloads: the player may have left the lobby or changed character since the run.
    private readonly HashSet<string> names = [];
    private readonly HashSet<string> worlds = [];
    private readonly HashSet<string> others = [];

    public ReportSource(Game game)
    {
        this.game = game;
        game.RunStarted += OnRunStarted;
    }

    public void Dispose() => game.RunStarted -= OnRunStarted;

    private void OnRunStarted(RunScenarioParams run, bool local)
    {
        try { Remember(); }
        catch (Exception e) { DiagnosticLog.Warn($"[Plugin] Noting what to keep out of bug reports threw: {e}"); }
    }

    public object? Moment => game.LastRun is { } run ? (run, run.Status) : null;

    // Without knowing what to scrub there is no log.
    public ReportCapture Capture()
    {
        try
        {
            Remember();
            if (game.LastRun is not { } run) return ReportCapture.Empty;
            return new(InfoOf(run, JobName(run.PlayerJob)), DiagnosticLog.RunLines(), new([.. names], [.. worlds], [.. others]), Moment);
        }
        catch (Exception e)
        {
            DiagnosticLog.Warn($"[Plugin] Collecting a bug report threw: {e}");
            return ReportCapture.Empty with { Moment = Moment };
        }
    }

    public static RunInfo InfoOf(ScenarioSession run, string job)
    {
        var scenario = run.Scenario;
        var phase = scenario is ScenarioChain { Playing: { } leg } ? $"{scenario.DisplayName()}, {leg}" : scenario.DisplayName();
        var role = run.Roster.ToList().FindIndex(slot => slot is PlayerSlot);
        return new(scenario.Phase.Zone.Name, phase, StratOf(run), job, role < 0 ? "" : MenuModel.RoleLabels[role + 1], run.Mode != SessionMode.Local);
    }

    private static string StratOf(ScenarioSession run)
    {
        if (run.Mode == SessionMode.Peer) return "The host's choice";
        if (run.Strat is not { } index || index < 0 || index >= run.Scenario.AiStrats.Count) return "Solo";
        var strat = run.Scenario.AiStrats[index];
        return strat.Group is { } group && group != strat.Name ? $"{group}, {strat.Name}" : strat.Name;
    }

    // English whatever the client's language, so reports read the same.
    private static string JobName(uint job)
        => Plugin.DataManager.GetExcelSheet<ClassJob>(ClientLanguage.English).GetRowOrDefault(job)?.Abbreviation.ExtractText() ?? "";

    private void Remember()
    {
        Add(names, Plugin.PlayerState.CharacterName, Plugin.ObjectTable.LocalPlayer?.Name.TextValue, Plugin.Multiplayer.DisplayName);
        Add(worlds, Plugin.PlayerState.HomeWorld.ValueNullable?.Name.ExtractText(), Plugin.PlayerState.CurrentWorld.ValueNullable?.Name.ExtractText());
        foreach (var member in Plugin.PartyList)
        {
            Add(names, member.Name.TextValue);
            Add(worlds, member.World.ValueNullable?.Name.ExtractText());
        }
        foreach (var name in Plugin.Multiplayer.Session.Names.Values) Add(names, name);
        if (game.LastRun is { } run)
            // A peer's bots are puppets too, named after their job.
            foreach (var puppet in run.Roster.OfType<PuppetSlot>().Where(puppet => PartyPresets.Standard.All(bot => bot.Name != puppet.Preset.Name)))
                Add(names, puppet.Preset.Name);

        var config = Plugin.Config;
        Add(others, Plugin.Multiplayer.SessionCode, config.RelayAccessToken, config.PeerSecret, config.RelayServerUrl, config.HostRelayUrl, HostOf(config.ActiveRelayUrl()));
        if (Plugin.PlayerState.ContentId is not 0 and var id) Add(others, $"{id}", $"{id:X}", $"0x{id:X}");
        Add(others, Environment.UserName, Environment.MachineName, Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), Path.GetDirectoryName(DiagnosticLog.LogDirectory));
    }

    private static string HostOf(string url) => Uri.TryCreate(url, UriKind.Absolute, out var uri) ? uri.Host : url;

    private static void Add(HashSet<string> known, params ReadOnlySpan<string?> values)
    {
        foreach (var value in values)
            if (!string.IsNullOrWhiteSpace(value)) known.Add(value);
    }
}
