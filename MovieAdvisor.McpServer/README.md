# MovieAdvisorMcp

Local stdio MCP server over the [MovieAdvisor](https://github.com/magicxor/MovieAdvisor) REST
API. It answers one question for an AI agent in a chat: **which movies with tickets on sale —
playing now or still on presale — has this chat not been offered yet?**

The interesting part is where the chat identity comes from. The server serves exactly one
Telegram chat, taken from its `TELEGRAM_CHAT_ID` environment variable, which the bot injects per
chat when it spawns the agent. No tool takes a chat id, so the model cannot read or overwrite
another chat's history — not even by mistake. A chat id passed as a tool argument would be
unfixable in principle: the model could supply one that is stale or a digit off, and no
server-side validation can tell a wrong chat id from a right one. Without the variable (or with
it blanked out, which is all an MCP host can do to an inherited variable) the server refuses to
start rather than guessing.

## Tools

| Tool | What it does |
|---|---|
| `list_new_movies(limit?, includeFilteredOut?)` | Movies in cinemas this chat has not seen in the list before. The returned movies are remembered as shown, so the next call gives the next ones; `remaining` says how many are still waiting. `replayed: true` means an identical request repeated within seconds got the same batch back, not fresh movies |
| `list_shown_movies(days?)` | What this chat was already shown, newest first |
| `reset_movie_history()` | Forgets the history, so the whole current line-up counts as new again |

## Output format

Movie lists come back as tab-separated text with a header line, so the column names are spelled
out once rather than on every row — a batch of 25 movies stays under 1700 characters.
`list_new_movies` prefixes two lines of its own:

```
remaining: 9
replayed: false

name	releaseDate	runtimeMinutes	language	genres
SPACE JAM: A NEW LEGACY - Family Favourites	2026-08-22	108	English	Action, Family
```

An empty result is the single line `(none)`, and a failure is a line starting with `error:`
instead of a thrown exception, so a broken backend turns into something the agent can explain
rather than a dead turn.

The delimiter is a tab, not a comma, because movie titles do contain commas and quotes but never
tabs, so quoting never has to happen in practice. When it does, the table is written by
[CsvHelper](https://github.com/JoshClose/CsvHelper) and quoted by the usual RFC 4180 rules — a
title with a tab in it comes out as `"The Good, the Bad<TAB>and the ""Ugly"""`.

## Configuration

| Variable | Required | Meaning |
|---|---|---|
| `TELEGRAM_CHAT_ID` | **yes** | Chat this instance serves, e.g. `-1001234567890`. The server does not start without it |
| `MovieAdvisorApi__BaseUrl` | no | REST API base URL (default `http://localhost:8080`) |
| `MovieAdvisorApi__ApiToken` | no | Bearer token, matching the API's `Api:Token` |
| `MovieAdvisorApi__TimeoutSeconds` | no | HTTP timeout, default 60 |

Example entry for an MCP host config (this is what the Pacos bot writes into agy's
`mcp_config.json`, with the chat id inherited from the per-chat agent process rather than set
here):

```json
{
  "mcpServers": {
    "movieadvisor": {
      "command": "dotnet",
      "args": ["/opt/movieadvisor-mcp/MovieAdvisor.McpServer.dll"],
      "env": {
        "MovieAdvisorApi__BaseUrl": "http://movieadvisor-api:8080",
        "MovieAdvisorApi__ApiToken": "..."
      }
    }
  }
}
```

## Developing locally

```json
{
  "servers": {
    "movieadvisor": {
      "type": "stdio",
      "command": "dotnet",
      "args": ["run", "--project", "<PATH TO THIS DIRECTORY>"],
      "env": { "TELEGRAM_CHAT_ID": "-1001234567890", "MovieAdvisorApi__BaseUrl": "http://localhost:5042" }
    }
  }
}
```

The server is a framework-dependent application and needs the .NET runtime on the target
machine; it rolls forward to the next major runtime if the exact one is missing.

## Publishing

```bash
dotnet pack -c Release
dotnet nuget push bin/Release/*.nupkg --api-key <key> --source https://api.nuget.org/v3/index.json
```

Built on the [ModelContextProtocol](https://www.nuget.org/packages/ModelContextProtocol) C# SDK.
