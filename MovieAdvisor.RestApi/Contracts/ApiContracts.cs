using MovieAdvisor.RestApi.Models;
using MovieAdvisor.RestApi.Storage;

namespace MovieAdvisor.RestApi.Contracts;

/// <summary>
/// What the API exposes about a movie. Deliberately smaller than the provider model: the bot
/// only needs enough to describe a movie in a chat message. <see cref="IsNowPlaying"/> is part of
/// that minimum: a movie is offered as soon as its tickets are on sale, so the chat has to be
/// able to tell a running film from one that can only be booked ahead.
/// </summary>
public sealed record MovieDto(
    int Id,
    string Name,
    DateTime? ReleaseDate,
    bool IsNowPlaying,
    int? RuntimeInMinutes,
    string? Language,
    IReadOnlyList<string> Genres,
    string? DetailPageUrl,
    string? PosterUrl)
{
    public static MovieDto From(Movie movie) => new(
        movie.Id,
        movie.Name,
        movie.ReleaseDate,
        movie.IsNowPlaying,
        movie.RuntimeInMinutes,
        movie.Language,
        movie.Genres,
        movie.DetailPageUrl,
        movie.PosterUrl);
}

/// <summary>
/// Movies claimed for a chat. Remaining says how many further unshown movies are waiting, so
/// the caller can offer more; Replayed marks a batch that was returned again because the same
/// request arrived twice within the replay window.
/// </summary>
public sealed record NewMoviesResponse(
    long ChatId,
    string BatchId,
    bool Replayed,
    int Remaining,
    IReadOnlyList<MovieDto> Movies);

public sealed record ShownMovieDto(DateTimeOffset ShownUtc, MovieDto Movie)
{
    public static ShownMovieDto From(ShownMovie shown) => new(shown.ShownUtc, MovieDto.From(shown.Movie));
}

public sealed record ShownMoviesResponse(long ChatId, IReadOnlyList<ShownMovieDto> Movies);

public sealed record ResetHistoryResponse(long ChatId, int Forgotten);

public sealed record CatalogRefreshResponse(
    int Fetched,
    int OnSale,
    int Added,
    int Updated,
    int Pruned,
    double DurationSeconds);

public sealed record CatalogStatusResponse(
    int MovieCount,
    int OnSaleCount,
    DateTimeOffset? LastRefreshUtc,
    double? HoursSinceLastRefresh);
