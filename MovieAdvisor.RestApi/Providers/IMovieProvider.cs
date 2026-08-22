using MovieAdvisor.RestApi.Models;

namespace MovieAdvisor.RestApi.Providers;

/// <summary>Fetches the current movie catalogue from a data source.</summary>
public interface IMovieProvider
{
    /// <summary>Returns the full catalogue (now playing, coming soon, events, ...).</summary>
    Task<IReadOnlyList<Movie>> GetMoviesAsync(CancellationToken cancellationToken = default);
}
