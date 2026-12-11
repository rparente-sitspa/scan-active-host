using IpMonitor.Core.Data;
using IpMonitor.Core.Scanning;
using Microsoft.EntityFrameworkCore;

namespace IpMonitor.Core.Tests.Scanning;

public class ScanRunMaintenanceTests
{
    [Fact]
    public async Task I_cicli_rimasti_aperti_diventano_interrotti()
    {
        await using var database = await TestDatabase.CreateAsync();
        var inizio = new DateTime(2026, 12, 10, 9, 0, 0, DateTimeKind.Utc);
        await using (var db = database.CreateContext())
        {
            db.ScanRuns.Add(new ScanRun { Inizio = inizio, Fine = inizio.AddMinutes(1), Esito = ScanOutcome.Ok });
            db.ScanRuns.Add(new ScanRun { Inizio = inizio.AddHours(1) });
            await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        await using (var db = database.CreateContext())
        {
            Assert.Equal(1, await ScanRunMaintenance.MarkInterruptedAsync(db, TestContext.Current.CancellationToken));
        }

        await using var letto = database.CreateContext();
        var cicli = await letto.ScanRuns.OrderBy(r => r.Inizio).ToListAsync(TestContext.Current.CancellationToken);
        Assert.Equal(ScanOutcome.Ok, cicli[0].Esito);
        Assert.Equal(ScanOutcome.Interrotto, cicli[1].Esito);
    }
}
