namespace MovieAdvisor.RestApi.Providers.Cineplex;

public sealed class CineplexOptions
{
    public const string SectionName = "Cineplex";

    public string BaseUrl { get; set; } = "https://apis.cineplex.com/prod/cpx/theatrical/api/v1/";

    /// <summary>The website whose JS bundle carries the current subscription key.</summary>
    public string WebsiteUrl { get; set; } = "https://www.cineplex.com/";

    /// <summary>
    /// Seed value for the public Ocp-Apim-Subscription-Key embedded in cineplex.com's
    /// frontend bundle. When it stops working, the current key is scraped from the
    /// bundle automatically and cached in <see cref="KeyCacheFilePath"/>.
    /// </summary>
    public string SubscriptionKey { get; set; } = "";

    /// <summary>Where the last known good scraped key is cached between runs.</summary>
    public string KeyCacheFilePath { get; set; } = "cineplex-key.json";

    public string Language { get; set; } = "en";

    public int PageSize { get; set; } = 100;
}
