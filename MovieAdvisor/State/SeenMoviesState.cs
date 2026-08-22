namespace MovieAdvisor.State;

/// <summary>Movies the tool has already seen in theatres (and therefore reported or skipped).</summary>
public sealed class SeenMoviesState
{
    public Dictionary<int, SeenMovieRecord> Movies { get; init; } = [];
}

public sealed record SeenMovieRecord(string Name, DateTime? ReleaseDate, DateTimeOffset FirstSeenUtc);
