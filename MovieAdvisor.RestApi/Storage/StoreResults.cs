using MovieAdvisor.RestApi.Models;

namespace MovieAdvisor.RestApi.Storage;

/// <summary>Outcome of writing a freshly fetched catalogue to the database.</summary>
public sealed record CatalogWriteResult(int Fetched, int Added, int Updated);

/// <summary>
/// A batch of movies claimed for a chat. Replayed is true when the batch was not claimed now
/// but returned again from a recent identical request (see CatalogOptions.ReplayWindowSeconds).
/// </summary>
public sealed record NewMoviesBatch(string BatchId, bool Replayed, IReadOnlyList<Movie> Movies, int Remaining);

/// <summary>A movie already shown to a chat, with the moment it was shown.</summary>
public sealed record ShownMovie(Movie Movie, DateTimeOffset ShownUtc);

public sealed record CatalogStatus(int MovieCount, int InTheatresCount, DateTimeOffset? LastRefreshUtc);
