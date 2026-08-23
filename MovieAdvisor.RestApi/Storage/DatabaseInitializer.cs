namespace MovieAdvisor.RestApi.Storage;

/// <summary>
/// Creates the schema on startup. Only the movie fields the API serves (plus the ones the
/// filter needs) are persisted; the provider model keeps the rest for callers working with a
/// freshly fetched catalogue.
/// </summary>
public sealed class DatabaseInitializer(SqliteConnectionFactory connectionFactory, ILogger<DatabaseInitializer> logger)
{
    private const string Schema = """
        PRAGMA journal_mode = WAL;

        CREATE TABLE IF NOT EXISTS movies (
            id               INTEGER PRIMARY KEY,
            name             TEXT    NOT NULL,
            release_date     TEXT    NULL,
            runtime_minutes  INTEGER NULL,
            language         TEXT    NULL,
            genres           TEXT    NOT NULL,
            detail_page_url  TEXT    NULL,
            poster_url       TEXT    NULL,
            is_now_playing   INTEGER NOT NULL,
            has_showtimes    INTEGER NOT NULL,
            is_event         INTEGER NOT NULL,
            is_coming_soon   INTEGER NOT NULL,
            first_seen_utc   TEXT    NOT NULL,
            last_seen_utc    TEXT    NOT NULL
        );

        -- Candidates are gated on has_showtimes alone, so the old index led with a column the
        -- query no longer looks at. CREATE INDEX IF NOT EXISTS would keep the stale definition
        -- under the same name, hence the rename plus the drop.
        DROP INDEX IF EXISTS ix_movies_in_theatres;

        CREATE INDEX IF NOT EXISTS ix_movies_on_sale
            ON movies (has_showtimes);

        CREATE TABLE IF NOT EXISTS chat_shown_movies (
            chat_id    INTEGER NOT NULL,
            movie_id   INTEGER NOT NULL,
            shown_utc  TEXT    NOT NULL,
            batch_id   TEXT    NOT NULL,
            PRIMARY KEY (chat_id, movie_id)
        );

        CREATE INDEX IF NOT EXISTS ix_chat_shown_movies_batch
            ON chat_shown_movies (chat_id, batch_id);

        CREATE TABLE IF NOT EXISTS chat_batches (
            chat_id      INTEGER NOT NULL,
            request_key TEXT    NOT NULL,
            batch_id     TEXT    NOT NULL,
            created_utc  TEXT    NOT NULL,
            PRIMARY KEY (chat_id, request_key)
        );

        CREATE TABLE IF NOT EXISTS meta (
            key   TEXT PRIMARY KEY,
            value TEXT NOT NULL
        );
        """;

    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        var directory = Path.GetDirectoryName(connectionFactory.DatabasePath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        await using var connection = await connectionFactory.OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = Schema;
        await command.ExecuteNonQueryAsync(cancellationToken);

        logger.LogInformation("Database ready at {Path}.", connectionFactory.DatabasePath);
    }
}
