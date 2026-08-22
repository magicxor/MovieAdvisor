namespace MovieAdvisor.RestApi.Storage;

public sealed class DatabaseOptions
{
    public const string SectionName = "Database";

    /// <summary>
    /// Path to the SQLite database file. A relative path resolves against the application
    /// directory; in Docker point this at the mounted volume, e.g. /data/movieadvisor.db.
    /// </summary>
    public string FilePath { get; set; } = "movieadvisor.db";

    /// <summary>
    /// How long (seconds) a statement may wait for a write lock held by another connection
    /// before failing with SQLITE_BUSY. The scheduled refresh and chat requests share the file.
    /// </summary>
    public int BusyTimeoutSeconds { get; set; } = 10;
}
