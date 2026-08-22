using MovieAdvisor.RestApi.Models;

namespace MovieAdvisor.RestApi.Storage;

/// <summary>
/// Persists the movie catalogue and, per Telegram chat, which movies have already been handed
/// out. The catalogue is shared; the "already shown" history is scoped to a chat id.
/// </summary>
public interface IMovieStore
{
    /// <summary>Inserts or updates every movie of a freshly fetched catalogue.</summary>
    Task<CatalogWriteResult> UpsertCatalogAsync(
        IReadOnlyList<Movie> movies,
        DateTimeOffset now,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Claims the movies a chat has not been shown yet: everything whose tickets are on sale
    /// (in theatres or bookable ahead of its run), optionally passing isWorthWatching, marked as
    /// shown in the same transaction so two concurrent requests can never hand out the same
    /// movie twice.
    /// </summary>
    Task<NewMoviesBatch> ClaimNewMoviesAsync(
        long chatId,
        int limit,
        Func<Movie, bool>? isWorthWatching,
        string requestKey,
        TimeSpan replayWindow,
        DateTimeOffset now,
        CancellationToken cancellationToken = default);

    /// <summary>Movies already shown to a chat, most recent first.</summary>
    Task<IReadOnlyList<ShownMovie>> GetShownMoviesAsync(
        long chatId,
        int days,
        int limit,
        DateTimeOffset now,
        CancellationToken cancellationToken = default);

    /// <summary>Forgets a chat history, so the next request starts from the whole catalogue again.</summary>
    Task<int> ResetShownMoviesAsync(long chatId, CancellationToken cancellationToken = default);

    /// <summary>Drops movies and history untouched since the cutoff.</summary>
    Task<int> PruneAsync(DateTimeOffset cutoff, DateTimeOffset now, CancellationToken cancellationToken = default);

    Task<CatalogStatus> GetStatusAsync(CancellationToken cancellationToken = default);
}
