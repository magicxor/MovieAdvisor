using MovieAdvisor.RestApi.Models;

namespace MovieAdvisor.RestApi.Filtering;

/// <summary>Decides whether a movie deserves a notification.</summary>
public interface IMovieFilter
{
    bool IsWorthWatching(Movie movie);
}
