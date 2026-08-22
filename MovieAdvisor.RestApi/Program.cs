using Cronos;
using Microsoft.Extensions.Options;
using MovieAdvisor.RestApi.Catalog;
using MovieAdvisor.RestApi.Filtering;
using MovieAdvisor.RestApi.Providers;
using MovieAdvisor.RestApi.Providers.Cineplex;
using MovieAdvisor.RestApi.Security;
using MovieAdvisor.RestApi.Storage;

var builder = WebApplication.CreateBuilder(args);

// Invalid configuration fails at startup rather than at the first request.
builder.Services
    .AddOptions<CineplexOptions>()
    .Bind(builder.Configuration.GetSection(CineplexOptions.SectionName))
    .Validate(o => !string.IsNullOrWhiteSpace(o.BaseUrl), "Cineplex:BaseUrl must not be empty.")
    .Validate(o => !string.IsNullOrWhiteSpace(o.WebsiteUrl), "Cineplex:WebsiteUrl must not be empty.")
    .Validate(o => o.PageSize > 0, "Cineplex:PageSize must be greater than 0.")
    .ValidateOnStart();

builder.Services.Configure<FilterOptions>(builder.Configuration.GetSection(FilterOptions.SectionName));

builder.Services
    .AddOptions<CatalogOptions>()
    .Bind(builder.Configuration.GetSection(CatalogOptions.SectionName))
    .Validate(o => CronExpressionParses(o.RefreshCron), "Catalog:RefreshCron is not a valid 5-field cron expression.")
    .Validate(o => o.MaxLimit > 0, "Catalog:MaxLimit must be greater than 0.")
    .Validate(o => o.DefaultLimit > 0 && o.DefaultLimit <= o.MaxLimit, "Catalog:DefaultLimit must be between 1 and Catalog:MaxLimit.")
    .Validate(o => o.MaxHistoryLimit > 0, "Catalog:MaxHistoryLimit must be greater than 0.")
    .Validate(o => o.RetentionDays > 0, "Catalog:RetentionDays must be greater than 0.")
    .ValidateOnStart();

builder.Services
    .AddOptions<DatabaseOptions>()
    .Bind(builder.Configuration.GetSection(DatabaseOptions.SectionName))
    .Validate(o => !string.IsNullOrWhiteSpace(o.FilePath), "Database:FilePath must not be empty.")
    .ValidateOnStart();

builder.Services.Configure<ApiOptions>(builder.Configuration.GetSection(ApiOptions.SectionName));

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<IMovieFilter, ConfigurableMovieFilter>();
builder.Services.AddSingleton<SqliteConnectionFactory>();
builder.Services.AddSingleton<DatabaseInitializer>();
builder.Services.AddSingleton<IMovieStore, SqliteMovieStore>();
builder.Services.AddSingleton<ApiTokenMiddleware>();

// Singleton so the manual refresh endpoint and the scheduled run share one lock (and the
// scraped subscription key stays cached in memory). Capturing the typed HttpClients is safe
// here: refreshes are hours apart, so no connection ever outlives its DNS entry.
builder.Services.AddSingleton<CatalogRefreshService>();
builder.Services.AddHostedService<CatalogRefreshScheduler>();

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

builder.Services.AddControllers();
builder.Services.AddOpenApi();

var app = builder.Build();

await app.Services.GetRequiredService<DatabaseInitializer>().InitializeAsync();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseMiddleware<ApiTokenMiddleware>();

app.MapGet("/health", () => Results.Ok(new { status = "ok" }));
app.MapControllers();

await app.RunAsync();

static bool CronExpressionParses(string expression)
{
    try
    {
        CronExpression.Parse(expression);
        return true;
    }
    catch (CronFormatException)
    {
        return false;
    }
}
