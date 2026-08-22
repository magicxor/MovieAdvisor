namespace MovieAdvisor.RestApi.Providers.Cineplex;

/// <summary>Supplies the Ocp-Apim-Subscription-Key for the Cineplex API.</summary>
public interface ICineplexApiKeyProvider
{
    /// <summary>Returns the best key currently known: cached from a previous scrape, or the configured seed.</summary>
    Task<string> GetKeyAsync(CancellationToken cancellationToken = default);

    /// <summary>Scrapes the current key from cineplex.com's JS bundle and persists it for future runs.</summary>
    Task<string> RefreshKeyAsync(CancellationToken cancellationToken = default);
}
