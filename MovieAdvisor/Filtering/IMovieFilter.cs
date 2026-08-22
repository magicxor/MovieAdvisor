using MovieAdvisor.Models;

namespace MovieAdvisor.Filtering;

/// <summary>Decides whether a movie deserves a notification.</summary>
public interface IMovieFilter
{
    bool IsWorthWatching(Movie movie);
}
