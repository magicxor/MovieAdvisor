using Microsoft.AspNetCore.Mvc;
using MovieAdvisor.RestApi.Catalog;
using MovieAdvisor.RestApi.Contracts;
using MovieAdvisor.RestApi.Storage;

namespace MovieAdvisor.RestApi.Controllers;

/// <summary>
/// Catalogue-wide endpoints. The refresh normally runs on the built-in cron schedule; the
/// endpoint exists for the first deployment, for debugging, and for anyone who prefers to drive
/// the schedule from outside the container.
/// </summary>
[ApiController]
[Route("api/catalog")]
public sealed class CatalogController(
    CatalogRefreshService refreshService,
    IMovieStore store,
    TimeProvider timeProvider) : ControllerBase
{
    [HttpPost("refresh")]
    public async Task<ActionResult<CatalogRefreshResponse>> Refresh(CancellationToken cancellationToken = default)
    {
        var result = await refreshService.RefreshAsync(cancellationToken);
        return Ok(new CatalogRefreshResponse(
            result.Fetched,
            result.InTheatres,
            result.Added,
            result.Updated,
            result.Pruned,
            Math.Round(result.Duration.TotalSeconds, 3)));
    }

    [HttpGet("status")]
    public async Task<ActionResult<CatalogStatusResponse>> Status(CancellationToken cancellationToken = default)
    {
        var status = await store.GetStatusAsync(cancellationToken);
        var hoursSince = status.LastRefreshUtc is null
            ? (double?)null
            : Math.Round((timeProvider.GetUtcNow() - status.LastRefreshUtc.Value).TotalHours, 2);

        return Ok(new CatalogStatusResponse(
            status.MovieCount,
            status.InTheatresCount,
            status.LastRefreshUtc,
            hoursSince));
    }
}
