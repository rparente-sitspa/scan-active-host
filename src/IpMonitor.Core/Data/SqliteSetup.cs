using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace IpMonitor.Core.Data;

public static class SqliteSetup
{
    /// <summary>SQLite con journal WAL (letture del sito in parallelo alle scritture dello scanner) e attesa sui blocchi.</summary>
    public static DbContextOptionsBuilder UseIpMonitorSqlite(this DbContextOptionsBuilder builder, string connectionString)
    {
        ArgumentNullException.ThrowIfNull(builder);
        return builder.UseSqlite(connectionString).AddInterceptors(SqlitePragmaInterceptor.Instance);
    }

    public static DbContextOptionsBuilder<T> UseIpMonitorSqlite<T>(this DbContextOptionsBuilder<T> builder, string connectionString)
        where T : DbContext
    {
        UseIpMonitorSqlite((DbContextOptionsBuilder)builder, connectionString);
        return builder;
    }
}

internal sealed class SqlitePragmaInterceptor : DbConnectionInterceptor
{
    public static readonly SqlitePragmaInterceptor Instance = new();

    private const string Pragmas = "PRAGMA journal_mode = WAL; PRAGMA busy_timeout = 5000; PRAGMA foreign_keys = ON;";

    public override void ConnectionOpened(DbConnection connection, ConnectionEndEventData eventData)
    {
        using var command = connection.CreateCommand();
        command.CommandText = Pragmas;
        command.ExecuteNonQuery();
    }

    public override async Task ConnectionOpenedAsync(DbConnection connection, ConnectionEndEventData eventData, CancellationToken cancellationToken = default)
    {
        var command = connection.CreateCommand();
        await using (command.ConfigureAwait(false))
        {
            command.CommandText = Pragmas;
            await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
        }
    }
}

/// <summary>Usato solo da <c>dotnet ef</c> per creare le migrazioni.</summary>
internal sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<IpMonitorDbContext>
{
    public IpMonitorDbContext CreateDbContext(string[] args) =>
        new(new DbContextOptionsBuilder<IpMonitorDbContext>().UseIpMonitorSqlite("Data Source=design-time.db").Options);
}
