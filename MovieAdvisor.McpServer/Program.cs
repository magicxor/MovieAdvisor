using System.Net.Http.Headers;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MovieAdvisor.McpServer.Client;
using MovieAdvisor.McpServer.Configuration;
using MovieAdvisor.McpServer.Tools;

var builder = Host.CreateApplicationBuilder(args);

// Configure all logs to go to stderr (stdout is used for the MCP protocol messages).
builder.Logging.AddConsole(o => o.LogToStandardErrorThreshold = LogLevel.Trace);

builder.Services
    .AddOptions<MovieAdvisorApiOptions>()
    .Bind(builder.Configuration.GetSection(MovieAdvisorApiOptions.SectionName))
    .Validate(o => !string.IsNullOrWhiteSpace(o.BaseUrl), "MovieAdvisorApi:BaseUrl must not be empty.")
    .Validate(o => o.TimeoutSeconds > 0, "MovieAdvisorApi:TimeoutSeconds must be greater than 0.")
    .ValidateOnStart();

// Fail closed on a missing chat id: a server that cannot tell which chat it serves must not
// start, because every alternative (guessing, defaulting, asking the model) would silently read
// or overwrite the wrong chat history.
builder.Services
    .AddOptions<TelegramChatOptions>()
    .Configure(o => o.ChatId = builder.Configuration[TelegramChatOptions.EnvironmentVariableName])
    .Validate(
        o => TelegramChatOptions.TryParseChatId(o.ChatId, out _),
        $"{TelegramChatOptions.EnvironmentVariableName} must hold the Telegram chat id this MCP server serves. "
        + "The bot injects it per chat; it is deliberately not a tool argument.")
    .ValidateOnStart();

builder.Services.AddHttpClient<MovieAdvisorApiClient>((serviceProvider, http) =>
{
    var options = serviceProvider.GetRequiredService<IOptions<MovieAdvisorApiOptions>>().Value;
    http.BaseAddress = new Uri(options.BaseUrl.TrimEnd('/') + "/");
    http.Timeout = TimeSpan.FromSeconds(options.TimeoutSeconds);
    if (!string.IsNullOrWhiteSpace(options.ApiToken))
    {
        http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", options.ApiToken);
    }
});

// Add the MCP services: the transport to use (stdio) and the tools to register.
builder.Services
    .AddMcpServer()
    .WithStdioServerTransport()
    .WithTools<MovieTools>();

await builder.Build().RunAsync();
