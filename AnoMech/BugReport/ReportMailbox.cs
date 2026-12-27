namespace AnoMech.BugReport;

// Where the bug report form sends to, https only. Emptied, the form has no Send and points to GitHub and
// the log folder instead.
public static class ReportMailbox
{
    public const string Address = "https://simgym-mailbox.k1r0h.workers.dev";
    public const string IssuesPage = "https://github.com/K1r0h/SimGym/issues";
}
