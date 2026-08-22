namespace MovieAdvisor.State;

public sealed class StateOptions
{
    public const string SectionName = "State";

    public string FilePath { get; set; } = "seen-movies.json";
}
