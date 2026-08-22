using MovieAdvisor.Models;

namespace MovieAdvisor.Notifications;

/// <summary>Delivers a "new movies in theatres" notification.</summary>
public interface INotificationService
{
    Task NotifyAsync(IReadOnlyList<Movie> newMovies, CancellationToken cancellationToken = default);
}
