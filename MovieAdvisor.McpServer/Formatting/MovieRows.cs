using System.Globalization;
using CsvHelper.Configuration.Attributes;
using MovieAdvisor.McpServer.Client;

namespace MovieAdvisor.McpServer.Formatting;

/// <summary>One movie as a table row. Column order is the header order.</summary>
internal sealed class MovieRow
{
    [Name("name")]
    public string Name { get; init; } = string.Empty;

    [Name("releaseDate")]
    public string? ReleaseDate { get; init; }

    [Name("runtimeMinutes")]
    public int? RuntimeMinutes { get; init; }

    [Name("language")]
    public string? Language { get; init; }

    /// <summary>Genre names, comma-separated — a plain list inside one cell, not a nested field.</summary>
    [Name("genres")]
    public string Genres { get; init; } = string.Empty;

    public static MovieRow From(MovieDto movie) => new()
    {
        Name = movie.Name,
        ReleaseDate = movie.ReleaseDate?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        RuntimeMinutes = movie.RuntimeInMinutes,
        Language = movie.Language,
        Genres = string.Join(", ", movie.Genres),
    };
}

/// <summary>A movie that was already shown, with the moment it was shown as the first column.</summary>
internal sealed class ShownMovieRow
{
    [Name("shownUtc")]
    public string ShownUtc { get; init; } = string.Empty;

    [Name("name")]
    public string Name { get; init; } = string.Empty;

    [Name("releaseDate")]
    public string? ReleaseDate { get; init; }

    [Name("runtimeMinutes")]
    public int? RuntimeMinutes { get; init; }

    [Name("language")]
    public string? Language { get; init; }

    [Name("genres")]
    public string Genres { get; init; } = string.Empty;

    public static ShownMovieRow From(ShownMovieDto shown)
    {
        var movie = MovieRow.From(shown.Movie);
        return new ShownMovieRow
        {
            ShownUtc = shown.ShownUtc.ToString("u", CultureInfo.InvariantCulture),
            Name = movie.Name,
            ReleaseDate = movie.ReleaseDate,
            RuntimeMinutes = movie.RuntimeMinutes,
            Language = movie.Language,
            Genres = movie.Genres,
        };
    }
}
