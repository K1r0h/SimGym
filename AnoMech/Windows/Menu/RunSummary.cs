using AnoMech.Core.Game;

namespace AnoMech.Windows.Menu;

public enum RunTone { Idle, Good, Mistake, Failed }

// The live run's state, else how the selected scenario's last run ended.
public static class RunSummary
{
    // lastRun: null when nothing ran yet. A run that ended belongs to the scenario it was of.
    public static (string Label, RunTone Tone) Of(SessionStatus? lastRun, bool ended, bool ofSelected, bool runActive)
    {
        if (lastRun is not { } status) return runActive ? ("Running", RunTone.Good) : ("Idle", RunTone.Idle);
        if (ended && !ofSelected) return ("Idle", RunTone.Idle);
        if (IsFailed(status)) return ("Failed", RunTone.Failed);
        return status switch
        {
            SessionStatus.Succeeded => ("Cleared", RunTone.Good),
            SessionStatus.CompletedWithMistake => ("Cleared with mistakes", RunTone.Mistake),
            _ when ended => ("Stopped", RunTone.Idle),
            SessionStatus.RunningWithMistake => ("Running with mistakes", RunTone.Mistake),
            _ => ("Running", RunTone.Good),
        };
    }

    public static bool IsFailed(SessionStatus status)
        => status is SessionStatus.Failed or SessionStatus.Frozen or SessionStatus.CompletedFailed;

    // A run still playing, as opposed to one frozen or finished and only left standing.
    public static bool IsLive(SessionStatus status)
        => status is SessionStatus.Running or SessionStatus.RunningWithMistake or SessionStatus.Failed;
}
