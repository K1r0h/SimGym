using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using AnoMech.BugReport;

namespace AnoMech.Windows.Menu;

// Where the form gets its facts and what its buttons do. Send: null while there is no mailbox.
public sealed record ReportLinks(
    string Version, Func<ReportCapture> Capture, Func<object?> Moment, Func<byte[], CancellationToken, Task<SendResult>>? Send,
    Action OpenIssues, Action OpenFolder, Func<double> Seconds);

// The bug report form, for both the game-style window and the old one. Main thread only: packing and sending
// run elsewhere, and Tick picks up what they left. Nothing goes out but by Send.
public sealed class ReportForm(ReportLinks links)
{
    private const double SecondsBetween = 60;
    private const string StillHere = "Your text is still here. GitHub works too.";

    // Shown over Send. "Added", since nobody can answer for what the player writes.
    public static readonly IReadOnlyList<string> Promise =
        ["Reports are anonymous. Your character, world and account are never added.", "Add your Discord name only if you want an answer."];

    private readonly CancellationTokenSource stop = new();
    private ReportCapture capture = ReportCapture.Empty;
    private PackedLog log = PackedLog.None;
    // The log's lines as wide as the game-style window.
    private IReadOnlyList<string> wrapped = [];
    private Task<(PackedLog Log, IReadOnlyList<string> Wrapped)>? packing;
    private Task droppedPacking = Task.CompletedTask;
    private CancellationTokenSource? packingStop;
    private Task<SendResult>? sending;
    private string sentWhat = "";
    private string sentContact = "";
    private double? pressedAt;
    private string outcome = "";
    private string what = "";

    public string What
    {
        get => what;
        set
        {
            if (what.Length == 0 && value.Length > 0) outcome = "";
            what = value;
        }
    }

    public string Contact { get; set; } = "";
    public bool IncludeLog { get; set; } = true;
    public bool Previewing { get; set; }
    private int page;

    public bool HasMailbox => links.Send != null;
    public bool Sending => sending != null;
    public bool HasRun => capture.Run != null;
    // The run went on, or another one was played, since the form was opened.
    public bool HasNewerRun => !Sending && !Equals(capture.Moment, links.Moment());

    // On every opening. What was typed stays.
    public void Open()
    {
        if (Sending) return;
        outcome = "";
        Previewing = false;
        UseLatestRun();
    }

    public void UseLatestRun()
    {
        if (Sending || stop.IsCancellationRequested) return;
        packingStop?.Cancel();
        if (packing != null) droppedPacking = Task.WhenAll(droppedPacking, packing);
        packingStop = CancellationTokenSource.CreateLinkedTokenSource(stop.Token);
        capture = links.Capture();
        (log, wrapped) = (PackedLog.None, []);
        page = 0;
        var (lines, words, token) = (capture.Log, capture.Words, packingStop.Token);
        packing = Task.Run(() =>
        {
            var packed = ReportLog.Pack(lines, words, Report.MaxLogBytes, token);
            return (packed, (IReadOnlyList<string>)packed.Lines.SelectMany(line => TextWidth.Wrap(line, Full)).ToList());
        }, token);
        capture = capture with { Log = [] };
    }

    public void Tick()
    {
        if (packing is { IsCompleted: true } packed)
        {
            packing = null;
            // A log that can't be scrubbed stays here.
            if (packed.IsCompletedSuccessfully) (log, wrapped) = packed.Result;
            _ = packed.Exception;
        }
        if (sending is not { IsCompleted: true } sent) return;
        sending = null;
        _ = sent.Exception;
        var result = sent.IsCompletedSuccessfully ? sent.Result : new(false, "Sending didn't work.");
        outcome = result.Sent ? result.Line : $"{result.Line} {StillHere}";
        if (!result.Sent) return;
        // Unless the player has gone on writing. The contact goes too, so it is never sent twice unasked.
        if (what == sentWhat) what = "";
        if (Contact == sentContact) Contact = "";
    }

    // Before an unload; done once nothing of ours runs any more.
    public Task Stop()
    {
        stop.Cancel();
        return Task.WhenAll(new Task?[] { droppedPacking, packing, sending }.OfType<Task>());
    }

    private Report Current => new(links.Version, capture.Run, What, Contact, IncludeLog ? log : PackedLog.None);

    private int SecondsLeft => pressedAt is { } at ? (int)Math.Ceiling(Math.Max(0, at + SecondsBetween - links.Seconds())) : 0;

    // Why Send is off; null when it isn't.
    private string? Missing =>
        Sending ? "Sending..."
        : Report.Typed(What).Length > Report.MaxWhat ? $"What happened is {Report.Typed(What).Length - Report.MaxWhat} characters too long."
        : Report.Typed(Contact).Length > Report.MaxContact ? $"The contact is {Report.Typed(Contact).Length - Report.MaxContact} characters too long."
        : SecondsLeft is > 0 and var left ? $"You can send another report in {left} seconds."
        : Report.Typed(What).Length == 0 ? "Write what happened, then press Send."
        : IncludeLog && packing != null ? "Getting the log ready..."
        : null;

    public bool CanSend => HasMailbox && !stop.IsCancellationRequested && Missing == null;
    public string SendLabel => Sending ? "Sending..." : SecondsLeft is > 0 and var left ? $"Send ({left})" : "Send";
    public string Line =>
        !HasMailbox ? "This form can't send yet. Please use GitHub, with the newest file from the log folder."
        : Sending || outcome.Length == 0 ? Missing ?? "Nothing is sent until you press Send."
        : outcome;

    public void Send()
    {
        if (!CanSend) return;
        pressedAt = links.Seconds();
        outcome = "";
        (sentWhat, sentContact) = (what, Contact);
        var (report, send, token) = (Current, links.Send!, stop.Token);
        sending = Task.Run(() => send(report.ToJson(), token), token);
    }

    public void OpenIssues() => links.OpenIssues();
    public void OpenFolder() => links.OpenFolder();

    public IReadOnlyList<(string Name, string Value)> Facts
    {
        get
        {
            var run = capture.Run;
            return
            [
                ("Plugin", links.Version), ("Fight", run?.Fight ?? "no run yet"), ("Phase", run?.Phase ?? "-"), ("Strat", run?.Strat ?? "-"),
                ("Job", run?.Job ?? "-"), ("Role", run?.Role ?? "-"), ("Online lobby", run is { Online: true } ? "yes" : "no"),
            ];
        }
    }

    // Everything Send sends, the log unzipped.
    public IReadOnlyList<string> Preview => [.. PreviewTop, .. Current.Log.Lines];

    private IReadOnlyList<string> PreviewTop
    {
        get
        {
            var report = Current;
            var lines = report.Texts.Append(("online", report.Online ? "yes" : "no")).SelectMany(text => $"{text.Item1}: {text.Item2}".Split('\n'));
            return [$"v: {Report.Format}", .. lines, "", report.Log.Lines.Count > 0 ? "log:" : IncludeLog && packing != null ? "log: getting it ready..." : "log: none"];
        }
    }

    private const float Left = PanelLayout.Left;
    private const float Width = 640;
    private const float Full = Width - 2 * Left;
    private const float LineHeight = 16;
    private const int LinesOnPage = 34;

    public PanelView View() => Previewing ? PreviewView() : FormView();

    private PanelView FormView()
    {
        var typed = Report.Typed(What).Length;
        var y = 40f;
        var items = new List<PanelItem>
        {
            new(PanelKind.Title, "What happened", Left, y, 200, 18),
            new(PanelKind.Small, typed > Report.MaxWhat * 3 / 4 ? $"{typed} of {Report.MaxWhat}" : "", Width - Left - 100, y, 100, LineHeight),
            new(PanelKind.TextBox, What, Left, y + 20, Full, 362)
                { Hint = "What went wrong, and what should have happened?", MaxChars = Report.MaxWhat, Typed = text => What = text },
        };
        y += 390;
        items.Add(new(PanelKind.Title, "Contact (optional)", Left, y, 200, 18));
        items.Add(new(PanelKind.TextLine, Contact, Left + 210, y - 5, Full - 210, 28)
            { Hint = "Discord name if you want an answer", MaxChars = Report.MaxContact, Typed = text => Contact = text });
        y += 30;
        items.Add(new(PanelKind.Title, "Sent along", Left, y, 200, 18));
        if (HasNewerRun) items.Add(new(PanelKind.Button, "Use my latest run", Width - Left - 200, y - 4, 200, 28) { Act = _ => UseLatestRun() });
        y += 24;
        const int rows = 4;
        const float column = Full / 2;
        for (var i = 0; i < Facts.Count; i++)
        {
            var text = $"{Facts[i].Name}: {Facts[i].Value}";
            items.Add(new(PanelKind.Small, TextWidth.Cut(text, column - 10), Left + i / rows * column, y + i % rows * LineHeight, column - 10, LineHeight) { Tooltip = text });
        }
        y += rows * LineHeight + 6;
        items.Add(new(PanelKind.Check, "Include the log of my last run", Left, y + 4, 230, 20)
        {
            Selected = IncludeLog && HasRun, Enabled = HasRun, Act = on => IncludeLog = on != 0,
            Tooltip = "What the sim did during the run. Names, worlds, lobby codes, addresses and\nfolders are taken out before it is sent.",
        });
        items.Add(new(PanelKind.Button, "See what is sent", Width - Left - 200, y, 200, 28) { Act = _ => Previewing = true });
        y += 32;
        foreach (var line in Promise)
        {
            items.Add(new(PanelKind.Text, line, Left, y, Full, 18));
            y += 18;
        }
        items.Add(new(PanelKind.Note, Line, Left, y, Full, 20));
        y += 24;
        items.Add(new(PanelKind.Button, "GitHub issues", Left, y, 160, 28) { Tooltip = ReportMailbox.IssuesPage, Act = _ => OpenIssues() });
        items.Add(new(PanelKind.Button, "Log folder", Left + 166, y, 160, 28) { Tooltip = "Where every run's full log is kept. Those can have names in them.", Act = _ => OpenFolder() });
        if (HasMailbox) items.Add(new(PanelKind.Button, SendLabel, Width - Left - 200, y, 200, 28) { Enabled = CanSend, Act = _ => Send() });
        return new("Report a bug", Width, y + 28 + 14, items.Where(item => item.Kind != PanelKind.Small || item.Text.Length > 0).ToList());
    }

    private PanelView PreviewView()
    {
        IReadOnlyList<string> rest = IncludeLog ? wrapped : [];
        var top = PreviewTop.SelectMany(line => TextWidth.Wrap(line, Full)).ToList();
        var count = top.Count + rest.Count;
        var pages = (count + LinesOnPage - 1) / LinesOnPage;
        page = Math.Clamp(page, 0, pages - 1);
        var from = page * LinesOnPage;
        var items = Enumerable.Range(from, Math.Min(LinesOnPage, count - from))
            .Select(i => new PanelItem(PanelKind.Small, i < top.Count ? top[i] : rest[i - top.Count], Left, 40 + (i - from) * LineHeight, Full, LineHeight))
            .ToList();
        const float y = 40 + LinesOnPage * LineHeight + 8;
        items.Add(new(PanelKind.Previous, "", Left, y, 28, 28) { Enabled = page > 0, Tooltip = "Previous page", Act = _ => page-- });
        items.Add(new(PanelKind.Next, "", Left + 30, y, 28, 28) { Enabled = page < pages - 1, Tooltip = "Next page", Act = _ => page++ });
        items.Add(new(PanelKind.Number, "", Left + 66, y, 120, 28) { Value = page + 1, Range = (1, pages, 1), Tooltip = "Page", Act = to => page = to - 1 });
        items.Add(new(PanelKind.Text, $"of {pages}", Left + 194, y + 4, 100, 20));
        items.Add(new(PanelKind.Button, "Back", Width - Left - 200, y, 200, 28) { Act = _ => Previewing = false });
        return new("What is sent", Width, y + 28 + 14, items);
    }
}
