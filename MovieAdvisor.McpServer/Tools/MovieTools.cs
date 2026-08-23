using System.ComponentModel;
using ModelContextProtocol.Server;
using MovieAdvisor.McpServer.Client;
using MovieAdvisor.McpServer.Formatting;

namespace MovieAdvisor.McpServer.Tools;

/// <summary>
/// Tools over the MovieAdvisor REST API. None of them takes a chat id: the server serves
/// exactly one chat, taken from its TELEGRAM_CHAT_ID environment variable, so the model cannot
/// read or overwrite another chat history even by accident.
/// <para>
/// Everything is returned as text rather than JSON: movie lists are tables, and a table written
/// once as a header plus rows is about half the size of the same data with the field names
/// repeated on every row.
/// </para>
/// </summary>
internal sealed class MovieTools(MovieAdvisorApiClient client)
{
    private const string NoRows = "(none)";

    [McpServerTool(Name = "list_new_movies")]
    [Description("Movies this chat has not been offered before, whose tickets are on sale: the 'status' "
                 + "column is 'now playing' for a film already running and 'presale' for one that can only be "
                 + "booked ahead of its release date - never present a 'presale' film as playing right now. "
                 + "The returned movies are remembered as shown, so calling this again gives the NEXT ones. "
                 + "Answers with two header lines and then a tab-separated table (first line = column names): "
                 + "'remaining' is how many unshown movies are still waiting, and 'replayed: true' means this is "
                 + "the very same list as a moment ago (an identical request repeated within seconds), not fresh "
                 + "movies - say so instead of presenting it as new. A failure comes back as a line starting "
                 + "with 'error:'.")]
    public async Task<string> ListNewMovies(
        [Description("How many movies to return (1-50, 25 by default).")] int? limit = null,
        [Description("Bypass the configured content filter (excluded languages, genres, special events). False by default.")] bool includeFilteredOut = false,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var response = await client.ClaimNewMoviesAsync(limit, includeFilteredOut, cancellationToken);
            var table = TsvFormatter.Write(response.Movies.Select(MovieRow.From).ToList());

            return $"""
                remaining: {response.Remaining}
                replayed: {(response.Replayed ? "true" : "false")}

                {(table.Length == 0 ? NoRows : table)}
                """;
        }
        catch (Exception e)
        {
            return Error(e);
        }
    }

    [McpServerTool(Name = "list_shown_movies")]
    [Description("Movies this chat was already shown, newest first, as a tab-separated table whose first line "
                 + "is the column names. Use it to answer questions about earlier suggestions; it does not hand "
                 + "out anything new. A failure comes back as a line starting with 'error:'.")]
    public async Task<string> ListShownMovies(
        [Description("How many days back to look (30 by default).")] int? days = null,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var response = await client.GetShownMoviesAsync(days, cancellationToken);
            var table = TsvFormatter.Write(response.Movies.Select(ShownMovieRow.From).ToList());

            return table.Length == 0 ? NoRows : table;
        }
        catch (Exception e)
        {
            return Error(e);
        }
    }

    [McpServerTool(Name = "reset_movie_history")]
    [Description("Forgets everything this chat has been shown, so the whole current line-up counts as "
                 + "new again. Only call this when the user explicitly asks to start over. Answers with the "
                 + "number of forgotten entries.")]
    public async Task<string> ResetMovieHistory(CancellationToken cancellationToken = default)
    {
        try
        {
            var response = await client.ResetShownMoviesAsync(cancellationToken);
            return $"forgotten: {response.Forgotten}";
        }
        catch (Exception e)
        {
            return Error(e);
        }
    }

    private static string Error(Exception e) => $"error: {e.Message}";
}
