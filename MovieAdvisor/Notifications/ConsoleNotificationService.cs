using System.Text;
using MovieAdvisor.Models;

namespace MovieAdvisor.Notifications;

/// <summary>
/// Writes notifications to stdout. Logs go to stderr (see Program.cs),
/// so stdout carries nothing but the notifications themselves —
/// convenient for piping from cron.
/// </summary>
public sealed class ConsoleNotificationService : INotificationService
{
    public async Task NotifyAsync(IReadOnlyList<Movie> newMovies, CancellationToken cancellationToken = default)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"New in theatres ({newMovies.Count}):");
        sb.AppendLine();

        foreach (var movie in newMovies)
        {
            sb.AppendLine($"  {movie.Name}");
            sb.AppendLine($"    Released: {movie.ReleaseDate:yyyy-MM-dd}   Runtime: {FormatRuntime(movie.RuntimeInMinutes)}");
            sb.AppendLine($"    Genres:   {(movie.Genres.Count > 0 ? string.Join(", ", movie.Genres) : "-")}   Language: {movie.Language ?? "-"}");
            sb.AppendLine($"    {movie.DetailPageUrl}");
            sb.AppendLine();
        }

        await Console.Out.WriteAsync(sb.ToString());
    }

    private static string FormatRuntime(int? minutes) =>
        minutes is > 0 ? $"{minutes / 60}h {minutes % 60:00}m" : "-";
}
