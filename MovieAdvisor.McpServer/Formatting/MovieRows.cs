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

    /// <summary>
    /// <c>now playing</c> or <c>presale</c>: a movie is offered as soon as its tickets are on
    /// sale, which can be weeks before it starts running.
    /// </summary>
    [Name("status")]
    public string Status { get; init; } = string.Empty;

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
        Status = movie.IsNowPlaying ? "now playing" : "presale",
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

    [Name("status")]
    public string Status { get; init; } = string.Empty;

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
            Status = movie.Status,
            RuntimeMinutes = movie.RuntimeMinutes,
            Language = movie.Language,
            Genres = movie.Genres,
        };
    }
}
