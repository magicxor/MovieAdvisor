using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MovieAdvisor.RestApi.Models;

namespace MovieAdvisor.RestApi.Providers.Cineplex;

/// <summary>
/// Pulls the movie catalogue from Cineplex's (unofficial) theatrical API,
/// paging through it with skip/take until <c>totalCount</c> is reached.
/// On 401/403 the subscription key is re-scraped from the website once and the page retried.
/// </summary>
public sealed class CineplexMovieProvider(
    HttpClient httpClient,
    ICineplexApiKeyProvider keyProvider,
    IOptions<CineplexOptions> options,
    ILogger<CineplexMovieProvider> logger) : IMovieProvider
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<IReadOnlyList<Movie>> GetMoviesAsync(CancellationToken cancellationToken = default)
    {
        var o = options.Value;
        var key = await keyProvider.GetKeyAsync(cancellationToken);
        var keyRefreshed = false;
        var movies = new List<Movie>();
        var totalCount = int.MaxValue;

        while (movies.Count < totalCount)
        {
            var url = $"movies?language={Uri.EscapeDataString(o.Language)}&skip={movies.Count}&take={o.PageSize}";
            using var response = await SendAsync(url, key, cancellationToken);

            if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
            {
                if (keyRefreshed)
                {
                    throw new InvalidOperationException(
                        $"Cineplex API still returns {(int)response.StatusCode} with a freshly scraped subscription key — " +
                        "the API may have gained additional protection beyond the key.");
                }

                logger.LogWarning(
                    "Cineplex API returned {Status} — refreshing the subscription key from the website bundle.",
                    (int)response.StatusCode);

                var newKey = await keyProvider.RefreshKeyAsync(cancellationToken);
                if (newKey == key)
                {
                    throw new InvalidOperationException(
                        "The website bundle contains the same subscription key that was just rejected — " +
                        "the 401 is not caused by key rotation.");
                }

                key = newKey;
                keyRefreshed = true;
                continue; // retry the same page with the new key
            }

            response.EnsureSuccessStatusCode();

            var page = await response.Content.ReadFromJsonAsync<CineplexMoviesPage>(JsonOptions, cancellationToken)
                       ?? throw new InvalidOperationException("Cineplex API returned an empty response body.");

            if (page.Items.Count == 0)
            {
                break;
            }

            movies.AddRange(page.Items);
            totalCount = page.TotalCount;
        }

        logger.LogInformation("Fetched {Count} movies from Cineplex.", movies.Count);
        return movies;
    }

    private async Task<HttpResponseMessage> SendAsync(string url, string key, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.Add("Ocp-Apim-Subscription-Key", key);
        return await httpClient.SendAsync(request, cancellationToken);
    }

    private sealed record CineplexMoviesPage(List<Movie> Items, int TotalCount);
}
