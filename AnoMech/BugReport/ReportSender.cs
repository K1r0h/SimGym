using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace AnoMech.BugReport;

public sealed record SendResult(bool Sent, string Line);

// Posts one report. Never throws: whatever goes wrong becomes a line for the player.
public sealed partial class ReportSender(Uri address, string version, Func<HttpMessageHandler> handler, TimeSpan timeout)
{
    private const int MaxAnswerBytes = 4096;
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(15);

    // \z: $ would let a line break through.
    [GeneratedRegex(@"^SG-[0-9]{1,8}\z")]
    private static partial Regex ReportId();

    // Null without a usable address.
    public static ReportSender? For(string address, string version)
        => Uri.TryCreate($"{address.TrimEnd('/')}/report", UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps
            ? new(uri, version, NewHandler, Timeout)
            : null;

    // A redirect could hand the report to somebody else. No trace headers: they carry an id.
    public static SocketsHttpHandler NewHandler() => new() { AllowAutoRedirect = false, UseCookies = false, MaxResponseHeadersLength = 16, ActivityHeadersPropagator = null };

    public async Task<SendResult> Send(byte[] body, CancellationToken stop)
    {
        try
        {
            using var limit = CancellationTokenSource.CreateLinkedTokenSource(stop);
            limit.CancelAfter(timeout);
            using var client = new HttpClient(handler()) { Timeout = System.Threading.Timeout.InfiniteTimeSpan };
            using var request = new HttpRequestMessage(HttpMethod.Post, address) { Content = new ByteArrayContent(body) };
            request.Content.Headers.ContentType = new MediaTypeHeaderValue("application/json");
            request.Headers.UserAgent.Add(new("SimGym", version));
            using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, limit.Token).ConfigureAwait(false);
            return response.StatusCode switch
            {
                HttpStatusCode.Created => new(true, await IdOf(response, limit.Token).ConfigureAwait(false) is { } id
                    ? $"Sent, thank you! Report {id}" : "Sent, thank you! It came back without a report number."),
                HttpStatusCode.BadRequest => Failed("The mailbox couldn't read this report."),
                HttpStatusCode.RequestEntityTooLarge => Failed("The report is too big. Try it without the log."),
                HttpStatusCode.TooManyRequests => Failed("Too many reports right now. Please try again later."),
                HttpStatusCode.ServiceUnavailable => Failed("The mailbox is closed right now."),
                _ => Failed("The mailbox gave an answer we don't know."),
            };
        }
        catch (OperationCanceledException)
        {
            return Failed(stop.IsCancellationRequested ? "Sending was stopped." : $"No answer after {timeout.TotalSeconds:F0} seconds.");
        }
        catch (Exception)
        {
            return Failed("Couldn't reach the mailbox.");
        }
    }

    private static SendResult Failed(string why) => new(false, why);

    // The report is in by now, so an answer that makes no sense only costs the number.
    private static async Task<string?> IdOf(HttpResponseMessage response, CancellationToken stop)
    {
        try
        {
            var stream = await response.Content.ReadAsStreamAsync(stop).ConfigureAwait(false);
            await using (stream.ConfigureAwait(false))
            {
                var answer = new byte[MaxAnswerBytes + 1];
                var length = await stream.ReadAtLeastAsync(answer, answer.Length, throwOnEndOfStream: false, stop).ConfigureAwait(false);
                if (length > MaxAnswerBytes) return null;
                using var json = JsonDocument.Parse(answer.AsMemory(0, length));
                return json.RootElement.ValueKind == JsonValueKind.Object && json.RootElement.TryGetProperty("id", out var id)
                    && id.ValueKind == JsonValueKind.String && id.GetString() is { } text && ReportId().IsMatch(text) ? text : null;
            }
        }
        catch (Exception e) when (e is JsonException or IOException or HttpRequestException or OperationCanceledException or InvalidOperationException)
        {
            return null;
        }
    }
}
