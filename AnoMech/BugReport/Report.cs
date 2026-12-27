using System;
using System.Buffers;
using System.Collections.Generic;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace AnoMech.BugReport;

// The run a report is about. All of it comes from our own lists of fights, strats and roles.
public sealed record RunInfo(string Fight, string Phase, string Strat, string Job, string Role, bool Online);

// Everything one report sends, and nothing besides.
public sealed record Report(string Plugin, RunInfo? Run, string What, string Contact, PackedLog Log)
{
    public const int Format = 1;
    public const int MaxWhat = 2000;
    public const int MaxContact = 100;
    public const int MaxBytes = 300_000;
    // Room for the longest texts with every character escaped, so typing never changes how much log fits.
    private const int TextBytes = 20_000;
    // Base64 makes four bytes of three.
    public const int MaxLogBytes = (MaxBytes - TextBytes) / 4 * 3;
    private const int MaxField = 100;

    // By name, as the mailbox reads them. The log comes last, on its own.
    public IReadOnlyList<(string Name, string Value)> Texts =>
    [
        ("plugin", Field(Plugin)), ("fight", Field(Run?.Fight)), ("phase", Field(Run?.Phase)), ("strat", Field(Run?.Strat)),
        ("job", Field(Run?.Job)), ("role", Field(Run?.Role)), ("what", Typed(What)), ("contact", Typed(Contact)),
    ];

    public bool Online => Run is { Online: true };

    public byte[] ToJson()
    {
        var buffer = new ArrayBufferWriter<byte>();
        // The default encoder makes six characters of every + in the log.
        using (var json = new Utf8JsonWriter(buffer, new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping }))
        {
            json.WriteStartObject();
            json.WriteNumber("v", Format);
            foreach (var (name, value) in Texts) json.WriteString(name, value);
            json.WriteBoolean("online", Online);
            json.WriteString("log", Log.Packed);
            json.WriteEndObject();
        }
        return buffer.WrittenSpan.ToArray();
    }

    private static string Field(string? text) => text is null ? "" : text.Length > MaxField ? text[..MaxField] : text;
    public static string Typed(string text) => text.ReplaceLineEndings("\n").Trim();
}
