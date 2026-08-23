namespace MovieAdvisor.McpServer.Client;

/// <summary>Mirrors the contracts of MovieAdvisor.RestApi (camelCase JSON).</summary>
public sealed record MovieDto(
    int Id,
    string Name,
    DateTime? ReleaseDate,
    bool IsNowPlaying,
    int? RuntimeInMinutes,
    string? Language,
    IReadOnlyList<string> Genres,
    string? DetailPageUrl,
    string? PosterUrl);

public sealed record NewMoviesResponse(
    long ChatId,
    string BatchId,
    bool Replayed,
    int Remaining,
    IReadOnlyList<MovieDto> Movies);

public sealed record ShownMovieDto(DateTimeOffset ShownUtc, MovieDto Movie);

public sealed record ShownMoviesResponse(long ChatId, IReadOnlyList<ShownMovieDto> Movies);

public sealed record ResetHistoryResponse(long ChatId, int Forgotten);
