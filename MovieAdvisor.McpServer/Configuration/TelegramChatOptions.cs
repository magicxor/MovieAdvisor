using System.Globalization;

namespace MovieAdvisor.McpServer.Configuration;

/// <summary>
/// The Telegram chat this server instance serves. It arrives as a plain TELEGRAM_CHAT_ID
/// environment variable, injected per chat by the bot that spawns the agent, and is
/// deliberately NOT a tool argument: a chat id supplied by the model could be silently wrong
/// (stale from an earlier turn, or a digit off) and no server-side validation can tell a wrong
/// chat id from a right one. Reading it from the environment keeps it out of the reach of the
/// model entirely.
/// </summary>
public sealed class TelegramChatOptions
{
    public const string EnvironmentVariableName = "TELEGRAM_CHAT_ID";

    public string? ChatId { get; set; }

    public long ResolvedChatId => TryParseChatId(ChatId, out var chatId)
        ? chatId
        : throw new InvalidOperationException($"{EnvironmentVariableName} does not hold a valid Telegram chat id.");

    /// <summary>
    /// An empty value counts as missing. That matters in practice: an MCP host cannot unset an
    /// inherited environment variable, only blank it out, so "" is what a deliberately cleared
    /// variable looks like.
    /// </summary>
    public static bool TryParseChatId(string? value, out long chatId) =>
        long.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out chatId);
}
