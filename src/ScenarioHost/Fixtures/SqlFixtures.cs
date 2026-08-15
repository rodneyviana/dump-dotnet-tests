using System.Data;
using Microsoft.Data.SqlClient;

namespace ScenarioHost.Fixtures;

/// <summary>Opens a finished, an idle, and a deliberately long-running SqlCommand so !wsql sees both "Finished" and active pooled connections.</summary>
public sealed class SqlFixtures : IAsyncDisposable
{
    private readonly string? _connectionString;
    private SqlConnection? _idleConnection;
    private SqlConnection? _longRunningConnection;
    private SqlCommand? _longRunningCommand;
    private Task? _longRunningTask;

    public bool Enabled { get; }

    public SqlFixtures(string? connectionString)
    {
        _connectionString = connectionString;
        Enabled = !string.IsNullOrWhiteSpace(connectionString);
    }

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        if (!Enabled)
        {
            Console.WriteLine("[SqlFixtures] No connection string supplied; !wsql scenario skipped.");
            return;
        }

        using (var finishedConnection = new SqlConnection(_connectionString))
        {
            await finishedConnection.OpenAsync(cancellationToken);
            using var finishedCommand = new SqlCommand("SELECT 1 AS Ping", finishedConnection);
            await finishedCommand.ExecuteScalarAsync(cancellationToken);
        }

        _idleConnection = new SqlConnection(_connectionString);
        await _idleConnection.OpenAsync(cancellationToken);

        _longRunningConnection = new SqlConnection(_connectionString);
        await _longRunningConnection.OpenAsync(cancellationToken);

        _longRunningCommand = new SqlCommand(
            "WAITFOR DELAY '00:00:45'; SELECT @OrderId AS OrderId, @CustomerName AS CustomerName",
            _longRunningConnection)
        {
            CommandType = CommandType.Text,
        };
        _longRunningCommand.Parameters.Add(new SqlParameter("@ReturnValue", SqlDbType.Int) { Direction = ParameterDirection.ReturnValue });
        _longRunningCommand.Parameters.AddWithValue("@OrderId", Guid.NewGuid());
        _longRunningCommand.Parameters.AddWithValue("@CustomerName", "Contoso");

        // Fire-and-forget on purpose: this command should still be "active" when the dump is captured.
        _longRunningTask = _longRunningCommand.ExecuteNonQueryAsync(cancellationToken);
    }

    public async ValueTask DisposeAsync()
    {
        if (_longRunningCommand is not null)
        {
            try
            {
                if (_longRunningTask is not null)
                {
                    await _longRunningTask;
                }
            }
            catch
            {
                // best-effort teardown, dump has already been captured by this point
            }

            _longRunningCommand.Dispose();
        }

        _idleConnection?.Dispose();
        _longRunningConnection?.Dispose();
    }
}
