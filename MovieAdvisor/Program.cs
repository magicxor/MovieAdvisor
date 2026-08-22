using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MovieAdvisor;
using MovieAdvisor.Filtering;
using MovieAdvisor.Notifications;
using MovieAdvisor.Providers;
using MovieAdvisor.Providers.Cineplex;
using MovieAdvisor.State;

// Anchor the content root to the app directory so appsettings.json is found
// regardless of the working directory cron/Task Scheduler launches us from.
var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
{
    Args = args,
    ContentRootPath = AppContext.BaseDirectory,
});

// Logs go to stderr so that stdout carries only the notifications themselves.
builder.Logging.ClearProviders();
builder.Logging.AddConsole(o => o.LogToStandardErrorThreshold = LogLevel.Trace);

builder.Services.Configure<CineplexOptions>(builder.Configuration.GetSection(CineplexOptions.SectionName));
builder.Services.Configure<FilterOptions>(builder.Configuration.GetSection(FilterOptions.SectionName));
builder.Services.Configure<StateOptions>(builder.Configuration.GetSection(StateOptions.SectionName));
builder.Services.Configure<RunnerOptions>(builder.Configuration.GetSection(RunnerOptions.SectionName));

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<IMovieFilter, ConfigurableMovieFilter>();
builder.Services.AddSingleton<INotificationService, ConsoleNotificationService>();
builder.Services.AddSingleton<ISeenMoviesStore, JsonFileSeenMoviesStore>();
builder.Services.AddSingleton<MovieCheckRunner>();

builder.Services
    .AddHttpClient<IMovieProvider, CineplexMovieProvider>((serviceProvider, client) =>
    {
        var cineplex = serviceProvider.GetRequiredService<IOptions<CineplexOptions>>().Value;
        client.BaseAddress = new Uri(cineplex.BaseUrl);
        client.Timeout = TimeSpan.FromSeconds(60);
    })
    .AddStandardResilienceHandler();

// Separate client for scraping the subscription key from the website bundle.
builder.Services
    .AddHttpClient<ICineplexApiKeyProvider, CineplexApiKeyProvider>(client =>
    {
        client.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0 (compatible; MovieAdvisor/1.0)");
        client.Timeout = TimeSpan.FromSeconds(60);
    })
    .AddStandardResilienceHandler();

using var host = builder.Build();

var logger = host.Services.GetRequiredService<ILoggerFactory>().CreateLogger("MovieAdvisor");
try
{
    var runner = host.Services.GetRequiredService<MovieCheckRunner>();
    await runner.RunOnceAsync();
    return 0;
}
catch (Exception ex)
{
    // Non-zero exit code lets cron/Task Scheduler surface the failure.
    logger.LogCritical(ex, "Movie check failed.");
    return 1;
}
