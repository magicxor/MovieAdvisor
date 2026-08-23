namespace MovieAdvisor.RestApi.Catalog;

/// <summary>Outcome of one catalogue refresh cycle.</summary>
public sealed record CatalogRefreshResult(
    int Fetched,
    int OnSale,
    int Added,
    int Updated,
    int Pruned,
    TimeSpan Duration);
