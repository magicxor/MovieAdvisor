namespace MovieAdvisor.RestApi.Filtering;

public sealed class FilterOptions
{
    public const string SectionName = "Filter";

    public string[] ExcludedLanguages { get; set; } = [];

    public string[] ExcludedGenres { get; set; } = [];

    /// <summary>Substrings that disqualify a movie by its name (case-insensitive).</summary>
    public string[] ExcludedNameSubstrings { get; set; } = [];

    /// <summary>Skip special events (concerts, anniversary screenings, ...).</summary>
    public bool ExcludeEvents { get; set; } = true;

    /// <summary>
    /// Drops movies longer than this many minutes. A movie whose runtime the provider does not
    /// report is kept: an unknown runtime is not the same as a long one. Null disables the check.
    /// </summary>
    public int? MaxRuntimeMinutes { get; set; }
}
