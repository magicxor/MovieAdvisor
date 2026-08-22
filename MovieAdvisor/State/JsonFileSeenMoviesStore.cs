using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace MovieAdvisor.State;

public sealed class JsonFileSeenMoviesStore(
    IOptions<StateOptions> options,
    ILogger<JsonFileSeenMoviesStore> logger) : ISeenMoviesStore
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web) { WriteIndented = true };

    private string FilePath => AppPaths.Resolve(options.Value.FilePath);

    public async Task<SeenMoviesState?> LoadAsync(CancellationToken cancellationToken = default)
    {
        if (!File.Exists(FilePath))
        {
            logger.LogInformation("State file {Path} not found — treating this as the first run.", FilePath);
            return null;
        }

        await using var stream = File.OpenRead(FilePath);
        return await JsonSerializer.DeserializeAsync<SeenMoviesState>(stream, JsonOptions, cancellationToken)
               ?? new SeenMoviesState();
    }

    public async Task SaveAsync(SeenMoviesState state, CancellationToken cancellationToken = default)
    {
        var directory = Path.GetDirectoryName(FilePath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        // Write to a temp file first so a crash mid-write can't corrupt the state.
        var tempPath = FilePath + ".tmp";
        await using (var stream = File.Create(tempPath))
        {
            await JsonSerializer.SerializeAsync(stream, state, JsonOptions, cancellationToken);
        }

        File.Move(tempPath, FilePath, overwrite: true);
        logger.LogInformation("Saved state with {Count} movies to {Path}.", state.Movies.Count, FilePath);
    }
}
