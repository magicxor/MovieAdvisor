using System.Globalization;
using System.Text.Json;
using Microsoft.Extensions.Options;
using MovieAdvisor.McpServer.Configuration;

namespace MovieAdvisor.McpServer.Client;

/// <summary>
/// Typed HttpClient over the MovieAdvisor REST API. The chat id comes from configuration (the
/// TELEGRAM_CHAT_ID environment variable), so no caller - and therefore no model - can point a
/// request at a different chat.
/// </summary>
public sealed class MovieAdvisorApiClient
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly HttpClient _http;
    private readonly string _chatRoute;

    public MovieAdvisorApiClient(HttpClient http, IOptions<TelegramChatOptions> chatOptions)
    {
        _http = http;
        ChatId = chatOptions.Value.ResolvedChatId;
        _chatRoute = $"api/chats/{ChatId.ToString(CultureInfo.InvariantCulture)}";
    }

    public long ChatId { get; }

    public Task<NewMoviesResponse> ClaimNewMoviesAsync(int? limit, bool includeFilteredOut, CancellationToken cancellationToken)
    {
        var query = $"?includeFilteredOut={(includeFilteredOut ? "true" : "false")}";
        if (limit is not null)
        {
            query += $"&limit={limit.Value.ToString(CultureInfo.InvariantCulture)}";
        }

        return SendAsync<NewMoviesResponse>(HttpMethod.Post, $"{_chatRoute}/new-movies{query}", cancellationToken);
    }

    public Task<ShownMoviesResponse> GetShownMoviesAsync(int? days, CancellationToken cancellationToken)
    {
        var query = days is null ? string.Empty : $"?days={days.Value.ToString(CultureInfo.InvariantCulture)}";
        return SendAsync<ShownMoviesResponse>(HttpMethod.Get, $"{_chatRoute}/shown-movies{query}", cancellationToken);
    }

    public Task<ResetHistoryResponse> ResetShownMoviesAsync(CancellationToken cancellationToken) =>
        SendAsync<ResetHistoryResponse>(HttpMethod.Delete, $"{_chatRoute}/shown-movies", cancellationToken);

    private async Task<T> SendAsync<T>(HttpMethod method, string relativeUrl, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(method, relativeUrl);
        using var response = await _http.SendAsync(request, cancellationToken);
        var body = await response.Content.ReadAsStringAsync(cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            throw new MovieAdvisorApiException((int)response.StatusCode, Summarize(body));
        }

        return JsonSerializer.Deserialize<T>(body, JsonOptions)
               ?? throw new MovieAdvisorApiException((int)response.StatusCode, "the response body was empty");
    }

    private static string Summarize(string body) =>
        string.IsNullOrWhiteSpace(body) ? "(no body)" : body.Length <= 500 ? body : body[..500] + "...";
}
