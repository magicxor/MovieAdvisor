using Microsoft.Extensions.Options;
using MovieAdvisor.RestApi.Models;

namespace MovieAdvisor.RestApi.Filtering;

/// <summary>
/// Filters by fields available from the provider, driven by configuration.
/// Swap or extend this once IMDB/Rotten Tomatoes data is merged in
/// (e.g. add a rating threshold on the enriched model).
/// </summary>
public sealed class ConfigurableMovieFilter : IMovieFilter
{
    private readonly FilterOptions _options;
    private readonly HashSet<string> _excludedLanguages;
    private readonly HashSet<string> _excludedGenres;

    public ConfigurableMovieFilter(IOptions<FilterOptions> options)
    {
        _options = options.Value;
        _excludedLanguages = new HashSet<string>(_options.ExcludedLanguages, StringComparer.OrdinalIgnoreCase);
        _excludedGenres = new HashSet<string>(_options.ExcludedGenres, StringComparer.OrdinalIgnoreCase);
    }

    public bool IsWorthWatching(Movie movie)
    {
        // A null runtime never trips the cap: the lifted > operator is false for it.
        if (_options.ExcludeEvents && movie.IsEvent
            || _options.MaxRuntimeMinutes is { } maxRuntime && movie.RuntimeInMinutes > maxRuntime
            || movie.Language is not null && _excludedLanguages.Contains(movie.Language)
            || movie.Genres.Any(_excludedGenres.Contains)
            || _options.ExcludedNameSubstrings.Any(s => movie.Name.Contains(s, StringComparison.OrdinalIgnoreCase)))
        {
            return false;
        }

        return true;
    }
}
