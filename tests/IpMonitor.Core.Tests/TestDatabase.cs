using IpMonitor.Core.Data;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace IpMonitor.Core.Tests;

/// <summary>Database SQLite vero in un file temporaneo, migrato all'avvio e cancellato alla fine.</summary>
public sealed class TestDatabase : IAsyncDisposable
{
    private readonly string _directory;

    private TestDatabase(string directory)
    {
        _directory = directory;
        ConnectionString = new SqliteConnectionStringBuilder { DataSource = Path.Combine(directory, "test.db") }.ToString();
    }

    public string ConnectionString { get; }

    public static async Task<TestDatabase> CreateAsync()
    {
        var directory = Path.Combine(Path.GetTempPath(), "ipmonitor-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        var database = new TestDatabase(directory);
        await using var db = database.CreateContext();
        await db.Database.MigrateAsync(TestContext.Current.CancellationToken);
        return database;
    }

    public IpMonitorDbContext CreateContext(params IInterceptor[] interceptors) =>
        new(new DbContextOptionsBuilder<IpMonitorDbContext>().UseIpMonitorSqlite(ConnectionString).AddInterceptors(interceptors).Options);

    public ValueTask DisposeAsync()
    {
        SqliteConnection.ClearAllPools();
        try
        {
            Directory.Delete(_directory, recursive: true);
        }
        catch (IOException)
        {
            // Un file ancora aperto non deve far fallire il test: la cartella temporanea verrà ripulita dal sistema.
        }

        return ValueTask.CompletedTask;
    }
}
