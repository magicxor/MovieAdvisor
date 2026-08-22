using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Options;

namespace MovieAdvisor.RestApi.Storage;

/// <summary>
/// Opens connections to the SQLite database. The catalogue refresh and any number of
/// concurrent chat requests write to the same file, so every connection gets a busy
/// timeout; WAL mode is enabled once by <see cref="DatabaseInitializer"/>.
/// </summary>
public sealed class SqliteConnectionFactory
{
    private readonly string _connectionString;
    private readonly int _busyTimeoutMs;

    public SqliteConnectionFactory(IOptions<DatabaseOptions> options)
    {
        DatabasePath = AppPaths.Resolve(options.Value.FilePath);
        _busyTimeoutMs = Math.Max(0, options.Value.BusyTimeoutSeconds) * 1000;
        _connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = DatabasePath,
            Mode = SqliteOpenMode.ReadWriteCreate,
        }.ToString();
    }

    public string DatabasePath { get; }

    public async Task<SqliteConnection> OpenAsync(CancellationToken cancellationToken = default)
    {
        var connection = new SqliteConnection(_connectionString);
        try
        {
            await connection.OpenAsync(cancellationToken);
            await using var command = connection.CreateCommand();
            command.CommandText = $"PRAGMA busy_timeout = {_busyTimeoutMs};";
            await command.ExecuteNonQueryAsync(cancellationToken);
            return connection;
        }
        catch
        {
            await connection.DisposeAsync();
            throw;
        }
    }
}
