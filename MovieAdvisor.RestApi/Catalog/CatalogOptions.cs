namespace MovieAdvisor.RestApi.Catalog;

public sealed class CatalogOptions
{
    public const string SectionName = "Catalog";

    /// <summary>
    /// Cron expression (standard 5 fields) for the scheduled catalogue refresh, evaluated in
    /// <see cref="TimeZone"/>. Default: every day at 09:00.
    /// </summary>
    public string RefreshCron { get; set; } = "0 9 * * *";

    /// <summary>Time zone the cron expression is evaluated in (IANA or Windows id).</summary>
    public string TimeZone { get; set; } = "UTC";

    /// <summary>Refresh once on startup, so a freshly deployed container is usable right away.</summary>
    public bool RefreshOnStartup { get; set; } = true;

    /// <summary>Movies and chat history untouched for this many days are pruned after every refresh.</summary>
    public int RetentionDays { get; set; } = 365;

    /// <summary>How many movies a single request hands out when the caller does not say.</summary>
    public int DefaultLimit { get; set; } = 25;

    /// <summary>Upper bound for the caller-supplied limit.</summary>
    public int MaxLimit { get; set; } = 50;

    /// <summary>
    /// An identical repeated request from the same chat within this window returns the batch it
    /// got last time instead of claiming the next one. This covers a retried turn (the bot
    /// re-runs the whole prompt after a model quota error, so the tool call happens twice within
    /// seconds) without swallowing the movies of the first attempt. Keep it short: a user asking
    /// for more movies right away would otherwise see the same batch again. 0 disables replay.
    /// </summary>
    public int ReplayWindowSeconds { get; set; } = 60;

    /// <summary>Default number of days the shown-movies history looks back.</summary>
    public int DefaultHistoryDays { get; set; } = 30;

    /// <summary>Upper bound for the number of history entries returned.</summary>
    public int MaxHistoryLimit { get; set; } = 100;
}
