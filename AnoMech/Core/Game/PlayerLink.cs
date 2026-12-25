using System;
using System.Collections.Generic;

namespace AnoMech.Core.Game;

// The simulated connection between the local player's client and the server that judges them. A
// mechanic the player sees now was judged half a round trip ago, on what had reached the server by
// then: a position one round trip old, and no fresher than the client's last report of it. With no
// ping it stays out of the way: Known is null and presses count at once.
internal sealed class PlayerLink
{
    // UNVERIFIED: how often the client reports its position while it moves.
    public const float ReportInterval = 0.1f;

    // Frame times summed up never land exactly on a delay.
    private const double Slack = 1e-4;

    private readonly Queue<(double SentAt, Placement Body)> underway = new();
    private readonly List<(double Due, Action Run)> presses = [];
    private double clock;
    private double? running;
    private Placement lastSent;
    private double lastSentAt;

    // Round trip, seconds.
    public float Ping { get; private set; }

    // Where the server has the player; null for wherever they stand.
    public Placement? Known { get; private set; }

    // Once a frame, before anything is judged. settled: the server is moving the player itself, so
    // it knows where they are.
    public void Tick(float deltaSeconds, float ping, Func<Placement> body, bool settled)
    {
        clock += deltaSeconds;
        Ping = ping;
        if (ping <= 0f)
        {
            Settle();
            RunDue(double.PositiveInfinity);
            return;
        }
        Report(body(), settled);
        RunDue(clock + Slack);
    }

    private void Report(Placement now, bool settled)
    {
        if (settled || Known is null)
        {
            underway.Clear();
            Known = lastSent = now;
            lastSentAt = double.NegativeInfinity;
            return;
        }
        if (now != lastSent && clock - lastSentAt >= ReportInterval - Slack)
        {
            underway.Enqueue((clock, now));
            lastSent = now;
            lastSentAt = clock;
        }
        while (underway.TryPeek(out var report) && report.SentAt + Ping <= clock + Slack)
            Known = underway.Dequeue().Body;
    }

    // The server just put the player somewhere, so nothing reported before counts any more.
    public void Settle()
    {
        Known = null;
        underway.Clear();
    }

    // Runs once what the player did now has made it halfway, to the server. From inside such a run,
    // the way back: once the player sees it.
    public void AfterOneWay(Action run)
    {
        if (Ping <= 0f) run();
        else presses.Add(((running ?? clock) + Ping / 2f, run));
    }

    public void Clear()
    {
        Settle();
        presses.Clear();
    }

    private void RunDue(double until)
    {
        for (var i = 0; i < presses.Count;)
        {
            var (due, run) = presses[i];
            if (due > until)
            {
                i++;
                continue;
            }
            presses.RemoveAt(i);
            running = due;
            try
            {
                run();
            }
            finally
            {
                running = null;
            }
        }
    }
}
