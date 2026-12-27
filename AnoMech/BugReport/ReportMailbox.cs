namespace AnoMech.BugReport;

// Where the bug report form sends to, https only, e.g. "https://reports.example.com". While it is empty
// the form has no Send and points to GitHub and the log folder instead.
public static class ReportMailbox
{
    public const string Address = "";
    public const string IssuesPage = "https://github.com/K1r0h/SimGym/issues";
}
