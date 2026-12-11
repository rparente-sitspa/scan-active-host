using IpMonitor.Core.Data;
using IpMonitor.Core.Settings;
using Microsoft.Extensions.DependencyInjection;

namespace IpMonitor.Core.Scanning;

/// <summary>Quello che serve allo scheduler, separato per poterlo provare senza database.</summary>
public interface IScanRunner
{
    Task MarkInterruptedAsync(CancellationToken cancellationToken);

    /// <summary>Un ciclo sulle reti indicate, se ancora attive, oppure con null su tutte le reti attive.</summary>
    Task RunCycleAsync(IReadOnlyCollection<int>? networkIds, CancellationToken cancellationToken);

    Task<TimeSpan> GetIntervalAsync(CancellationToken cancellationToken);
}

/// <summary>Ogni operazione in un proprio scope, con un DbContext nuovo.</summary>
public sealed class ScopedScanRunner(IServiceScopeFactory scopes) : IScanRunner
{
    public async Task MarkInterruptedAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<IpMonitorDbContext>();
        await ScanRunMaintenance.MarkInterruptedAsync(db, cancellationToken).ConfigureAwait(false);
    }

    public async Task RunCycleAsync(IReadOnlyCollection<int>? networkIds, CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<ScanCycle>().RunAsync(networkIds, cancellationToken).ConfigureAwait(false);
    }

    public async Task<TimeSpan> GetIntervalAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        var settings = await scope.ServiceProvider.GetRequiredService<SettingsService>().LoadAsync(cancellationToken).ConfigureAwait(false);
        return TimeSpan.FromMinutes(settings.IntervalMinutes);
    }
}
