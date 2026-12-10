using IpMonitor.Core.Data;
using Microsoft.EntityFrameworkCore;

namespace IpMonitor.Core.Scanning;

public static class ScanRunMaintenance
{
    /// <summary>All'avvio: i cicli senza fine sono stati interrotti da un arresto del servizio.</summary>
    public static Task<int> MarkInterruptedAsync(IpMonitorDbContext db, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(db);
        return db.ScanRuns.Where(r => r.Fine == null && r.Esito == null)
            .ExecuteUpdateAsync(s => s.SetProperty(r => r.Esito, ScanOutcome.Interrotto), cancellationToken);
    }
}
