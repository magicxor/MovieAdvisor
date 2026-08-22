using Microsoft.Extensions.Options;
using MovieAdvisor.RestApi.Providers;
using MovieAdvisor.RestApi.Storage;

namespace MovieAdvisor.RestApi.Catalog;

/// <summary>
/// One refresh cycle: fetch the catalogue from the provider, write it to the database and
/// prune what has not been seen for a while. This replaces the standalone run of the original
/// console tool; the per-chat diff moved to <see cref="IMovieStore.ClaimNewMoviesAsync"/>,
/// which is what the bot actually asks for.
/// </summary>
public sealed class CatalogRefreshService(
    IMovieProvider movieProvider,
    IMovieStore store,
    IOptions<CatalogOptions> options,
    TimeProvider timeProvider,
    ILogger<CatalogRefreshService> logger)
{
    // The scheduled refresh and a manual one must not run at the same time.
    private readonly SemaphoreSlim _gate = new(1, 1);

    public async Task<CatalogRefreshResult> RefreshAsync(CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            var startedAt = timeProvider.GetTimestamp();

            var movies = await movieProvider.GetMoviesAsync(cancellationToken);
            var inTheatres = movies.Count(movie => movie is { IsNowPlaying: true, HasShowtimes: true });

            var now = timeProvider.GetUtcNow();
            var written = await store.UpsertCatalogAsync(movies, now, cancellationToken);
            var pruned = await store.PruneAsync(now.AddDays(-options.Value.RetentionDays), now, cancellationToken);

            var result = new CatalogRefreshResult(
                written.Fetched,
                inTheatres,
                written.Added,
                written.Updated,
                pruned,
                timeProvider.GetElapsedTime(startedAt));

            logger.LogInformation(
                "Catalogue refreshed in {Duration}: {Fetched} movie(s) fetched, {InTheatres} in theatres, "
                + "{Added} new, {Updated} updated, {Pruned} row(s) pruned.",
                result.Duration,
                result.Fetched,
                result.InTheatres,
                result.Added,
                result.Updated,
                result.Pruned);

            return result;
        }
        finally
        {
            _gate.Release();
        }
    }
}
