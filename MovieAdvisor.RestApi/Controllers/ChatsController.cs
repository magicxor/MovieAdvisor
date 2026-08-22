using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using MovieAdvisor.RestApi.Catalog;
using MovieAdvisor.RestApi.Contracts;
using MovieAdvisor.RestApi.Filtering;
using MovieAdvisor.RestApi.Storage;

namespace MovieAdvisor.RestApi.Controllers;

/// <summary>
/// Per-chat endpoints. The chat id is part of the route and comes from the caller (the MCP
/// server takes it from its TELEGRAM_CHAT_ID environment variable, never from the model).
/// </summary>
[ApiController]
[Route("api/chats/{chatId:long}")]
public sealed class ChatsController(
    IMovieStore store,
    IMovieFilter movieFilter,
    IOptions<CatalogOptions> options,
    TimeProvider timeProvider) : ControllerBase
{
    /// <summary>
    /// Hands out the movies this chat has not seen yet and marks them as shown. POST, not GET:
    /// the call changes state.
    /// </summary>
    [HttpPost("new-movies")]
    public async Task<ActionResult<NewMoviesResponse>> ClaimNewMovies(
        long chatId,
        [FromQuery] int? limit,
        [FromQuery] bool includeFilteredOut = false,
        CancellationToken cancellationToken = default)
    {
        var settings = options.Value;
        var effectiveLimit = Math.Clamp(limit ?? settings.DefaultLimit, 1, settings.MaxLimit);
        var requestKey = $"new-movies:{effectiveLimit}:{includeFilteredOut}";

        var batch = await store.ClaimNewMoviesAsync(
            chatId,
            effectiveLimit,
            includeFilteredOut ? null : movieFilter.IsWorthWatching,
            requestKey,
            TimeSpan.FromSeconds(Math.Max(0, settings.ReplayWindowSeconds)),
            timeProvider.GetUtcNow(),
            cancellationToken);

        return Ok(new NewMoviesResponse(
            chatId,
            batch.BatchId,
            batch.Replayed,
            batch.Remaining,
            [.. batch.Movies.Select(MovieDto.From)]));
    }

    /// <summary>What this chat was already shown, most recent first.</summary>
    [HttpGet("shown-movies")]
    public async Task<ActionResult<ShownMoviesResponse>> GetShownMovies(
        long chatId,
        [FromQuery] int? days,
        [FromQuery] int? limit,
        CancellationToken cancellationToken = default)
    {
        var settings = options.Value;
        var shown = await store.GetShownMoviesAsync(
            chatId,
            Math.Clamp(days ?? settings.DefaultHistoryDays, 1, settings.RetentionDays),
            Math.Clamp(limit ?? settings.MaxHistoryLimit, 1, settings.MaxHistoryLimit),
            timeProvider.GetUtcNow(),
            cancellationToken);

        return Ok(new ShownMoviesResponse(chatId, [.. shown.Select(ShownMovieDto.From)]));
    }

    /// <summary>Forgets the history, so the whole current catalogue counts as new again.</summary>
    [HttpDelete("shown-movies")]
    public async Task<ActionResult<ResetHistoryResponse>> ResetShownMovies(
        long chatId,
        CancellationToken cancellationToken = default)
    {
        var forgotten = await store.ResetShownMoviesAsync(chatId, cancellationToken);
        return Ok(new ResetHistoryResponse(chatId, forgotten));
    }
}
