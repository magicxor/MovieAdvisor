using Cronos;
using Microsoft.Extensions.Options;

namespace MovieAdvisor.RestApi.Catalog;

/// <summary>
/// Runs the catalogue refresh on a cron schedule inside the service, so the container needs no
/// system cron. A failed cycle is logged and the next occurrence is still scheduled: a
/// temporarily unreachable provider must not take the API down.
/// </summary>
public sealed class CatalogRefreshScheduler(
    CatalogRefreshService refreshService,
    IOptions<CatalogOptions> options,
    TimeProvider timeProvider,
    ILogger<CatalogRefreshScheduler> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var settings = options.Value;

        if (settings.RefreshOnStartup)
        {
            await RefreshSafelyAsync(stoppingToken);
        }

        var schedule = CronExpression.Parse(settings.RefreshCron);
        var timeZone = ResolveTimeZone(settings.TimeZone);

        while (!stoppingToken.IsCancellationRequested)
        {
            var now = timeProvider.GetUtcNow();
            var next = schedule.GetNextOccurrence(now, timeZone);
            if (next is null)
            {
                logger.LogWarning(
                    "Cron expression {Cron} has no future occurrence in {TimeZone}; the scheduler stops.",
                    settings.RefreshCron,
                    timeZone.Id);
                return;
            }

            var delay = next.Value - now;
            logger.LogInformation("Next catalogue refresh at {Next:u} (in {Delay}).", next.Value, delay);

            try
            {
                await Task.Delay(delay, timeProvider, stoppingToken);
            }
            catch (OperationCanceledException)
            {
                return;
            }

            await RefreshSafelyAsync(stoppingToken);
        }
    }

    private async Task RefreshSafelyAsync(CancellationToken cancellationToken)
    {
        try
        {
            await refreshService.RefreshAsync(cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Shutting down.
        }
        catch (Exception e)
        {
            logger.LogError(e, "Catalogue refresh failed; the API keeps serving the data it already has.");
        }
    }

    private TimeZoneInfo ResolveTimeZone(string id)
    {
        if (string.IsNullOrWhiteSpace(id) || string.Equals(id, "UTC", StringComparison.OrdinalIgnoreCase))
        {
            return TimeZoneInfo.Utc;
        }

        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById(id);
        }
        catch (Exception e) when (e is TimeZoneNotFoundException or InvalidTimeZoneException)
        {
            logger.LogWarning(e, "Unknown time zone {TimeZone}; falling back to UTC.", id);
            return TimeZoneInfo.Utc;
        }
    }
}
