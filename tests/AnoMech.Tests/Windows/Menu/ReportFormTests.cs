using System.IO.Compression;
using System.Text;
using System.Text.Json;
using AnoMech.BugReport;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Party;
using AnoMech.Scenarios;
using AnoMech.Scenarios.Fru;
using AnoMech.Windows.Menu;

namespace AnoMech.Tests.Windows;

public class ReportFormTests
{
    private static readonly RunInfo Run = new("Futures Rewritten", "P2 Diamond Dust", "NA", "DRK", "OT", false);
    private const string LogLine = "12:34:56.789 [Game] Kill: OffTank died";

    private ReportCapture capture = null!;
    private object moment = null!;
    private double now;
    private List<byte[]> sent = null!;
    private List<string> opened = null!;
    private TaskCompletionSource<SendResult> answer = null!;

    [SetUp]
    public void SetUp()
    {
        moment = "first run";
        capture = new(Run, [LogLine, "12:34:56.800 [Multiplayer] Bob"], new([], [], []), moment);
        now = 1000;
        sent = [];
        opened = [];
        answer = new();
    }

    private ReportForm Open(bool mailbox = true)
    {
        var form = new ReportForm(new("0.4.0.0", () => capture, () => moment, mailbox ? Send : null, () => opened.Add("github"), () => opened.Add("folder"), () => now));
        form.Open();
        Wait(form, () => form.Preview[^1] != "log: getting it ready...");
        return form;
    }

    private async Task<SendResult> Send(byte[] body, CancellationToken stop)
    {
        lock (sent) sent.Add(body);
        return await answer.Task.WaitAsync(stop);
    }

    private static void Wait(ReportForm form, Func<bool> done)
        => Assert.That(SpinWait.SpinUntil(() =>
        {
            form.Tick();
            return done();
        }, 5000), Is.True);

    private static void Type(ReportForm form, string text) => form.View().Items.Single(item => item.Kind == PanelKind.TextBox).Typed!(text);
    private static void Press(ReportForm form, string button) => form.View().Item(PanelKind.Button, button).Act!(0);
    private static bool Offers(ReportForm form, string button) => form.View().Items.Any(item => item.Kind == PanelKind.Button && item.Text == button);

    [Test]
    public void NothingGoesOutButByPressingSend()
    {
        var form = Open();
        Assert.That(form.CanSend, Is.False, "nothing is written yet");
        Press(form, "Send");
        Type(form, "  \n ");
        Press(form, "Send");
        Type(form, "It broke");
        Press(form, "See what is sent");
        Press(form, "Back");
        for (var i = 0; i < 100; i++) form.Tick();
        Assert.That(sent, Is.Empty);
        Press(form, "Send");
        Wait(form, () => sent.Count == 1);
    }

    [Test]
    public void OneReportAtATimeAndAMinuteBetweenThem()
    {
        var form = Open();
        Type(form, "It broke");
        form.Contact = "me";
        Press(form, "Send");
        Assert.That(form.Line, Is.EqualTo("Sending..."));
        Press(form, "Sending...");
        form.Send();
        answer.SetResult(new(true, "Sent, thank you! Report SG-7"));
        Wait(form, () => !form.Sending);
        Assert.That((form.Line, form.What, form.Contact, sent.Count), Is.EqualTo(("Sent, thank you! Report SG-7", "", "", 1)));

        Type(form, "It broke again");
        now += 59.5;
        Assert.That((form.SendLabel, form.CanSend), Is.EqualTo(("Send (1)", false)));
        form.Send();
        now += 0.5;
        Assert.That((form.SendLabel, form.CanSend), Is.EqualTo(("Send", true)));
        Assert.That(sent, Has.Count.EqualTo(1));
    }

    [Test]
    public void TheFormSaysOverSendThatReportsAreAnonymous()
    {
        var items = Open().View().Items;
        var send = items.Single(item => item.Text == "Send");
        foreach (var line in ReportForm.Promise) Assert.That(items.Single(item => item.Text == line).Y, Is.LessThan(send.Y));
        Assert.That(ReportForm.Promise[0], Does.StartWith("Reports are anonymous."));
    }

    [Test]
    public void AFailureKeepsTheTextAndPointsToGitHub()
    {
        var form = Open();
        Type(form, "It broke");
        form.Contact = "me";
        Press(form, "Send");
        answer.SetResult(new(false, "Couldn't reach the mailbox."));
        Wait(form, () => !form.Sending);
        Assert.That((form.What, form.Contact), Is.EqualTo(("It broke", "me")));
        Assert.That(form.Line, Does.StartWith("Couldn't reach the mailbox.").And.Contain("GitHub"));
        Press(form, "GitHub issues");
        Press(form, "Log folder");
        Assert.That(opened, Is.EqualTo(new[] { "github", "folder" }));
    }

    [Test]
    public void WhatIsWrittenWhileSendingIsKept()
    {
        var form = Open();
        Type(form, "It broke");
        Press(form, "Send");
        Type(form, "It broke, and another thing");
        answer.SetResult(new(true, "Sent"));
        Wait(form, () => !form.Sending);
        Assert.That(form.What, Is.EqualTo("It broke, and another thing"));
    }

    [Test]
    public async Task AnUnloadStopsASendAndNothingStartsAfterIt()
    {
        var form = Open();
        Type(form, "It broke");
        Press(form, "Send");
        Wait(form, () => sent.Count == 1);
        try { await form.Stop().WaitAsync(TimeSpan.FromSeconds(5)); }
        catch (OperationCanceledException) { }
        form.Tick();
        now += 100;
        form.Send();
        form.Open();
        Assert.That((form.Sending, form.CanSend, sent.Count), Is.EqualTo((false, false, 1)));
    }

    [Test]
    public void ThePreviewIsWhatIsSent()
    {
        var form = Open();
        Type(form, "It broke\nbadly");
        form.Contact = "me";
        var preview = form.Preview;
        Press(form, "Send");
        Wait(form, () => sent.Count == 1);
        using var json = JsonDocument.Parse(sent[0]);
        var log = new StreamReader(new GZipStream(new MemoryStream(json.RootElement.GetProperty("log").GetBytesFromBase64()), CompressionMode.Decompress), Encoding.UTF8).ReadToEnd();
        var fields = json.RootElement.EnumerateObject().Where(p => p.Name != "log")
            .Select(p => $"{p.Name}: {p.Value.ValueKind switch { JsonValueKind.True => "yes", JsonValueKind.False => "no", _ => p.Value.ToString() }}");
        Assert.That(string.Join('\n', preview), Is.EqualTo(string.Join('\n', fields) + "\n\nlog:\n" + log.TrimEnd('\n')));
        Assert.That(log, Is.EqualTo("00:00.000" + LogLine[12..] + "\n"));
    }

    [Test]
    public void WithoutTheTickTheLogStaysHere()
    {
        var form = Open();
        Type(form, "It broke");
        form.View().Item(PanelKind.Check, "Include the log of my last run").Act!(0);
        Assert.That(form.Preview, Has.None.Contains("Kill"));
        Press(form, "Send");
        Wait(form, () => sent.Count == 1);
        using var json = JsonDocument.Parse(sent[0]);
        Assert.That(json.RootElement.GetProperty("log").GetString(), Is.Empty);
    }

    [Test]
    public void WithoutAMailboxThereIsNoSend()
    {
        var form = Open(mailbox: false);
        Type(form, "It broke");
        form.Send();
        Assert.That(form.View().Items.Where(item => item.Kind == PanelKind.Button).Select(item => item.Text), Has.None.StartsWith("Send"));
        Assert.That((Offers(form, "GitHub issues"), Offers(form, "Log folder"), sent.Count), Is.EqualTo((true, true, 0)));
        Assert.That(form.Line, Does.Contain("GitHub"));
    }

    [Test]
    public void TooLongATextIsSaidNotCut()
    {
        var form = Open();
        Type(form, new string('a', Report.MaxWhat + 3));
        Assert.That((form.CanSend, form.Line), Is.EqualTo((false, "What happened is 3 characters too long.")));
        Type(form, new string('a', Report.MaxWhat));
        Assert.That(form.CanSend, Is.True);
        form.Contact = new string('a', Report.MaxContact + 1);
        Assert.That(form.CanSend, Is.False);
    }

    [Test]
    public void ANewerRunIsOfferedNotSwappedIn()
    {
        var form = Open();
        Assert.That(Offers(form, "Use my latest run"), Is.False);
        moment = "second run";
        capture = capture with { Run = Run with { Phase = "P5 Fulgent Blade" }, Moment = moment };
        Assert.That(form.Facts.Single(fact => fact.Name == "Phase").Value, Is.EqualTo("P2 Diamond Dust"));
        PanelChecks.AssertLaidOut(form.View());
        Press(form, "Use my latest run");
        Assert.That(form.Facts.Single(fact => fact.Name == "Phase").Value, Is.EqualTo("P5 Fulgent Blade"));
        Assert.That(Offers(form, "Use my latest run"), Is.False);
    }

    [Test]
    public void ItIsLaidOutCleanlyInEveryState([Values] bool mailbox, [Values] bool played)
    {
        capture = played ? capture with { Run = new(new('W', 90), new('W', 90), new('W', 90), "DRK", "MT", true) } : ReportCapture.Empty with { Moment = moment };
        var form = Open(mailbox);
        PanelChecks.AssertLaidOut(form.View());
        Type(form, new string('a', 2400));
        PanelChecks.AssertLaidOut(form.View());
        Type(form, "It broke");
        PanelChecks.AssertLaidOut(form.View());
        Press(form, "See what is sent");
        PanelChecks.AssertLaidOut(form.View());
        if (!mailbox) return;
        Press(form, "Back");
        Press(form, "Send");
        PanelChecks.AssertLaidOut(form.View());
        answer.SetResult(new(false, "The report is too big. Try it without the log."));
        Wait(form, () => !form.Sending);
        PanelChecks.AssertLaidOut(form.View());
    }

    [Test]
    public void ALongLogIsLeafedThroughToItsEnd()
    {
        capture = capture with { Log = Enumerable.Range(0, 300).Select(i => $"12:34:56.789 [Game] {i} {string.Concat(Enumerable.Repeat("words ", i % 60))}end").ToList() };
        var form = Open();
        form.Previewing = true;
        var seen = new StringBuilder();
        while (true)
        {
            var view = form.View();
            PanelChecks.AssertLaidOut(view);
            foreach (var item in view.Items.Where(item => item.Kind == PanelKind.Small)) seen.Append(item.Text);
            var next = view.Items.Single(item => item.Kind == PanelKind.Next);
            if (!next.Enabled) break;
            next.Act!(0);
        }
        Assert.That(seen.ToString(), Is.EqualTo(string.Concat(form.Preview)));
        form.View().Items.Single(item => item.Kind == PanelKind.Number).Act!(1);
        Assert.That(form.View().Items[0].Text, Is.EqualTo("v: 1"));
    }

    [Test]
    public void TheFactsComeFromTheRunAndStayAfterItEnds()
    {
        RunInfo? during = null;
        Game? game = null;
        ScenarioRun.Execute(typeof(FruFullPullScenario), 0, 1, new()
        {
            StopAt = 5, PlayerRole = PartyRole.OffTank,
            Probe = probe =>
            {
                game = probe.Game;
                during ??= ReportSource.InfoOf(probe.Game.LastRun!, "PLD");
            },
        });
        TestContext.Out.WriteLine(during);
        Assert.That((during!.Fight, during.Job, during.Role), Is.EqualTo(("Futures Rewritten", "PLD", "OT")));
        Assert.That(during.Phase, Does.Contain("Phase 1"));
        Assert.That(during.Strat, Is.Not.Empty);
        if (game!.LastRun is { } run) Assert.That(ReportSource.InfoOf(run, "PLD"), Is.EqualTo(during));
    }
}
