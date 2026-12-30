using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;

namespace AnoMech.Core.Game;

// Whether an entry looks at where the party stands. Bots that dawdle (Ai.BotHabits) mind it.
public enum Judging
{
    Unknown,
    None,
    // Shows the party something, and does nothing to anybody yet: a cast bar, a marker, a pose.
    Shown,
    Hit,
    // Knocks somebody away from where a hit found them: a small step before it lands changes the way they go.
    Push,
    // A strat gives its next order.
    Order,
}

// Time-based event queue. Owned by Game; scenarios schedule actions via the
// world.Events passthrough (world.Events.Add(offset, ...)) and SimObjects that
// need to schedule receive the instance via constructor injection. Game.Tick
// advances the scheduler (scaled by Game.EventTimeScale) before World.Tick;
// ScenarioSession.End clears it between scenarios.
public sealed class EventScheduler
{
    private readonly List<Entry> entries = new();
    private float elapsed;

    // Timeline lines that dealt a hit as they fired this run: a loop's next round will too.
    private readonly HashSet<string> hittingLines = new();
    private string? firing;

    public float Elapsed => elapsed;

    // When the timeline last did something the party may have to read: a cast, a marker, a tether.
    public float LastNews { get; private set; } = float.NegativeInfinity;

    // Moves the clock without firing; whatever falls due fires on the next Tick.
    public void Advance(float seconds) => elapsed += MathF.Max(0f, seconds);

    // Right after a run is scheduled: puts its zero this far ahead, so all of it waits.
    public void HoldStart(float seconds) => elapsed -= MathF.Max(0f, seconds);

    // Add offsets inside `schedule` count from t=0, not now: an Ai started late still means its
    // times as run times. Entries already past fire on the next Tick.
    public T FromRunStart<T>(Func<T> schedule)
    {
        var now = elapsed;
        elapsed = 0f;
        try
        {
            return schedule();
        }
        finally
        {
            elapsed = now;
        }
    }
    // No more scheduled work. A scenario's whole timeline lives in this queue, so this
    // doubles as a generic "reached its declared end" signal for whoever's watching (Game
    // uses it to infer a clean run for the mechanic-streak counter) without needing scenarios
    // to report completion themselves.
    public bool IsEmpty => entries.Count == 0;

    // An action landed just now.
    public void NoteHit()
    {
        if (firing is not null) hittingLines.Add(firing);
    }

    // The entries ahead that where somebody stands may matter to, in order.
    public IEnumerable<(float Time, Judging Judging)> Judgings
    {
        get
        {
            foreach (var entry in entries)
                if (entry.Judging == Judging.Unknown && hittingLines.Contains(entry.Source)) yield return (entry.Time, Judging.Hit);
                else if (entry.Judging is not (Judging.None or Judging.Shown)) yield return (entry.Time, entry.Judging);
        }
    }

    public float? LastHitBefore(float before)
    {
        float? last = null;
        foreach (var (time, judging) in Judgings)
        {
            if (time >= before) break;
            if (judging is Judging.Hit or Judging.Push) last = time;
        }
        return last;
    }

    // The caller's file:line rides along to the fire log, so a trace line leads back to the
    // timeline entry. Wrappers that schedule on their caller's behalf forward their own caller info.
    public void Add(float offset, Action action, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0)
        => Add(Judging.Unknown, offset, action, file, line);

    // For an entry whose bearing on where people stand is known.
    public void Add(Judging judging, float offset, Action action, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0)
        => Insert(Reach.Phase, judging, offset, action, file, line);

    // What follows a phase that may end early (DamageRace.AfterPhase): it moves with that end.
    internal void AddAfterPhase(Judging judging, float offset, Action action, string file, int line)
        => Insert(Reach.After, judging, offset, action, file, line);

    // No part of the mechanics, so it comes when it was due however the phase ends: a button's effect, a corpse fading.
    public void AddLasting(float offset, Action action, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0)
        => Insert(Reach.Lasting, Judging.Unknown, offset, action, file, line);

    public void AddLasting(Judging judging, float offset, Action action, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0)
        => Insert(Reach.Lasting, judging, offset, action, file, line);

    private void Insert(Reach reach, Judging judging, float offset, Action action, string file, int line)
    {
        var time = elapsed + MathF.Max(0f, offset);
        var index = entries.FindIndex(e => e.Time > time);
        var entry = new Entry(time, action, judging, $"{Path.GetFileName(file)}:{line}", reach);
        if (index < 0) entries.Add(entry);
        else entries.Insert(index, entry);
    }

    public void Tick(float deltaSeconds)
    {
        elapsed += deltaSeconds;
        while (entries.Count > 0 && entries[0].Time <= elapsed)
        {
            var due = entries[0];
            entries.RemoveAt(0);
            // An unhandled exception here previously took down every remaining
            // entry, not just this one: the exception unwinds straight out of
            // Tick, so the next call from a later frame resumes at whatever's
            // now first in the queue -- but if that one throws too (a scenario
            // bug that fires on every subsequent tick, e.g. stale replicated
            // state one specific scenario's Ai reads), the whole rest of the run
            // silently stops progressing, one discarded entry at a time, with
            // nothing but a log line to show for it. Isolating each entry means
            // one broken callback loses only itself.
            Plugin.Log.Verbose($"[EventScheduler] fired {due.Source} (due {due.Time:F2})");
            firing = due.Judging == Judging.Unknown ? due.Source : null;
            if (due.Judging is Judging.Unknown or Judging.Shown) LastNews = due.Time;
            try
            {
                due.Action();
            }
            catch (Exception e)
            {
                DiagnosticLog.Warn($"[EventScheduler] Scheduled action at t={due.Time:F2} ({due.Source}) threw and was skipped: {e}");
            }
            firing = null;
        }
    }

    // Drops what is still to come; the run's clock goes on.
    public void Cut() => entries.Clear();

    // The phase ends this many seconds after its time, or before it if negative: the rest of it never comes, and
    // what follows it moves along.
    internal void EndPhase(float late)
    {
        var kept = entries.Where(e => e.Reach != Reach.Phase)
            .Select(e => e.Reach == Reach.After ? e with { Time = e.Time + late } : e).OrderBy(e => e.Time).ToList();
        entries.Clear();
        entries.AddRange(kept);
    }

    public void Clear()
    {
        entries.Clear();
        hittingLines.Clear();
        elapsed = 0f;
        LastNews = float.NegativeInfinity;
    }

    private enum Reach { Phase, After, Lasting }

    private readonly record struct Entry(float Time, Action Action, Judging Judging, string Source, Reach Reach);
}
