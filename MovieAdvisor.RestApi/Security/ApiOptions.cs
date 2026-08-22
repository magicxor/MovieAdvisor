namespace MovieAdvisor.RestApi.Security;

public sealed class ApiOptions
{
    public const string SectionName = "Api";

    /// <summary>
    /// Shared bearer token every caller must present. Empty disables the check, which is only
    /// acceptable when the service is reachable on a private container network alone.
    /// </summary>
    public string? Token { get; set; }
}
