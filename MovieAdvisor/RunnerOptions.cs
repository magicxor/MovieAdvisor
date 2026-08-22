namespace MovieAdvisor;

public sealed class RunnerOptions
{
    public const string SectionName = "Runner";

    /// <summary>
    /// When no state file exists yet, the whole current catalogue is "new".
    /// By default the first run only seeds the state file; set to true to get
    /// notified about everything currently in theatres instead.
    /// </summary>
    public bool NotifyOnFirstRun { get; set; }

    /// <summary>Seen-movie records older than this are pruned to keep the state file small.</summary>
    public int RetentionDays { get; set; } = 365;
}
