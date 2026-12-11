using IpMonitor.Core.Data;
using IpMonitor.Core.Metrics;
using IpMonitor.Core.Networking;
using IpMonitor.Core.Settings;
using Microsoft.Extensions.Time.Testing;

namespace IpMonitor.Core.Tests.Metrics;

public class MetricsServiceTests
{
    private static readonly TimeZoneInfo s_fuso = TimeZoneInfo.CreateCustomTimeZone("Test+1", TimeSpan.FromHours(1), "Test+1", "Test+1");
    private static readonly DateOnly s_oggi = new(2026, 12, 10);

    [Fact]
    public async Task Carica_le_metriche_di_tutti_gli_ip_come_il_calcolatore()
    {
        await using var database = await TestDatabase.CreateAsync();
        var adesso = new DateTimeOffset(2026, 12, 10, 12, 0, 0, TimeSpan.Zero);
        var righePerIp = new Dictionary<string, List<(int Giorno, int Scansioni, int Risposte)>>
        {
            ["10.100.2.1"] = [.. Enumerable.Range(0, 40).Select(i => (i, 24, 24))], // server, con giorni fuori finestra
            ["10.100.2.2"] = [.. Enumerable.Range(0, 30).Select(i => (i, 24, i % 2 == 0 ? 4 : 0))], // giorni alterni
            ["10.100.2.3"] = [.. Enumerable.Range(35, 10).Select(i => (i, 24, 0))], // solo fuori finestra
            ["10.100.2.4"] = [], // mai scansionato
        };

        await using (var db = database.CreateContext())
        {
            var rete = new Network { Nome = "Uffici", Cidr = "10.100.2.0/24", CreataIl = adesso.UtcDateTime };
            db.Networks.Add(rete);
            await db.SaveChangesAsync(TestContext.Current.CancellationToken);

            foreach (var (indirizzo, righe) in righePerIp)
            {
                var visto = righe.Any(r => r.Risposte > 0) ? adesso.UtcDateTime.AddDays(-righe.Where(r => r.Risposte > 0).Min(r => r.Giorno)) : (DateTime?)null;
                var ip = new IpAddress { NetworkId = rete.Id, Indirizzo = indirizzo, IndirizzoNum = Ipv4.Parse(indirizzo), PrimoVisto = visto?.AddDays(-50), UltimoVisto = visto };
                db.IpAddresses.Add(ip);
                await db.SaveChangesAsync(TestContext.Current.CancellationToken);
                db.DailyPresence.AddRange(righe.Select(r => new DailyPresence { IpId = ip.Id, Data = s_oggi.AddDays(-r.Giorno), Scansioni = r.Scansioni, Risposte = r.Risposte }));
            }

            await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        await using var letto = database.CreateContext();
        var metriche = await new MetricsService(letto, new FakeTimeProvider(adesso), s_fuso).LoadAllAsync(windowDays: 30, TestContext.Current.CancellationToken);

        Assert.Equal(4, metriche.Count);
        foreach (var ip in letto.IpAddresses)
        {
            var nellaFinestra = righePerIp[ip.Indirizzo].Where(r => r.Giorno < 30).Select(r => (r.Scansioni, r.Risposte));
            var attese = MetricsCalculator.Calculate(ip.PrimoVisto, ip.UltimoVisto, PresenceTotals.From(nellaFinestra), s_oggi, s_fuso);
            Assert.Equal(attese, metriche[ip.Id]);
        }

        var server = metriche[letto.IpAddresses.Single(i => i.Indirizzo == "10.100.2.1").Id];
        Assert.Equal((30, 30, 100.0), (server.PresenceDays, server.ScannedDays, server.ResponseRatePercent));
        Assert.Null(metriche[letto.IpAddresses.Single(i => i.Indirizzo == "10.100.2.3").Id].ResponseRatePercent);
    }

    [Fact]
    public async Task Ogni_rete_ha_la_sua_finestra()
    {
        await using var database = await TestDatabase.CreateAsync();
        var adesso = new DateTimeOffset(2026, 12, 10, 12, 0, 0, TimeSpan.Zero);
        int uffici, server;
        await using (var db = database.CreateContext())
        {
            var reteUffici = new Network { Nome = "Uffici", Cidr = "10.100.2.0/24", CreataIl = adesso.UtcDateTime };
            var reteServer = new Network { Nome = "Server", Cidr = "10.100.9.0/24", CreataIl = adesso.UtcDateTime };
            db.Networks.AddRange(reteUffici, reteServer);
            await db.SaveChangesAsync(TestContext.Current.CancellationToken);
            (uffici, server) = (reteUffici.Id, reteServer.Id);

            foreach (var (rete, indirizzo) in new[] { (reteUffici, "10.100.2.1"), (reteServer, "10.100.9.1") })
            {
                var ip = new IpAddress { NetworkId = rete.Id, Indirizzo = indirizzo, IndirizzoNum = Ipv4.Parse(indirizzo), PrimoVisto = adesso.UtcDateTime.AddDays(-60), UltimoVisto = adesso.UtcDateTime };
                db.IpAddresses.Add(ip);
                await db.SaveChangesAsync(TestContext.Current.CancellationToken);
                db.DailyPresence.AddRange(Enumerable.Range(0, 40).Select(g => new DailyPresence { IpId = ip.Id, Data = s_oggi.AddDays(-g), Scansioni = 24, Risposte = 24 }));
            }

            await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        await using var letto = database.CreateContext();
        var metriche = await new MetricsService(letto, new FakeTimeProvider(adesso), s_fuso)
            .LoadAllAsync(new Dictionary<int, int> { [uffici] = 30, [server] = 7 }, TestContext.Current.CancellationToken);

        var ipUffici = letto.IpAddresses.Single(i => i.Indirizzo == "10.100.2.1").Id;
        var ipServer = letto.IpAddresses.Single(i => i.Indirizzo == "10.100.9.1").Id;
        Assert.Equal((30, 30), (metriche[ipUffici].PresenceDays, metriche[ipUffici].ScannedDays));
        Assert.Equal((7, 7), (metriche[ipServer].PresenceDays, metriche[ipServer].ScannedDays));
    }

    [Fact]
    public async Task Senza_finestra_indicata_usa_quella_delle_impostazioni()
    {
        await using var database = await TestDatabase.CreateAsync();
        await using var db = database.CreateContext();
        await new SettingsService(db).SaveAsync(new ScanSettings { MetricsWindowDays = 7 }, TestContext.Current.CancellationToken);

        var service = new MetricsService(db, new FakeTimeProvider(new DateTimeOffset(2026, 12, 10, 12, 0, 0, TimeSpan.Zero)), s_fuso);

        Assert.Equal(7, await service.GetWindowDaysAsync(TestContext.Current.CancellationToken));
    }
}
