using System.Diagnostics;
using IpMonitor.Core.Data;
using IpMonitor.Core.Inventory;
using IpMonitor.Core.Networking;
using Microsoft.Data.Sqlite;

namespace IpMonitor.Core.Tests.Inventory;

/// <summary>Spec elenco-ip, tempo di risposta: 1.000 IP con 180 giorni di storico, sotto i 2 secondi.</summary>
[Trait("Categoria", "Prestazioni")]
public class IpListPerformanceTests
{
    private static readonly TimeSpan s_limite = TimeSpan.FromSeconds(2);

    [Fact]
    public async Task Elenco_filtri_e_csv_con_mille_ip_e_180_giorni_rispondono_in_meno_di_2_secondi()
    {
        await using var s = await Scenario.CreateAsync();
        await RiempiAsync(s);

        var senzaFiltri = await CronometraAsync(s, string.Empty);
        var filtrato = await CronometraAsync(s, "rete=1&rete=2&visto=oltre&giorni=30&presenza_sotto=10&q=pc&nome_duplicato=1&stato=nessuno&ordina=giorni_fa&verso=desc");

        var orologio = Stopwatch.StartNew();
        await using (var db = s.Database.CreateContext())
        {
            var risultato = await s.Elenco(db).LoadAsync(IpListFilter.Empty, TestContext.Current.CancellationToken);
            Assert.Equal(1000, risultato.Rows.Count);
            Assert.NotEmpty(IpListColumns.ToCsv(risultato.Rows, Scenario.OraFerma));
        }

        Assert.True(senzaFiltri < s_limite, $"Elenco senza filtri: {senzaFiltri}");
        Assert.True(filtrato < s_limite, $"Elenco filtrato: {filtrato}");
        Assert.True(orologio.Elapsed < s_limite, $"Esportazione CSV: {orologio.Elapsed}");
    }

    private static async Task<TimeSpan> CronometraAsync(Scenario s, string query)
    {
        var orologio = Stopwatch.StartNew();
        await using var db = s.Database.CreateContext();
        await s.Elenco(db).LoadAsync(Scenario.Filtro(query), TestContext.Current.CancellationToken);
        return orologio.Elapsed;
    }

    /// <summary>4 reti da 250 IP; ogni IP ha 180 giorni di presenza, con un IP su 5 sparito da 60 giorni.</summary>
    private static async Task RiempiAsync(Scenario s)
    {
        var ct = TestContext.Current.CancellationToken;
        var ipIds = new List<int>();
        for (var rete = 1; rete <= 4; rete++)
        {
            var reteId = await s.ReteAsync($"Rete {rete}", $"10.100.{rete}.0/24");
            await using var db = s.Database.CreateContext();
            var ips = Enumerable.Range(1, 250).Select(n => new IpAddress
            {
                NetworkId = reteId,
                Indirizzo = $"10.100.{rete}.{n}",
                IndirizzoNum = Ipv4.Parse($"10.100.{rete}.{n}"),
                UltimoVisto = Scenario.Adesso.UtcDateTime.AddDays(n % 5 == 0 ? -60 : -(n % 3)),
                PrimoVisto = Scenario.Adesso.UtcDateTime.AddDays(-200),
                HostnameCorrente = n % 7 == 0 ? null : $"pc-{n % 200:000}.sit.local",
                Mac = $"00-11-22-33-{rete:X2}-{n:X2}",
            }).ToList();
            db.IpAddresses.AddRange(ips);
            await db.SaveChangesAsync(ct);
            ipIds.AddRange(ips.Select(i => i.Id));
        }

        await using var connessione = new SqliteConnection(s.Database.ConnectionString);
        await connessione.OpenAsync(ct);
        await using var transazione = (SqliteTransaction)await connessione.BeginTransactionAsync(ct);
        await using var comando = connessione.CreateCommand();
        comando.CommandText = "INSERT INTO daily_presence (ip_id, data, scansioni, risposte) VALUES ($ip, $data, 24, $risposte)";
        var ip = comando.Parameters.Add("$ip", SqliteType.Integer);
        var data = comando.Parameters.Add("$data", SqliteType.Text);
        var risposte = comando.Parameters.Add("$risposte", SqliteType.Integer);
        foreach (var id in ipIds)
        {
            for (var giorno = 0; giorno < 180; giorno++)
            {
                ip.Value = id;
                data.Value = Scenario.Oggi.AddDays(-giorno).ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
                risposte.Value = (id + giorno) % 4 == 0 ? 0 : 20;
                await comando.ExecuteNonQueryAsync(ct);
            }
        }

        await transazione.CommitAsync(ct);
    }
}
