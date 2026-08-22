using System.Text.Json;
using System.Text.Json.Serialization;

namespace MovieAdvisor.RestApi.Models;

/// <summary>
/// A movie as returned by the provider. Mirrors every field of the Cineplex
/// theatrical API one-to-one; anything the API adds later lands in <see cref="ExtraFields"/>.
/// </summary>
public sealed record Movie
{
    public required int Id { get; init; }

    public required string Name { get; init; }

    public DateTime? ReleaseDate { get; init; }

    public int? RuntimeInMinutes { get; init; }

    public string? FilmUrl { get; init; }

    public string? SmallPosterImageUrl { get; init; }

    public string? MediumPosterImageUrl { get; init; }

    public string? LargePosterImageUrl { get; init; }

    /// <summary>
    /// The poster to use, largest first (Cineplex serves the same image at 768x1024, 320x470 and
    /// 130x193). The single source of truth for that preference: only one of the three URLs is
    /// persisted, so a movie read back from the database carries just that one and callers must
    /// not reach for a size-specific property themselves.
    /// </summary>
    [JsonIgnore]
    public string? PosterUrl => LargePosterImageUrl ?? MediumPosterImageUrl ?? SmallPosterImageUrl;

    public string? BrightcoveVideoId { get; init; }

    public string? Language { get; init; }

    public string? SubtitleLanguage { get; init; }

    public string? MarketLanguageCode { get; init; }

    public IReadOnlyList<string> Genres { get; init; } = [];

    public string? Distributor { get; init; }

    public string? DetailPageUrl { get; init; }

    public bool HasPosterImage { get; init; }

    public bool IsNowPlaying { get; init; }

    public bool IsRelevant { get; init; }

    public bool IsComingSoon { get; init; }

    public bool HasShowtimes { get; init; }

    public bool IsEvent { get; init; }

    public bool IsEarlyAccess { get; init; }

    /// <summary>Fields present in the API response but not (yet) mapped to a property.</summary>
    [JsonExtensionData]
    public Dictionary<string, JsonElement>? ExtraFields { get; init; }
}
