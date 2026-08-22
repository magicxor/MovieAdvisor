namespace MovieAdvisor.McpServer.Configuration;

/// <summary>
/// The MovieAdvisor REST API this server talks to. Bound from the "MovieAdvisorApi" section
/// (appsettings.json or MovieAdvisorApi__* environment variables).
/// </summary>
public sealed class MovieAdvisorApiOptions
{
    public const string SectionName = "MovieAdvisorApi";

    /// <summary>Base URL of the REST API, e.g. http://movieadvisor-api:8080.</summary>
    public string BaseUrl { get; set; } = "http://localhost:8080";

    /// <summary>Bearer token, when the API is configured with one (Api:Token there).</summary>
    public string? ApiToken { get; set; }

    public int TimeoutSeconds { get; set; } = 60;
}
