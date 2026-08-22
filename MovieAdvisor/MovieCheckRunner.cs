using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MovieAdvisor.Filtering;
using MovieAdvisor.Notifications;
using MovieAdvisor.Providers;
using MovieAdvisor.State;

namespace MovieAdvisor;

/// <summary>
/// One check cycle: fetch the catalogue, diff it against the stored state,
/// filter the newcomers and notify about the ones worth watching.
/// </summary>
public sealed class MovieCheckRunner(
    IMovieProvider movieProvider,
    IMovieFilter movieFilter,
    INotificationService notificationService,
    ISeenMoviesStore seenMoviesStore,
    IOptions<RunnerOptions> options,
    TimeProvider timeProvider,
    ILogger<MovieCheckRunner> logger)
{
    public async Task RunOnceAsync(CancellationToken cancellationToken = default)
    {
        var movies = await movieProvider.GetMoviesAsync(cancellationToken);
        var inTheatres = movies.Where(m => m is { IsNowPlaying: true, HasShowtimes: true }).ToList();
        logger.LogInformation("{InTheatres} of {Total} movies are currently in theatres.", inTheatres.Count, movies.Count);

        var state = await seenMoviesStore.LoadAsync(cancellationToken);
        var isFirstRun = state is null;
        state ??= new SeenMoviesState();

        var newMovies = inTheatres.Where(m => !state.Movies.ContainsKey(m.Id)).ToList();

        if (isFirstRun && !options.Value.NotifyOnFirstRun)
        {
            logger.LogInformation(
                "First run: seeding state with {Count} movies without notifying. " +
                "Set Runner:NotifyOnFirstRun=true to change this.", newMovies.Count);
        }
        else if (newMovies.Count == 0)
        {
            logger.LogInformation("No new movies in theatres.");
        }
        else
        {
            var worthWatching = newMovies.Where(movieFilter.IsWorthWatching).ToList();
            logger.LogInformation(
                "{New} new movie(s) in theatres, {Worth} passed the filter.", newMovies.Count, worthWatching.Count);

            if (worthWatching.Count > 0)
            {
                await notificationService.NotifyAsync(worthWatching, cancellationToken);
            }
        }

        // Filtered-out movies are recorded too, so they aren't re-evaluated every day.
        var now = timeProvider.GetUtcNow();
        foreach (var movie in newMovies)
        {
            state.Movies[movie.Id] = new SeenMovieRecord(movie.Name, movie.ReleaseDate, now);
        }

        var cutoff = now.AddDays(-options.Value.RetentionDays);
        foreach (var staleId in state.Movies.Where(kv => kv.Value.FirstSeenUtc < cutoff).Select(kv => kv.Key).ToList())
        {
            state.Movies.Remove(staleId);
        }

        await seenMoviesStore.SaveAsync(state, cancellationToken);
    }
}
