using IpMonitor.Core.Data;
using IpMonitor.Core.Inventory;
using IpMonitor.Core.Metrics;
using IpMonitor.Core.Networking;
using IpMonitor.Core.Probing;
using IpMonitor.Core.Scanning;
using IpMonitor.Core.Settings;
using IpMonitor.Core.Users;
using IpMonitor.Core.Web;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace IpMonitor.Core;

/// <summary>Una rete da creare al primo avvio in sviluppo (appsettings.Development.json).</summary>
public sealed record SeedNetwork(string Nome, string Cidr, string? Descrizione = null);

public static partial class IpMonitorServices
{
    /// <summary>Registra database, sonde di rete, ciclo di scansione e scheduler.</summary>
    public static IServiceCollection AddIpMonitorCore(this IServiceCollection services, string connectionString)
    {
        services.AddDbContext<IpMonitorDbContext>(o => o.UseIpMonitorSqlite(connectionString));
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton(TimeZoneInfo.Local);
        services.AddSingleton<ServerTime>();

        services.AddSingleton<IPinger, IcmpPinger>();
        services.AddSingleton<IReverseDnsResolver, DnsClientReverseResolver>();
        services.AddSingleton<IArpTable, WindowsArpTable>();
        services.AddSingleton<ILocalInterfaces, LocalInterfaces>();

        services.AddSingleton(new PasswordHashingOptions());
        services.AddSingleton<PasswordHasher>();
        services.AddSingleton(new DataDirectory(DataDirectoryOf(connectionString)));
        services.AddScoped<UserService>();

        services.AddScoped<SettingsService>();
        services.AddScoped<NetworkService>();
        services.AddScoped<ScanCycle>();
        services.AddScoped<ScanHistoryService>();
        services.AddScoped<MetricsService>();
        services.AddScoped<IpListService>();
        services.AddScoped<SummaryService>();
        services.AddScoped<HomeNetworksService>();
        services.AddScoped<IpStatusService>();
        services.AddScoped<IpDetailService>();

        // Lo scheduler è anche un singleton, così l'interfaccia web potrà chiedergli "Scansiona ora".
        services.AddSingleton<IScanRunner, ScopedScanRunner>();
        services.AddSingleton<ScanScheduler>();
        services.AddSingleton<IScanControl>(sp => sp.GetRequiredService<ScanScheduler>());
        services.AddHostedService(sp => sp.GetRequiredService<ScanScheduler>());
        return services;
    }

    /// <summary>
    /// Percorso del database: se relativo, rispetto alla cartella dell'applicazione (un servizio Windows
    /// parte con la cartella corrente in System32). Crea la cartella se manca.
    /// </summary>
    public static string ResolveConnectionString(string connectionString, string contentRoot)
    {
        var builder = new SqliteConnectionStringBuilder(connectionString);
        if (!Path.IsPathRooted(builder.DataSource) && builder.DataSource != ":memory:")
        {
            builder.DataSource = Path.GetFullPath(Path.Combine(contentRoot, builder.DataSource));
        }

        if (Path.GetDirectoryName(builder.DataSource) is { Length: > 0 } directory)
        {
            Directory.CreateDirectory(directory);
        }

        return builder.ToString();
    }

    /// <summary>La cartella del file del database.</summary>
    public static string DataDirectoryOf(string connectionString) =>
        Path.GetDirectoryName(Path.GetFullPath(new SqliteConnectionStringBuilder(connectionString).DataSource)) ?? AppContext.BaseDirectory;

    /// <summary>Applica le migrazioni, scrive le impostazioni predefinite e, se indicate, crea le reti di prova.</summary>
    public static async Task InitializeIpMonitorAsync(this IServiceProvider services, IEnumerable<SeedNetwork>? seedNetworks, CancellationToken cancellationToken = default)
    {
        await using var scope = services.CreateAsyncScope();
        var provider = scope.ServiceProvider;
        var db = provider.GetRequiredService<IpMonitorDbContext>();
        var logger = provider.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(IpMonitorServices));

        await db.Database.MigrateAsync(cancellationToken).ConfigureAwait(false);
        await provider.GetRequiredService<SettingsService>().EnsureDefaultsAsync(cancellationToken).ConfigureAwait(false);

        // Primo avvio: "admin" con una password casuale, da cambiare al primo accesso (design D9).
        if (await provider.GetRequiredService<UserService>().EnsureInitialAdminAsync(cancellationToken).ConfigureAwait(false) is { } password)
        {
            LogInitialAdmin(logger, UserService.InitialAdminName, Path.Combine(provider.GetRequiredService<DataDirectory>().Path, UserService.InitialPasswordFileName), password);
        }

        var seeds = seedNetworks?.ToList() ?? [];
        if (seeds.Count > 0 && !await db.Networks.AnyAsync(cancellationToken).ConfigureAwait(false))
        {
            var networks = provider.GetRequiredService<NetworkService>();
            foreach (var seed in seeds)
            {
                await networks.AddAsync(seed.Nome, seed.Cidr, seed.Descrizione, cancellationToken).ConfigureAwait(false);
                LogSeedNetwork(logger, seed.Nome, seed.Cidr);
            }
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Creato l'utente {Utente}: la password, da cambiare al primo accesso, è anche nel file {File}. Password iniziale: {Password}")]
    private static partial void LogInitialAdmin(ILogger logger, string utente, string file, string password);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Creata la rete di prova {Nome} ({Cidr})")]
    private static partial void LogSeedNetwork(ILogger logger, string nome, string cidr);
}
