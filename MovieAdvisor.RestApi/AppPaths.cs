namespace MovieAdvisor.RestApi;

internal static class AppPaths
{
    /// <summary>Resolves a possibly-relative path against the app directory rather than the launcher's CWD.</summary>
    public static string Resolve(string path) =>
        Path.IsPathRooted(path) ? path : Path.Combine(AppContext.BaseDirectory, path);
}
