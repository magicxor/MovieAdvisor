using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace MovieAdvisor.RestApi.Providers.Cineplex;

/// <summary>
/// Self-healing key source. The key is public: cineplex.com's own frontend ships it
/// as a literal in its webpack chunks, e.g. <c>"Ocp-Apim-Subscription-Key":"&lt;32 hex&gt;"</c>.
/// When the configured/cached key stops working, the current one is scraped from the
/// bundle and cached to a JSON file so subsequent runs skip the scrape.
/// </summary>
public sealed partial class CineplexApiKeyProvider(
    HttpClient httpClient,
    IOptions<CineplexOptions> options,
    ILogger<CineplexApiKeyProvider> logger) : ICineplexApiKeyProvider
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web) { WriteIndented = true };

    private string? _key;

    private string CacheFilePath => AppPaths.Resolve(options.Value.KeyCacheFilePath);

    public async Task<string> GetKeyAsync(CancellationToken cancellationToken = default)
    {
        if (_key is not null)
        {
            return _key;
        }

        var cached = await LoadCachedKeyAsync(cancellationToken);
        if (cached is not null)
        {
            logger.LogInformation("Using subscription key cached on {Retrieved:yyyy-MM-dd}.", cached.RetrievedUtc);
            return _key = cached.SubscriptionKey;
        }

        if (!string.IsNullOrEmpty(options.Value.SubscriptionKey))
        {
            return _key = options.Value.SubscriptionKey;
        }

        return await RefreshKeyAsync(cancellationToken);
    }

    public async Task<string> RefreshKeyAsync(CancellationToken cancellationToken = default)
    {
        _key = await ScrapeKeyFromBundleAsync(cancellationToken);

        try
        {
            await File.WriteAllTextAsync(
                CacheFilePath,
                JsonSerializer.Serialize(new CachedKey(_key, DateTimeOffset.UtcNow), JsonOptions),
                cancellationToken);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // A failed cache write only costs a re-scrape next run.
            logger.LogWarning(ex, "Could not persist the subscription key to {Path}.", CacheFilePath);
        }

        return _key;
    }

    private async Task<string> ScrapeKeyFromBundleAsync(CancellationToken cancellationToken)
    {
        var siteUrl = new Uri(options.Value.WebsiteUrl);
        var html = await httpClient.GetStringAsync(siteUrl, cancellationToken);

        var scriptUrls = ScriptSrcRegex().Matches(html)
            .Select(m => new Uri(siteUrl, m.Groups[1].Value))
            .Where(u => u.Host == siteUrl.Host && u.AbsolutePath.Contains("/_next/static/") && u.AbsolutePath.EndsWith(".js"))
            .Distinct()
            .Take(40)
            .ToList();

        // The bundle ships several subscription keys, one per backend API. We want the one
        // for the theatrical API specifically, so we rank each key by how close it sits to
        // the theatrical API's URL in the source; a key next to that URL wins over a stray one.
        var anchor = new Uri(options.Value.BaseUrl).AbsolutePath.TrimEnd('/'); // e.g. /prod/cpx/theatrical/api/v1
        var anchorFragment = anchor.Contains("theatrical") ? "theatrical" : anchor;

        (string key, int distance, string source)? best = null;

        foreach (var scriptUrl in scriptUrls)
        {
            string script;
            try
            {
                script = await httpClient.GetStringAsync(scriptUrl, cancellationToken);
            }
            catch (HttpRequestException ex)
            {
                logger.LogWarning(ex, "Failed to download {Url}, trying the next chunk.", scriptUrl);
                continue;
            }

            foreach (Match match in SubscriptionKeyRegex().Matches(script))
            {
                var key = match.Groups[1].Value.ToLowerInvariant();
                var distance = DistanceToNearest(script, anchorFragment, match.Index);
                if (best is null || distance < best.Value.distance)
                {
                    best = (key, distance, scriptUrl.AbsolutePath);
                }
            }

            // A key sharing a small window with the theatrical URL is unambiguous — stop early.
            if (best is { distance: < 2000 })
            {
                break;
            }
        }

        if (best is null)
        {
            throw new InvalidOperationException(
                $"Could not find an Ocp-Apim-Subscription-Key in any of the {scriptUrls.Count} JS chunks on {siteUrl.Host} — " +
                "the site's structure has probably changed and the scraper needs updating.");
        }

        if (best.Value.distance == int.MaxValue)
        {
            logger.LogWarning(
                "Scraped subscription key from {Source}, but could not confirm it belongs to the theatrical API " +
                "(anchor '{Anchor}' not found near it). Using it anyway.", best.Value.source, anchorFragment);
        }
        else
        {
            logger.LogInformation("Scraped theatrical subscription key from {Source}.", best.Value.source);
        }

        return best.Value.key;
    }

    /// <summary>Character distance from <paramref name="position"/> to the nearest occurrence of <paramref name="needle"/>.</summary>
    private static int DistanceToNearest(string haystack, string needle, int position)
    {
        var before = haystack.LastIndexOf(needle, Math.Min(position, haystack.Length - 1), StringComparison.OrdinalIgnoreCase);
        var after = haystack.IndexOf(needle, position, StringComparison.OrdinalIgnoreCase);

        var distance = int.MaxValue;
        if (before >= 0)
        {
            distance = position - before;
        }

        if (after >= 0)
        {
            distance = Math.Min(distance, after - position);
        }

        return distance;
    }

    private async Task<CachedKey?> LoadCachedKeyAsync(CancellationToken cancellationToken)
    {
        if (!File.Exists(CacheFilePath))
        {
            return null;
        }

        try
        {
            var json = await File.ReadAllTextAsync(CacheFilePath, cancellationToken);
            return JsonSerializer.Deserialize<CachedKey>(json, JsonOptions);
        }
        catch (Exception ex) when (ex is IOException or JsonException)
        {
            logger.LogWarning(ex, "Ignoring unreadable key cache at {Path}.", CacheFilePath);
            return null;
        }
    }

    [GeneratedRegex("""<script[^>]+src=["']([^"']+\.js[^"']*)["']""", RegexOptions.IgnoreCase)]
    private static partial Regex ScriptSrcRegex();

    // Matches "Ocp-Apim-Subscription-Key":"<key>" and ocpApimSubscriptionKey:"<key>" alike.
    [GeneratedRegex("""Ocp-?Apim-?Subscription-?Key\\?["']?\s*[:=]\s*\\?["']([0-9a-fA-F]{32})""", RegexOptions.IgnoreCase)]
    private static partial Regex SubscriptionKeyRegex();

    private sealed record CachedKey(string SubscriptionKey, DateTimeOffset RetrievedUtc);
}
