using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace AnoMech.BugReport;

// Packed: base64 of the gzipped Lines, or empty.
public sealed record PackedLog(string Packed, IReadOnlyList<string> Lines)
{
    public static readonly PackedLog None = new("", []);
}

// What is known to be private: whole names also go word by word, the rest only as it stands.
public sealed record PrivateWords(IReadOnlyCollection<string> Names, IReadOnlyCollection<string> Worlds, IReadOnlyCollection<string> Others);

// Makes a run's log fit to send. Only lines of parts known to write nothing private get through, so a new
// part's lines stay out until it is listed here, and those are scrubbed as well. Nor may two logs show that
// they came from the same player: times count from the run's start, and what stays the same for as long as a
// player's game runs is hidden.
public static partial class ReportLog
{
    public const string Hidden = "(hidden)";
    public const string CutNote = "(older lines left out)";
    public const string RunMarker = "=== New run ===";
    public const string LeftMarker = "[Game] Left the sim.";
    private const int MaxLineChars = 2000;

    // Left out for what they write: Multiplayer and Relay* (names, lobby codes, addresses), ScenarioSettingsSync
    // (text from the host), Bgm (the sound driver's own errors), SimAssets, and the debug tools.
    private static readonly HashSet<string> Parts =
    [
        "AccelerationBomb", "AccelerationBombDodge", "AiManager", "BattleCharas", "BotAttacks", "CastTime", "Countdown", "DamageRace",
        "EnemyAction", "EventFrameworkHelper", "EventObjects", "EventScheduler", "Game", "LimitBreak", "LocalPlayerInputHooks", "MapController",
        "MapEffect", "NativeMenu", "Natives", "Navigator", "Plugin", "RunController", "ScenarioSession", "SimCharacter", "SimEnemy",
        "SimEventObject", "SimEvents", "SimGymBugReport", "SimGymScenarioSettings", "SimGymSettings", "SimNpc", "SimParty", "ZoneControl", "ZoneGuard",
    ];

    // Bosses share these names. Hiding one in a boss's name would give the player's world away instead.
    private static readonly HashSet<string> BossWorlds =
        ["Alexander", "Bahamut", "Garuda", "Ifrit", "Odin", "Omega", "Phoenix", "Shiva", "Titan", "Twintania", "Ultima"];

    [GeneratedRegex(@"^\d\d:\d\d:\d\d\.\d{3} \[(?<part>\w+)")]
    private static partial Regex PartOfLine();

    // A scenario's own lines, named after its fight.
    [GeneratedRegex("^(Dsr|Fru|Tea|Top|Ucob|Umad|Uwu)[A-Z]")]
    private static partial Regex ScenarioPart();

    // The message can say anything; the kind of error and where it came from are enough.
    [GeneratedRegex(@"((?:Exception|Error)\b|would not (?:enable|disable)): .*")]
    private static partial Regex ErrorMessage();

    [GeneratedRegex(@"^(\s+at .*?\))(?: in .*?(:line \d+))?\s*$")]
    private static partial Regex StackFrame();

    // Up to the end of the line: folder names have spaces and quotes in them.
    [GeneratedRegex(@"(?:\b[A-Za-z]:[\\/]|\\\\|~/|%\w+%|(?<![\w./)])/[\w.@-]+/).*")]
    private static partial Regex FilePath();

    [GeneratedRegex(@"\b\w+://\S+|\b(?:[\w-]+\.)+[\w-]+:\d{2,5}\b|\b\d{1,3}(?:\.\d{1,3}){3}\b|\S+@[\w.-]+\.[A-Za-z]{2,}\b|\[?(?:[0-9A-Fa-f]{1,4}:){4,}[0-9A-Fa-f:]*\]?")]
    private static partial Regex NetworkAddress();

    // A real player's object, but not the bots' (0x10FFFE..); account and content ids; peer ids.
    [GeneratedRegex(@"\b0x(?!10FFFE)1[0-9A-Fa-f]{7}\b|\b0x[0-9A-Fa-f]{13,}\b|\b\d{12,}\b|\b[0-9A-Fa-f]{8}(?:-[0-9A-Fa-f]{4}){3}-[0-9A-Fa-f]{12}\b")]
    private static partial Regex Id();

    // Where things lie in the player's memory, the same until the game is closed.
    [GeneratedRegex(@"\b0x[0-9A-Fa-f]{9,}\b|(?<=\b(?:module|group|Graphics2?|TimelineObject|EnvManager|EnvScene|EnvSpace|EnvLocation)[=(])0x[0-9A-Fa-f]+")]
    private static partial Regex Pointer();

    // Where the player stands in the inn, and how often they have entered the sim.
    [GeneratedRegex(@"\(?-?\d+\.\d+, ?-?\d+\.\d+, ?-?\d+\.\d+\)?(?: rot -?\d+\.\d+)?|(?<=\bstay )#\d+")]
    private static partial Regex InnSpot();
    private static readonly HashSet<string> InnParts = ["MapController", "ZoneControl", "ZoneGuard"];

    // maxBytes: of the zipped log. The newest lines stay.
    public static PackedLog Pack(IReadOnlyList<string> log, PrivateWords words, int maxBytes, CancellationToken stop)
    {
        var lines = Scrub(log, words, stop);
        var from = 0;
        while (from < lines.Count)
        {
            stop.ThrowIfCancellationRequested();
            IReadOnlyList<string> kept = from == 0 ? lines : [CutNote, .. lines.Skip(from)];
            var zipped = Zip(kept);
            if (zipped.Length <= maxBytes) return new(Convert.ToBase64String(zipped), kept);
            from = lines.Count - (int)((lines.Count - from) * 0.95 * maxBytes / zipped.Length);
        }
        return PackedLog.None;
    }

    private static byte[] Zip(IReadOnlyList<string> lines)
    {
        using var zipped = new MemoryStream();
        using (var gzip = new GZipStream(zipped, CompressionLevel.Optimal))
        using (var text = new StreamWriter(gzip, new UTF8Encoding(false)))
            foreach (var line in lines)
            {
                text.Write(line);
                text.Write('\n');
            }
        return zipped.ToArray();
    }

    public static List<string> Scrub(IReadOnlyList<string> log, PrivateWords words, CancellationToken stop = default)
    {
        var known = Known(words);
        var clean = new List<string>();
        var left = false;
        TimeSpan? start = null;
        foreach (var entry in log)
        {
            stop.ThrowIfCancellationRequested();
            var lines = entry.Split('\n');
            var first = lines[0].TrimEnd('\r');
            if (first.Length > StampChars && first.EndsWith(RunMarker, StringComparison.Ordinal))
            {
                clean.Add($"{Since(first, ref start)}{first[StampChars..]}");
                continue;
            }
            if (PartOfLine().Match(first) is not { Success: true } match) continue;
            var part = match.Groups["part"].Value;
            if (!Parts.Contains(part) && !ScenarioPart().IsMatch(part)) continue;
            // What the player presses outside the sim is no part of it.
            left |= first.EndsWith(LeftMarker, StringComparison.Ordinal);
            if (left && part == "LocalPlayerInputHooks") continue;
            var text = ErrorMessage().Replace(first[StampChars..], "$1");
            if (InnParts.Contains(part)) text = InnSpot().Replace(text, Hidden);
            clean.Add(Since(first, ref start) + ScrubLine(text, known));
            // Of what follows only where an error came from.
            foreach (var line in lines.Skip(1))
                if (StackFrame().Match(line) is { Success: true } frame) clean.Add(ScrubLine(frame.Groups[1].Value + frame.Groups[2].Value, known));
        }
        return clean;
    }

    private static string ScrubLine(string line, Regex? known)
    {
        if (line.Length > MaxLineChars) line = line[..MaxLineChars];
        var text = FilePath().Replace(line, Hidden);
        text = NetworkAddress().Replace(text, Hidden);
        text = Id().Replace(text, Hidden);
        text = Pointer().Replace(text, Hidden);
        return known?.Replace(text, Hidden) ?? text;
    }

    // "HH:mm:ss.fff", as DiagnosticLog writes it.
    private const int StampChars = 12;

    // The time since the first line, not the player's clock.
    private static string Since(string line, ref TimeSpan? start)
    {
        if (!TimeSpan.TryParse(line.AsSpan(0, StampChars), CultureInfo.InvariantCulture, out var at)) return "--:--.---";
        var since = at - (start ??= at);
        // Past midnight.
        if (since < TimeSpan.Zero) since += TimeSpan.FromDays(1);
        return string.Create(CultureInfo.InvariantCulture, $"{(int)since.TotalMinutes:00}:{since.Seconds:00}.{since.Milliseconds:000}");
    }

    private static Regex? Known(PrivateWords words)
    {
        var names = Clean(words.Names).ToList();
        var whole = names.Select(name => $@"{Loose(name)}(?:\s?@\s?\w+)?")
            .Concat(Clean(words.Worlds).Where(world => !BossWorlds.Contains(world)).Concat(Clean(words.Others)).Select(Loose));
        // A single word of a name can be an everyday one, so only as it is written in the name.
        var pieces = names.SelectMany(name => name.Split(' ', '@')).Where(piece => piece.Length > 1).Select(Regex.Escape);
        string[] all = [.. whole.OrderByDescending(word => word.Length).Select(word => $"(?i:{word})"), .. pieces.Distinct()];
        return all.Length == 0 ? null : new Regex($@"(?<!\w)(?:{string.Join('|', all)})(?!\w)", RegexOptions.CultureInvariant);

        static string Loose(string word) => string.Join(@"\s+", word.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(Regex.Escape));
    }

    // "Player" stands in where a name is missing.
    private static IEnumerable<string> Clean(IEnumerable<string> words)
        => words.Select(word => word.Trim()).Where(word => word.Length > 1 && word != "Player").Distinct();
}
