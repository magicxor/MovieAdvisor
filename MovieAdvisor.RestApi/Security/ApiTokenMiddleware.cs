using Microsoft.Extensions.Options;

namespace MovieAdvisor.RestApi.Security;

/// <summary>
/// Requires "Authorization: Bearer &lt;token&gt;" on every request once a token is configured.
/// The health endpoint stays open so container health checks work without the secret.
/// </summary>
public sealed class ApiTokenMiddleware(IOptions<ApiOptions> options, ILogger<ApiTokenMiddleware> logger) : IMiddleware
{
    private const string Scheme = "Bearer ";

    public async Task InvokeAsync(HttpContext context, RequestDelegate next)
    {
        var token = options.Value.Token;
        if (string.IsNullOrWhiteSpace(token) || context.Request.Path.StartsWithSegments("/health"))
        {
            await next(context);
            return;
        }

        var header = context.Request.Headers.Authorization.ToString();
        if (!header.StartsWith(Scheme, StringComparison.OrdinalIgnoreCase)
            || !string.Equals(header[Scheme.Length..].Trim(), token, StringComparison.Ordinal))
        {
            logger.LogWarning("Rejected an unauthenticated request to {Path}.", context.Request.Path);
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            return;
        }

        await next(context);
    }
}
