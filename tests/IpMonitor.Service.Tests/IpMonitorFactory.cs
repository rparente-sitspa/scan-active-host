using IpMonitor.Core.Data;
using IpMonitor.Core.Probing;
using IpMonitor.Core.Scanning;
using IpMonitor.Core.Tests;
using IpMonitor.Core.Tests.Scanning;
using IpMonitor.Core.Users;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Time.Testing;

namespace IpMonitor.Service.Tests;

/// <summary>
/// Il sito completo su un database temporaneo, con sonde finte, nessuna scansione vera,
/// orologio controllato dal test e fuso di Roma.
/// </summary>
public sealed class IpMonitorFactory : WebApplicationFactory<Program>
{
    public static readonly TimeZoneInfo Fuso = TimeZoneInfo.FindSystemTimeZoneById("Europe/Rome");

    private readonly TestDatabase _database;

    private IpMonitorFactory(TestDatabase database)
    {
        _database = database;
    }

    public FakeTimeProvider Time { get; } = new(new DateTimeOffset(2026, 12, 10, 9, 0, 0, TimeSpan.Zero));

    public FakeScanControl Scansione { get; } = new();

    public static async Task<IpMonitorFactory> CreateAsync() => new(await TestDatabase.CreateAsync());

    /// <summary>Un DbContext sul database del sito, per preparare i dati o controllarli.</summary>
    public IpMonitorDbContext CreateContext() => _database.CreateContext();

    /// <summary>La cartella del database, dove il servizio scrive il file con la password iniziale.</summary>
    public string DataDirectory => Path.GetDirectoryName(new Microsoft.Data.Sqlite.SqliteConnectionStringBuilder(_database.ConnectionString).DataSource)!;

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        await _database.DisposeAsync();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:IpMonitor", _database.ConnectionString);
        builder.ConfigureServices(services =>
        {
            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(Time);
            services.RemoveAll<TimeZoneInfo>();
            services.AddSingleton(Fuso);

            // Password: poche iterazioni, altrimenti ogni login dei test costerebbe mezzo secondo.
            services.RemoveAll<PasswordHashingOptions>();
            services.AddSingleton(new PasswordHashingOptions { Iterations = 1_000 });

            services.RemoveAll<IPinger>();
            services.AddSingleton<IPinger, FakePinger>();
            services.RemoveAll<IReverseDnsResolver>();
            services.AddSingleton<IReverseDnsResolver, FakeDns>();
            services.RemoveAll<IArpTable>();
            services.AddSingleton<IArpTable, FakeArp>();
            services.RemoveAll<ILocalInterfaces>();
            services.AddSingleton<ILocalInterfaces, FakeInterfaces>();

            // Lo scheduler resta, ma non fa niente: le pagine parlano con uno finto.
            services.RemoveAll<IScanRunner>();
            services.AddSingleton<IScanRunner, NoScanRunner>();
            services.RemoveAll<IScanControl>();
            services.AddSingleton<IScanControl>(Scansione);
        });
    }

    private sealed class NoScanRunner : IScanRunner
    {
        public Task MarkInterruptedAsync(CancellationToken cancellationToken) => Task.CompletedTask;

        public Task RunCycleAsync(IReadOnlyCollection<int>? networkIds, CancellationToken cancellationToken) => Task.CompletedTask;

        public Task<IReadOnlyDictionary<int, TimeSpan>> GetIntervalsAsync(CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyDictionary<int, TimeSpan>>(new Dictionary<int, TimeSpan>());
    }
}

/// <summary>Scheduler finto: registra le richieste e simula un ciclo in corso.</summary>
public sealed class FakeScanControl : IScanControl
{
    public bool IsRunning { get; set; }

    public int Richieste => Reti.Count;

    /// <summary>Le reti di ogni richiesta accettata: null per tutte le reti attive.</summary>
    public List<int[]?> Reti { get; } = [];

    public ScanRequestResult RequestImmediateScan(IReadOnlyCollection<int>? networkIds)
    {
        if (IsRunning)
        {
            return ScanRequestResult.AlreadyRunning;
        }

        Reti.Add(networkIds?.Order().ToArray());
        return ScanRequestResult.Accepted;
    }

    public async Task<bool> TryRunExclusiveAsync(Func<CancellationToken, Task> action, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(action);
        if (IsRunning)
        {
            return false;
        }

        await action(cancellationToken);
        return true;
    }
}
