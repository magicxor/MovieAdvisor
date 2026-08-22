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
}
