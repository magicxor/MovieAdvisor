using System.Globalization;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using MovieAdvisor.RestApi.Models;

namespace MovieAdvisor.RestApi.Storage;

/// <summary>
/// SQLite-backed <see cref="IMovieStore"/>. Claiming a batch of new movies for a chat runs in
/// a single write transaction, so the same movie can never be handed to a chat twice even if
/// two requests arrive at once.
/// </summary>
public sealed class SqliteMovieStore(SqliteConnectionFactory connectionFactory, ILogger<SqliteMovieStore> logger) : IMovieStore
{
    private const string LastRefreshKey = "last_refresh_utc";
    private const int BatchRetentionDays = 1;

    private const string MovieColumns =
        "m.id, m.name, m.release_date, m.runtime_minutes, m.language, m.genres, " +
        "m.detail_page_url, m.poster_url, m.is_now_playing, m.has_showtimes, m.is_event, m.is_coming_soon";

    // Already released first (newest first), then what is still to come (soonest first).
    // The candidate set includes movies whose tickets are on sale months ahead, so a plain
    // release_date DESC would rank a 2027 opera encore above everything playing this week.
    // Movies without a release date go last. Requires @today (see BindToday).
    private const string MovieOrder =
        "(m.release_date IS NULL), " +
        "substr(m.release_date, 1, 10) > @today, " +
        "CASE WHEN substr(m.release_date, 1, 10) > @today THEN m.release_date END, " +
        "m.release_date DESC, m.name";

    public async Task<CatalogWriteResult> UpsertCatalogAsync(
        IReadOnlyList<Movie> movies,
        DateTimeOffset now,
        CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        var existingIds = new HashSet<int>();
        await using (var select = connection.CreateCommand())
        {
            select.CommandText = "SELECT id FROM movies;";
            await using var reader = await select.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                existingIds.Add(reader.GetInt32(0));
            }
        }

        await using (var upsert = connection.CreateCommand())
        {
            upsert.CommandText = """
                INSERT INTO movies (id, name, release_date, runtime_minutes, language, genres,
                                    detail_page_url, poster_url, is_now_playing, has_showtimes,
                                    is_event, is_coming_soon, first_seen_utc, last_seen_utc)
                VALUES (@id, @name, @releaseDate, @runtime, @language, @genres,
                        @detailPageUrl, @posterUrl, @isNowPlaying, @hasShowtimes,
                        @isEvent, @isComingSoon, @now, @now)
                ON CONFLICT(id) DO UPDATE SET
                    name = excluded.name,
                    release_date = excluded.release_date,
                    runtime_minutes = excluded.runtime_minutes,
                    language = excluded.language,
                    genres = excluded.genres,
                    detail_page_url = excluded.detail_page_url,
                    poster_url = excluded.poster_url,
                    is_now_playing = excluded.is_now_playing,
                    has_showtimes = excluded.has_showtimes,
                    is_event = excluded.is_event,
                    is_coming_soon = excluded.is_coming_soon,
                    last_seen_utc = excluded.last_seen_utc;
                """;

            upsert.Parameters.Add("@id", SqliteType.Integer);
            upsert.Parameters.Add("@name", SqliteType.Text);
            upsert.Parameters.Add("@releaseDate", SqliteType.Text);
            upsert.Parameters.Add("@runtime", SqliteType.Integer);
            upsert.Parameters.Add("@language", SqliteType.Text);
            upsert.Parameters.Add("@genres", SqliteType.Text);
            upsert.Parameters.Add("@detailPageUrl", SqliteType.Text);
            upsert.Parameters.Add("@posterUrl", SqliteType.Text);
            upsert.Parameters.Add("@isNowPlaying", SqliteType.Integer);
            upsert.Parameters.Add("@hasShowtimes", SqliteType.Integer);
            upsert.Parameters.Add("@isEvent", SqliteType.Integer);
            upsert.Parameters.Add("@isComingSoon", SqliteType.Integer);
            upsert.Parameters.AddWithValue("@now", FormatTimestamp(now));

            foreach (var movie in movies)
            {
                upsert.Parameters["@id"].Value = movie.Id;
                upsert.Parameters["@name"].Value = movie.Name;
                upsert.Parameters["@releaseDate"].Value = ToDbValue(movie.ReleaseDate?.ToString("O", CultureInfo.InvariantCulture));
                upsert.Parameters["@runtime"].Value = ToDbValue(movie.RuntimeInMinutes);
                upsert.Parameters["@language"].Value = ToDbValue(movie.Language);
                upsert.Parameters["@genres"].Value = JsonSerializer.Serialize(movie.Genres);
                upsert.Parameters["@detailPageUrl"].Value = ToDbValue(movie.DetailPageUrl ?? movie.FilmUrl);
                upsert.Parameters["@posterUrl"].Value = ToDbValue(movie.PosterUrl);
                upsert.Parameters["@isNowPlaying"].Value = movie.IsNowPlaying;
                upsert.Parameters["@hasShowtimes"].Value = movie.HasShowtimes;
                upsert.Parameters["@isEvent"].Value = movie.IsEvent;
                upsert.Parameters["@isComingSoon"].Value = movie.IsComingSoon;
                await upsert.ExecuteNonQueryAsync(cancellationToken);
            }
        }

        await SetMetaAsync(connection, LastRefreshKey, FormatTimestamp(now), cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        var added = movies.Count(movie => !existingIds.Contains(movie.Id));
        return new CatalogWriteResult(movies.Count, added, movies.Count - added);
    }

    public async Task<NewMoviesBatch> ClaimNewMoviesAsync(
        long chatId,
        int limit,
        Func<Movie, bool>? isWorthWatching,
        string requestKey,
        TimeSpan replayWindow,
        DateTimeOffset now,
        CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        var candidates = await ReadUnshownOnSaleAsync(connection, chatId, now, cancellationToken);
        var eligible = isWorthWatching is null
            ? candidates
            : candidates.Where(isWorthWatching).ToList();

        if (replayWindow > TimeSpan.Zero)
        {
            var replayedBatchId = await FindRecentBatchAsync(
                connection, chatId, requestKey, now - replayWindow, cancellationToken);
            if (replayedBatchId is not null)
            {
                var replayedMovies = await ReadBatchMoviesAsync(connection, chatId, replayedBatchId, now, cancellationToken);
                logger.LogInformation(
                    "Replaying batch {BatchId} with {Count} movie(s) for chat {ChatId}: identical request within {Window}.",
                    replayedBatchId,
                    replayedMovies.Count,
                    chatId,
                    replayWindow);
                return new NewMoviesBatch(replayedBatchId, true, replayedMovies, eligible.Count);
            }
        }

        var claimed = eligible.Take(limit).ToList();
        var batchId = Guid.NewGuid().ToString("N");

        // An empty batch is not worth remembering: replaying it could only hide movies that a
        // catalogue refresh added in the meantime.
        if (claimed.Count > 0)
        {
            await using (var insert = connection.CreateCommand())
            {
                insert.CommandText = """
                    INSERT INTO chat_shown_movies (chat_id, movie_id, shown_utc, batch_id)
                    VALUES (@chatId, @movieId, @now, @batchId)
                    ON CONFLICT(chat_id, movie_id) DO NOTHING;
                    """;
                insert.Parameters.AddWithValue("@chatId", chatId);
                insert.Parameters.Add("@movieId", SqliteType.Integer);
                insert.Parameters.AddWithValue("@now", FormatTimestamp(now));
                insert.Parameters.AddWithValue("@batchId", batchId);

                foreach (var movie in claimed)
                {
                    insert.Parameters["@movieId"].Value = movie.Id;
                    await insert.ExecuteNonQueryAsync(cancellationToken);
                }
            }

            await using var batch = connection.CreateCommand();
            batch.CommandText = """
                INSERT INTO chat_batches (chat_id, request_key, batch_id, created_utc)
                VALUES (@chatId, @requestKey, @batchId, @now)
                ON CONFLICT(chat_id, request_key) DO UPDATE SET
                    batch_id = excluded.batch_id,
                    created_utc = excluded.created_utc;
                """;
            batch.Parameters.AddWithValue("@chatId", chatId);
            batch.Parameters.AddWithValue("@requestKey", requestKey);
            batch.Parameters.AddWithValue("@batchId", batchId);
            batch.Parameters.AddWithValue("@now", FormatTimestamp(now));
            await batch.ExecuteNonQueryAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);

        logger.LogInformation(
            "Claimed {Claimed} of {Eligible} eligible movie(s) for chat {ChatId} as batch {BatchId}.",
            claimed.Count,
            eligible.Count,
            chatId,
            batchId);

        return new NewMoviesBatch(batchId, false, claimed, eligible.Count - claimed.Count);
    }

    public async Task<IReadOnlyList<ShownMovie>> GetShownMoviesAsync(
        long chatId,
        int days,
        int limit,
        DateTimeOffset now,
        CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = $"""
            SELECT {MovieColumns}, s.shown_utc
            FROM chat_shown_movies s
            JOIN movies m ON m.id = s.movie_id
            WHERE s.chat_id = @chatId AND s.shown_utc >= @cutoff
            ORDER BY s.shown_utc DESC
            LIMIT @limit;
            """;
        command.Parameters.AddWithValue("@chatId", chatId);
        command.Parameters.AddWithValue("@cutoff", FormatTimestamp(now.AddDays(-days)));
        command.Parameters.AddWithValue("@limit", limit);

        var result = new List<ShownMovie>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            result.Add(new ShownMovie(ReadMovie(reader), ParseTimestamp(reader.GetString(12))));
        }

        return result;
    }

    public async Task<int> ResetShownMoviesAsync(long chatId, CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        int deleted;
        await using (var command = connection.CreateCommand())
        {
            command.CommandText = "DELETE FROM chat_shown_movies WHERE chat_id = @chatId;";
            command.Parameters.AddWithValue("@chatId", chatId);
            deleted = await command.ExecuteNonQueryAsync(cancellationToken);
        }

        // Batches must go too, or the next identical request would replay a batch whose movies
        // are no longer marked as shown.
        await using (var command = connection.CreateCommand())
        {
            command.CommandText = "DELETE FROM chat_batches WHERE chat_id = @chatId;";
            command.Parameters.AddWithValue("@chatId", chatId);
            await command.ExecuteNonQueryAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
        logger.LogInformation("Forgot {Count} shown movie(s) for chat {ChatId}.", deleted, chatId);
        return deleted;
    }

    public async Task<int> PruneAsync(DateTimeOffset cutoff, DateTimeOffset now, CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        var deleted = 0;
        deleted += await ExecuteAsync(
            connection,
            "DELETE FROM movies WHERE last_seen_utc < @cutoff;",
            ("@cutoff", FormatTimestamp(cutoff)),
            cancellationToken);
        deleted += await ExecuteAsync(
            connection,
            "DELETE FROM chat_shown_movies WHERE shown_utc < @cutoff;",
            ("@cutoff", FormatTimestamp(cutoff)),
            cancellationToken);
        deleted += await ExecuteAsync(
            connection,
            "DELETE FROM chat_batches WHERE created_utc < @cutoff;",
            ("@cutoff", FormatTimestamp(now.AddDays(-BatchRetentionDays))),
            cancellationToken);

        await transaction.CommitAsync(cancellationToken);
        return deleted;
    }

    public async Task<CatalogStatus> GetStatusAsync(CancellationToken cancellationToken = default)
    {
        await using var connection = await connectionFactory.OpenAsync(cancellationToken);

        int movieCount;
        int onSaleCount;
        await using (var command = connection.CreateCommand())
        {
            command.CommandText = """
                SELECT COUNT(*),
                       COALESCE(SUM(CASE WHEN has_showtimes = 1 THEN 1 ELSE 0 END), 0)
                FROM movies;
                """;
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            await reader.ReadAsync(cancellationToken);
            movieCount = reader.GetInt32(0);
            onSaleCount = reader.GetInt32(1);
        }

        await using (var command = connection.CreateCommand())
        {
            command.CommandText = "SELECT value FROM meta WHERE key = @key;";
            command.Parameters.AddWithValue("@key", LastRefreshKey);
            var value = await command.ExecuteScalarAsync(cancellationToken) as string;
            return new CatalogStatus(movieCount, onSaleCount, value is null ? null : ParseTimestamp(value));
        }
    }

    /// <summary>
    /// The candidates for a chat: everything whose tickets are on sale that the chat has not
    /// been shown yet. <c>is_now_playing</c> is deliberately not part of the gate — a movie is
    /// worth offering as soon as its showtimes are bookable, before its run starts.
    /// </summary>
    private static async Task<List<Movie>> ReadUnshownOnSaleAsync(
        SqliteConnection connection,
        long chatId,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = $"""
            SELECT {MovieColumns}
            FROM movies m
            WHERE m.has_showtimes = 1
              AND NOT EXISTS (
                  SELECT 1 FROM chat_shown_movies s
                  WHERE s.chat_id = @chatId AND s.movie_id = m.id)
            ORDER BY {MovieOrder};
            """;
        command.Parameters.AddWithValue("@chatId", chatId);
        BindToday(command, now);
        return await ReadMoviesAsync(command, cancellationToken);
    }

    private static async Task<string?> FindRecentBatchAsync(
        SqliteConnection connection,
        long chatId,
        string requestKey,
        DateTimeOffset minCreated,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT batch_id FROM chat_batches
            WHERE chat_id = @chatId AND request_key = @requestKey AND created_utc >= @minCreated;
            """;
        command.Parameters.AddWithValue("@chatId", chatId);
        command.Parameters.AddWithValue("@requestKey", requestKey);
        command.Parameters.AddWithValue("@minCreated", FormatTimestamp(minCreated));
        return await command.ExecuteScalarAsync(cancellationToken) as string;
    }

    private static async Task<List<Movie>> ReadBatchMoviesAsync(
        SqliteConnection connection,
        long chatId,
        string batchId,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = $"""
            SELECT {MovieColumns}
            FROM chat_shown_movies s
            JOIN movies m ON m.id = s.movie_id
            WHERE s.chat_id = @chatId AND s.batch_id = @batchId
            ORDER BY {MovieOrder};
            """;
        command.Parameters.AddWithValue("@chatId", chatId);
        command.Parameters.AddWithValue("@batchId", batchId);
        BindToday(command, now);
        return await ReadMoviesAsync(command, cancellationToken);
    }

    private static async Task<List<Movie>> ReadMoviesAsync(SqliteCommand command, CancellationToken cancellationToken)
    {
        var movies = new List<Movie>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            movies.Add(ReadMovie(reader));
        }

        return movies;
    }

    private static async Task SetMetaAsync(
        SqliteConnection connection,
        string key,
        string value,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO meta (key, value) VALUES (@key, @value)
            ON CONFLICT(key) DO UPDATE SET value = excluded.value;
            """;
        command.Parameters.AddWithValue("@key", key);
        command.Parameters.AddWithValue("@value", value);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private static async Task<int> ExecuteAsync(
        SqliteConnection connection,
        string sql,
        (string Name, object Value) parameter,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        command.Parameters.AddWithValue(parameter.Name, parameter.Value);
        return await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private static Movie ReadMovie(SqliteDataReader reader) => new()
    {
        Id = reader.GetInt32(0),
        Name = reader.GetString(1),
        ReleaseDate = reader.IsDBNull(2)
            ? null
            : DateTime.Parse(reader.GetString(2), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind),
        RuntimeInMinutes = reader.IsDBNull(3) ? null : reader.GetInt32(3),
        Language = reader.IsDBNull(4) ? null : reader.GetString(4),
        Genres = JsonSerializer.Deserialize<string[]>(reader.GetString(5)) ?? [],
        DetailPageUrl = reader.IsDBNull(6) ? null : reader.GetString(6),
        LargePosterImageUrl = reader.IsDBNull(7) ? null : reader.GetString(7),
        IsNowPlaying = reader.GetBoolean(8),
        HasShowtimes = reader.GetBoolean(9),
        IsEvent = reader.GetBoolean(10),
        IsComingSoon = reader.GetBoolean(11),
    };

    private static object ToDbValue(object? value) => value ?? DBNull.Value;

    /// <summary>
    /// Binds the date <see cref="MovieOrder"/> splits released from upcoming movies on. Release
    /// dates are stored as round-trip timestamps, so both sides are compared as yyyy-MM-dd text.
    /// </summary>
    private static void BindToday(SqliteCommand command, DateTimeOffset now) =>
        command.Parameters.AddWithValue(
            "@today",
            now.ToUniversalTime().ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));

    private static string FormatTimestamp(DateTimeOffset value) =>
        value.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture);

    private static DateTimeOffset ParseTimestamp(string value) =>
        DateTimeOffset.Parse(value, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind);
}
