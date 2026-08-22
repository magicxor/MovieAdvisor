namespace MovieAdvisor.State;

/// <summary>Persists which movies have already been processed between runs.</summary>
public interface ISeenMoviesStore
{
    /// <summary>Returns the stored state, or <c>null</c> when no state exists yet (first run).</summary>
    Task<SeenMoviesState?> LoadAsync(CancellationToken cancellationToken = default);

    Task SaveAsync(SeenMoviesState state, CancellationToken cancellationToken = default);
}
