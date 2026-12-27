using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.Json;
using AnoMech.BugReport;

namespace AnoMech.Tests.BugReport;

public class ReportSenderTests
{
    private static readonly Report Report = new("0.4.0.0", new("Futures Rewritten", "P2 Diamond Dust", "NA", "DRK", "OT", true), " It \"broke\"\r\ntwice + ü ", "me", new("QUJD+/==", ["x"]));

    // One https mailbox on this machine, with a certificate of its own. answer: the raw response, or null to say nothing.
    private sealed class Mailbox : IDisposable
    {
        private readonly TcpListener listener = new(IPAddress.Loopback, 0);
        private readonly X509Certificate2 certificate;
        private readonly CancellationTokenSource stop = new();
        public List<string> Requests { get; } = [];
        public string Address => $"https://localhost:{((IPEndPoint)listener.LocalEndpoint).Port}";

        public Mailbox(Func<string, string?> answer)
        {
            using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
            using var made = new CertificateRequest("CN=localhost", key, HashAlgorithmName.SHA256).CreateSelfSigned(DateTimeOffset.Now.AddDays(-1), DateTimeOffset.Now.AddDays(1));
            certificate = X509CertificateLoader.LoadPkcs12(made.Export(X509ContentType.Pfx), null);
            listener.Start();
            _ = Task.Run(async () =>
            {
                while (true)
                {
                    using var client = await listener.AcceptTcpClientAsync(stop.Token);
                    try
                    {
                        await using var tls = new SslStream(client.GetStream());
                        await tls.AuthenticateAsServerAsync(certificate);
                        var request = await Read(tls);
                        lock (Requests) Requests.Add(request);
                        if (answer(request) is not { } response) await Task.Delay(Timeout.Infinite, stop.Token);
                        else await tls.WriteAsync(Encoding.UTF8.GetBytes(response), stop.Token);
                    }
                    catch (Exception e) when (e is IOException or System.Security.Authentication.AuthenticationException) { }
                }
            });
        }

        private static async Task<string> Read(Stream stream)
        {
            var got = new MemoryStream();
            var buffer = new byte[65536];
            while (true)
            {
                var text = Encoding.Latin1.GetString(got.ToArray());
                var head = text.IndexOf("\r\n\r\n", StringComparison.Ordinal);
                if (head >= 0 && got.Length >= head + 4 + int.Parse(text.Split("Content-Length: ")[1].Split('\r')[0])) return Encoding.UTF8.GetString(got.ToArray());
                var read = await stream.ReadAsync(buffer);
                if (read == 0) return text;
                got.Write(buffer, 0, read);
            }
        }

        public void Dispose()
        {
            stop.Cancel();
            listener.Stop();
            certificate.Dispose();
        }
    }

    private static string Answer(string status, string body = "", string headers = "") => $"HTTP/1.1 {status}\r\nContent-Length: {Encoding.UTF8.GetByteCount(body)}\r\n{headers}\r\n{body}";

    // The plugin's own handler, but for trusting the certificate made here.
    private static ReportSender To(Mailbox mailbox, double seconds = 15, bool trusted = true) => new(new Uri(mailbox.Address + "/report"), "0.4.0.0", () =>
    {
        var handler = ReportSender.NewHandler();
        if (trusted) handler.SslOptions.RemoteCertificateValidationCallback = (_, _, _, _) => true;
        return handler;
    }, TimeSpan.FromSeconds(seconds));

    [Test]
    public async Task AReportArrivesAsAgreed()
    {
        using var mailbox = new Mailbox(_ => Answer("201 Created", """{"id":"SG-1234"}"""));
        var result = await To(mailbox).Send(Report.ToJson(), default);
        Assert.That(result, Is.EqualTo(new SendResult(true, "Sent, thank you! Report SG-1234")));
        var request = mailbox.Requests.Single().Split("\r\n\r\n", 2);
        Assert.That(request[0], Does.StartWith("POST /report HTTP/1.1\r\n").And.Contain("Content-Type: application/json\r\n").And.Contain("User-Agent: SimGym/0.4.0.0\r\n"));
        Assert.That(request[0].Split("\r\n").Skip(1).Select(header => header.Split(':')[0]), Is.EquivalentTo(new[] { "Host", "User-Agent", "Content-Type", "Content-Length" }));
        using var json = JsonDocument.Parse(request[1]);
        Assert.That(json.RootElement.EnumerateObject().ToDictionary(p => p.Name, p => p.Value.ToString()), Is.EquivalentTo(new Dictionary<string, string>
        {
            ["v"] = "1", ["plugin"] = "0.4.0.0", ["fight"] = "Futures Rewritten", ["phase"] = "P2 Diamond Dust", ["strat"] = "NA", ["job"] = "DRK", ["role"] = "OT",
            ["online"] = "True", ["what"] = "It \"broke\"\ntwice + ü", ["contact"] = "me", ["log"] = "QUJD+/==",
        }));
        Assert.That((json.RootElement.GetProperty("v").ValueKind, json.RootElement.GetProperty("online").ValueKind), Is.EqualTo((JsonValueKind.Number, JsonValueKind.True)));
    }

    [Test]
    public void AReportHasTheAgreedFieldsAndNoOthers([Values] bool played)
    {
        using var json = JsonDocument.Parse((played ? Report : new Report("0.4.0.0", null, "", "", PackedLog.None)).ToJson());
        Assert.That(json.RootElement.EnumerateObject().Select(field => field.Name),
            Is.EquivalentTo(new[] { "v", "plugin", "fight", "phase", "strat", "job", "role", "online", "what", "contact", "log" }));
    }

    [TestCase("""{"id":"SG-123456789"}""")]
    [TestCase("""{"id":"SG-1\n"}""")]
    [TestCase("""{"id":"SG-1 visit evil.example"}""")]
    [TestCase("""{"id":12}""")]
    [TestCase("""["SG-1"]""")]
    [TestCase("")]
    [TestCase("<html>")]
    public async Task ANumberThatIsNoneIsNotShown(string body)
    {
        using var mailbox = new Mailbox(_ => Answer("201 Created", body));
        Assert.That(await To(mailbox).Send([], default), Is.EqualTo(new SendResult(true, "Sent, thank you! It came back without a report number.")));
    }

    [Test]
    public async Task AHugeAnswerIsNotReadToTheEnd()
    {
        // Promises a gigabyte and stops: reading on would run into the timeout.
        using var mailbox = new Mailbox(_ => "HTTP/1.1 201 Created\r\nContent-Length: 1000000000\r\n\r\n{\"id\":\"SG-1\"}" + new string(' ', 10_000));
        Assert.That((await To(mailbox).Send([], default)).Line, Does.EndWith("without a report number."));
    }

    [TestCase("400 Bad Request", "couldn't read")]
    [TestCase("413 Payload Too Large", "too big")]
    [TestCase("429 Too Many Requests", "Too many reports")]
    [TestCase("503 Service Unavailable", "closed")]
    [TestCase("200 OK", "don't know")]
    [TestCase("500 Oops", "don't know")]
    public async Task ARefusalIsSaidPlainly(string status, string words)
    {
        using var mailbox = new Mailbox(_ => Answer(status, """{"id":"SG-1"}"""));
        var result = await To(mailbox).Send([], default);
        Assert.That(result.Sent, Is.False);
        Assert.That(result.Line, Does.Contain(words));
    }

    [TestCase("302 Found")]
    [TestCase("307 Temporary Redirect")]
    public async Task ARedirectIsNotFollowed(string status)
    {
        using var other = new Mailbox(_ => Answer("201 Created", """{"id":"SG-1"}"""));
        using var mailbox = new Mailbox(_ => Answer(status, "", $"Location: {other.Address}/report\r\n"));
        Assert.That((await To(mailbox).Send([], default)).Sent, Is.False);
        Assert.That((mailbox.Requests.Count, other.Requests.Count), Is.EqualTo((1, 0)));
    }

    [Test]
    public async Task SilenceEndsAtTheTimeoutAndAnUnloadEndsItAtOnce()
    {
        using var mailbox = new Mailbox(_ => null);
        Assert.That((await To(mailbox, 1).Send([], default)).Line, Is.EqualTo("No answer after 1 seconds."));
        using var stop = new CancellationTokenSource();
        var sending = To(mailbox).Send([], stop.Token);
        stop.CancelAfter(200);
        Assert.That((await sending.WaitAsync(TimeSpan.FromSeconds(5))).Sent, Is.False);
    }

    [Test]
    public async Task NobodyThereOrAWrongCertificateIsJustAFailure()
    {
        var gone = new Mailbox(_ => null);
        var sender = To(gone);
        gone.Dispose();
        Assert.That((await sender.Send([], default)).Line, Is.EqualTo("Couldn't reach the mailbox."));
        using var stranger = new Mailbox(_ => Answer("201 Created", """{"id":"SG-1"}"""));
        Assert.That((await To(stranger, trusted: false).Send([], default)).Line, Is.EqualTo("Couldn't reach the mailbox."));
        Assert.That(stranger.Requests, Is.All.Empty, "nothing was said to it");
    }

    [TestCase("", false)]
    [TestCase("http://reports.example.com", false)]
    [TestCase("reports.example.com", false)]
    [TestCase("https://reports.example.com", true)]
    [TestCase(ReportMailbox.Address, true)]
    [TestCase("https://reports.example.com/simgym/", true)]
    public void OnlyAnHttpsAddressCounts(string address, bool usable) => Assert.That(ReportSender.For(address, "0.4.0.0"), usable ? Is.Not.Null : Is.Null);
}
