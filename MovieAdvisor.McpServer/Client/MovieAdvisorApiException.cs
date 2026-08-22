namespace MovieAdvisor.McpServer.Client;

/// <summary>Thrown when the MovieAdvisor REST API answers with a non-success status.</summary>
public sealed class MovieAdvisorApiException(int statusCode, string detail)
    : Exception($"MovieAdvisor API returned HTTP {statusCode}: {detail}")
{
    public int StatusCode { get; } = statusCode;
}
