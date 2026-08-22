using System.ComponentModel;
using System.Globalization;
using ModelContextProtocol.Server;
using MovieAdvisor.McpServer.Client;

namespace MovieAdvisor.McpServer.Tools;

/// <summary>
/// Tools over the MovieAdvisor REST API. None of them takes a chat id: the server serves
/// exactly one chat, taken from its TELEGRAM_CHAT_ID environment variable, so the model cannot
/// read or overwrite another chat history even by accident.
/// </summary>
internal sealed class MovieTools(MovieAdvisorApiClient client)
{
    [McpServerTool(Name = "list_new_movies")]
    [Description("Movies now playing in cinemas that this chat has not been offered before. "
                 + "The returned movies are remembered as shown, so calling this again gives the NEXT ones; "
                 + "'remaining' tells how many unshown movies are still waiting. "
                 + "When 'replayed' is true this is the very same list as a moment ago (an identical request "
                 + "repeated within seconds), not fresh movies - say so instead of presenting it as new.")]
    public async Task<object> ListNewMovies(
        [Description("How many movies to return (1-50, 25 by default).")] int? limit = null,
        [Description("Bypass the configured content filter (excluded languages, genres, special events). False by default.")] bool includeFilteredOut = false,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var response = await client.ClaimNewMoviesAsync(limit, includeFilteredOut, cancellationToken);
            return new
            {
                success = true,
                replayed = response.Replayed,
                remaining = response.Remaining,
                movies = response.Movies.Select(Describe),
            };
        }
        catch (Exception e)
        {
            return Error(e);
        }
    }

    [McpServerTool(Name = "list_shown_movies")]
    [Description("Movies this chat was already shown, newest first. Use it to answer questions about earlier "
                 + "suggestions; it does not hand out anything new.")]
    public async Task<object> ListShownMovies(
        [Description("How many days back to look (30 by default).")] int? days = null,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var response = await client.GetShownMoviesAsync(days, cancellationToken);
            return new
            {
                success = true,
                count = response.Movies.Count,
                movies = response.Movies.Select(shown => new
                {
                    shownUtc = shown.ShownUtc.ToString("u", CultureInfo.InvariantCulture),
                    movie = Describe(shown.Movie),
                }),
            };
        }
        catch (Exception e)
        {
            return Error(e);
        }
    }

    [McpServerTool(Name = "reset_movie_history")]
    [Description("Forgets everything this chat has been shown, so the whole current cinema line-up counts as "
                 + "new again. Only call this when the user explicitly asks to start over.")]
    public async Task<object> ResetMovieHistory(CancellationToken cancellationToken = default)
    {
        try
        {
            var response = await client.ResetShownMoviesAsync(cancellationToken);
            return new { success = true, forgotten = response.Forgotten };
        }
        catch (Exception e)
        {
            return Error(e);
        }
    }

    // Only what the model can actually use in a chat message. Left out on purpose: the movie id
    // (no tool accepts one, so it could never travel back), the detail page URL and the poster
    // URL (the bot delivers images as files from its output directory, never as links, so both
    // are pure context weight). The REST API still serves all three for other callers.
    private static object Describe(MovieDto movie) => new
    {
        movie.Name,
        releaseDate = movie.ReleaseDate?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        runtimeMinutes = movie.RuntimeInMinutes,
        movie.Language,
        genres = movie.Genres,
    };

    private static object Error(Exception e) => e switch
    {
        MovieAdvisorApiException api => new { success = false, error = api.Message, statusCode = api.StatusCode },
        _ => new { success = false, error = e.Message },
    };
}
