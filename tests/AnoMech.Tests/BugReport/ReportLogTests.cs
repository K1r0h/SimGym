using System.IO.Compression;
using System.Text;
using AnoMech.BugReport;
using AnoMech.Core;
using AnoMech.Core.Game.Party;
using AnoMech.Scenarios;
using AnoMech.Scenarios.Fru;

namespace AnoMech.Tests.BugReport;

public class ReportLogTests
{
    private static readonly PrivateWords Words = new(
        ["Kyra O'Testa", "Bob Lobbyist", "Player"], ["Sargatanas", "Omega"],
        ["QX7KPM", "hunter2secret", "relay.example.com", "janedoe", @"C:\Users\janedoe", "18014449511234567"]);

    private static string Line(string text) => $"12:34:56.789 {text}";
    private static string Scrub(string text) => string.Join('\n', ReportLog.Scrub([Line(text)], Words));
    private static string Unzip(string packed)
    {
        using var gzip = new GZipStream(new MemoryStream(Convert.FromBase64String(packed)), CompressionMode.Decompress);
        return new StreamReader(gzip, Encoding.UTF8).ReadToEnd();
    }

    private static readonly string[] Secrets =
        ["Kyra", "Testa", "Bob", "Lobbyist", "Sargatanas", "QX7KPM", "hunter2", "relay.example", "janedoe", "Users", "18014449511234567", "203.0.113", "/home", "SimGym.dll"];

    [TestCase("[Game] Kill: MainTank died at (1.0,2.0) -- Kyra O'Testa was hit")]
    [TestCase("[Game] Kill: kyra  o'testa@Sargatanas")]
    [TestCase("[Game] Kill: Kyra ran, then Lobbyist")]
    [TestCase("[RunController] Bob Lobbyist @ Sargatanas in QX7KPM")]
    [TestCase("[NativeMenu] password hunter2secret at relay.example.com")]
    [TestCase("[NativeMenu] wss://relay.example.com:7890/x and 203.0.113.7:7890")]
    [TestCase("[NativeMenu] not in C:\\Users\\Jane O'Doe\\plugins\\SimGym.dll today")]
    [TestCase("[NativeMenu] not in Z:/home/janedoe/SimGym.dll")]
    [TestCase("[NativeMenu] not in /home/jane doe/plugins/SimGym.dll")]
    [TestCase("[NativeMenu] not in \\\\server\\Users\\x")]
    [TestCase("[ZoneControl] ContentId=18014449511234567")]
    [TestCase("[SimEvents] A hook threw and was skipped: System.IO.IOException: The file Bob was here")]
    public void NothingPrivateIsLeft(string line)
    {
        var clean = Scrub(line);
        foreach (var secret in Secrets) Assert.That(clean, Does.Not.Contain(secret).IgnoreCase);
        Assert.That(clean, Does.StartWith("12:34:56.789 ["), "the rest of the line stays");
    }

    [TestCase("source=0x1012ABCD).", "source=(hidden)).")]
    [TestCase("source=0x10FFFE07).", "source=0x10FFFE07).")]
    [TestCase("goid 0x4000FE12", "goid 0x4000FE12")]
    [TestCase("id 0x0040000001234567", "id (hidden)")]
    [TestCase("peer 6f9619ff-8b86-d011-b42d-00c04fc964ff", "peer (hidden)")]
    [TestCase("fe80:0:0:0:1:2:3:4", "(hidden)")]
    [TestCase("mail a.b@example.com", "mail (hidden)")]
    public void IdsOfPlayersGoAndTheSimsOwnStay(string text, string expected)
        => Assert.That(Scrub($"[SimCharacter] {text}"), Is.EqualTo(Line($"[SimCharacter] {expected}")));

    // As the sim writes them.
    [TestCase("[EnemyAction] Cast: Cyclonic Break (40144) by Fatebreaker from (100.0,100.0) castSeconds=6.70.")]
    [TestCase("[EnemyAction] Mitigation check: MainTank has 45.0% against Magic, needs 40.0% -- survives.")]
    [TestCase("[DamageRace] t=61.20 Phase 1 damage check met with 1.4% to spare. You did 2.31M (10%). Needed 2314000, dealt 2400000.")]
    [TestCase("[ZoneGuard] armed -- stay #1, 0.00s in; territory Dalamud=1238 GameMain=1238 (inn 177/178), outbound [0x01A2x3]; conditions [Normal]")]
    [TestCase("[TeaP1LivingLiquid] Roll: tornadoes open NW/NE then SW/SE, 1/2 of 3")]
    [TestCase("[TopP5Delta] The Omega Protocol: Player Omega-M is a player's boss")]
    [TestCase("[MapController] Active layout at frame 3: 12 layers -- 0x1A2B:3/5 0x1A2C:0/7")]
    [TestCase("[AiManager] Move@12.5: MainTank (1.0,2.0) -> (3.0,4.0) for (0.00,1.00) 2.8y sprinting, leaving in 0.25s.")]
    [TestCase("[UmadP3BlackHoleAi] GrabTether: MainTank at (1.0,2.0)")]
    public void AnOrdinaryLineStaysAsItIs(string line) => Assert.That(Scrub(line), Is.EqualTo(Line(line)));

    [TestCase("[Multiplayer] Hosting a new session")]
    [TestCase("[RelayClient] Connected")]
    [TestCase("[RelayGroups] x")]
    [TestCase("[RelayPings] x")]
    [TestCase("[ScenarioSettingsSync] x arrived as 'y'")]
    [TestCase("[DebugMenu] x")]
    [TestCase("[Bgm] x")]
    [TestCase("[SomethingNew] x")]
    [TestCase("no part at all")]
    [TestCase("=== Damage Debug Snapshot ===\nKyra O'Testa\n=== end ===")]
    public void WhatIsNotKnownToBeHarmlessStaysHere(string line) => Assert.That(Scrub(line), Is.Empty);

    [Test]
    public void AnErrorKeepsItsKindAndWhereItCameFrom()
        => Assert.That(Scrub("[SimEvents] A hook threw and was skipped: System.IO.IOException: No C:\\Users\\Bob\r\nBob said so\r\n ---> System.Exception: Bob\r\n"
                + "   at AnoMech.Core.Game.SimEvents.Raise(Action hook) in C:\\Users\\janedoe\\src\\SimEvents.cs:line 84\r\n   at System.Action.Invoke()"),
            Is.EqualTo(Line("[SimEvents] A hook threw and was skipped: System.IO.IOException\n   at AnoMech.Core.Game.SimEvents.Raise(Action hook):line 84\n   at System.Action.Invoke()")));

    [Test]
    public void ButtonsPressedAfterLeavingAreLeftOut()
    {
        var press = Line("[LocalPlayerInputHooks] Action pressed: 7 (Action) -- Attack (job=32).");
        string[] log = [Line(ReportLog.RunMarker), press, Line(ReportLog.LeftMarker), press, Line("[ZoneGuard] Firewall lifted.")];
        Assert.That(ReportLog.Scrub(log, Words), Is.EqualTo(new[] { log[0], log[1], log[2], log[4] }));
    }

    [Test]
    public void APackedLogIsItsLinesAndNoWordsAreNeeded()
    {
        var packed = ReportLog.Pack([Line("[Game] one"), Line("[Game] two é")], new([], [], []), 1000, default);
        Assert.That(Unzip(packed.Packed), Is.EqualTo(Line("[Game] one") + "\n" + Line("[Game] two é") + "\n"));
        Assert.That(packed.Lines, Has.Count.EqualTo(2));
        Assert.That(ReportLog.Pack([], Words, 1000, default).Lines, Is.Empty);
    }

    [Test]
    public void TheNewestPartOfALongLogStaysAndTheWholeReportFits()
    {
        var random = new Rng(1);
        var log = Enumerable.Range(0, 60_000).Select(i => Line($"[AiManager] {i}: {random.Next(int.MaxValue)} {random.Next(int.MaxValue)}")).ToList();
        var packed = ReportLog.Pack(log, Words, Report.MaxLogBytes, default);
        Assert.That(packed.Lines[0], Is.EqualTo(ReportLog.CutNote));
        Assert.That(packed.Lines[^1], Is.EqualTo(log[^1]));
        Assert.That(packed.Lines.Skip(1), Is.EqualTo(log.TakeLast(packed.Lines.Count - 1)));
        Assert.That(Unzip(packed.Packed), Is.EqualTo(string.Join('\n', packed.Lines) + "\n"));

        // The longest texts there can be, each character escaped.
        var field = new string('\u0001', 500);
        var worst = new Report(field, new(field, field, field, field, field, true), new string('\u0001', Report.MaxWhat), new string('\u0001', Report.MaxContact), packed);
        Assert.That(worst.ToJson(), Has.Length.LessThanOrEqualTo(Report.MaxBytes).And.Length.GreaterThan(Report.MaxBytes / 2));
    }

    [Test]
    public void ARealRunsLogComesThroughNearlyWhole()
    {
        DiagnosticLog.Clear();
        ScenarioRun.Execute(typeof(FruFullPullScenario), 0, 1, new() { StopAt = 60 });
        var lines = DiagnosticLog.RunLines();
        var clean = ReportLog.Scrub(lines, Words);
        Assert.That(lines[0], Does.EndWith(ReportLog.RunMarker));
        Assert.That(clean.Count(line => line.Contains("[EnemyAction]")), Is.GreaterThan(10).And.EqualTo(lines.Count(line => line.Contains("[EnemyAction]"))));
        Assert.That(clean, Has.Count.GreaterThan(lines.Count * 9 / 10));
        Assert.That(clean.Where(line => line.Contains(ReportLog.Hidden)), Is.Empty);
    }

    [Test]
    public void OnlyTheLastRunIsTaken()
    {
        DiagnosticLog.Info("[Game] the run before");
        DiagnosticLog.MarkRun();
        DiagnosticLog.Info("[Game] this run");
        var lines = DiagnosticLog.RunLines();
        Assert.That(lines, Has.Count.EqualTo(2));
        Assert.That(lines[1], Does.EndWith("[Game] this run"));
    }

    // The whole lobby and fight, with everything the host and its peer log.
    [Test]
    public void AnOnlineLobbyLeavesNoNameCodeOrAddress()
    {
        var scenario = ScenarioCatalog.Create().Scenarios.First(s => s.SupportsMultiplayer);
        DiagnosticLog.Clear();
        var code = "";
        var ids = new List<string>();
        var run = MultiplayerRun.Play(scenario.GetType(), 0, 1, new PlayerSeat(PartyRole.MeleeDpsA), [new PlayerSeat(PartyRole.CasterDps)], immortal: true,
            configure: client => client.Multiplayer.DisplayName = client.IsHost ? "Hosty Zanzibar" : "Peery Quixote",
            inputs: [(1, 0, client =>
            {
                code = client.Multiplayer.SessionCode!;
                ids.AddRange(client.Multiplayer.Session.Names.Keys.Select(id => id.ToString()));
            })]);
        Assert.That(run.Failure, Is.Null);
        var raw = string.Join('\n', DiagnosticLog.Snapshot());
        string[] secrets = ["Zanzibar", "Quixote", code, TestRelay.Address, .. ids];
        Assert.That(code, Is.Not.Empty);
        foreach (var secret in secrets.Take(4)) Assert.That(raw, Does.Contain(secret), "the log itself has them");

        var clean = string.Join('\n', ReportLog.Scrub(DiagnosticLog.Snapshot(), new(["Hosty Zanzibar", "Peery Quixote"], [], [code])));
        foreach (var secret in secrets) Assert.That(clean, Does.Not.Contain(secret).IgnoreCase);
        Assert.That(clean, Does.Contain("[EnemyAction]"));
    }
}
