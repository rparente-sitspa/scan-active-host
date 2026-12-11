using Microsoft.EntityFrameworkCore;

namespace IpMonitor.Core.Tests.Data;

public class SchemaTests
{
    private static async Task<List<string>> QueryStringsAsync(TestDatabase database, string sql)
    {
        await using var db = database.CreateContext();
        return await db.Database.SqlQueryRaw<string>(sql).ToListAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task La_migrazione_crea_le_nove_tabelle()
    {
        await using var database = await TestDatabase.CreateAsync();

        var tabelle = await QueryStringsAsync(database,
            "SELECT name AS Value FROM sqlite_master WHERE type = 'table' AND name NOT LIKE 'sqlite_%' AND name NOT LIKE '__EF%'");

        Assert.Equivalent(
            new[] { "networks", "ip_addresses", "scan_runs", "ping_samples", "daily_presence", "hostname_history", "settings", "users", "ip_status", "user_home_networks", "scan_run_networks" },
            tabelle);
    }

    [Theory]
    [InlineData("networks", new[] { "id", "nome", "cidr", "descrizione", "attiva", "collegata_al_server", "creata_il", "intervallo_minuti", "parallelismo", "timeout_ms", "tentativi", "server_dns", "conservazione_giorni", "finestra_metriche_giorni" })]
    [InlineData("ip_addresses", new[] { "id", "network_id", "indirizzo", "indirizzo_num", "primo_visto", "ultimo_visto", "ultimo_rtt_ms", "hostname_corrente", "mac", "mac_visto_il" })]
    [InlineData("scan_runs", new[] { "id", "inizio", "fine", "esito", "ip_controllati", "ip_attivi" })]
    [InlineData("ping_samples", new[] { "scan_run_id", "ip_id", "riuscito", "rtt_ms" })]
    [InlineData("daily_presence", new[] { "ip_id", "data", "scansioni", "risposte" })]
    [InlineData("hostname_history", new[] { "id", "ip_id", "hostname", "visto_dal", "visto_fino_al" })]
    [InlineData("settings", new[] { "chiave", "valore" })]
    [InlineData("users", new[] { "id", "utente", "utente_normalizzato", "hash_password", "ruolo", "attivo", "deve_cambiare_password", "tentativi_falliti", "bloccato_fino_al", "security_stamp", "creato_il" })]
    [InlineData("ip_status", new[] { "ip_id", "stato", "nota", "modificato_da", "modificato_il", "nome" })]
    [InlineData("user_home_networks", new[] { "user_id", "network_id" })]
    [InlineData("scan_run_networks", new[] { "scan_run_id", "network_id" })]
    public async Task Le_colonne_seguono_le_specifiche(string tabella, string[] colonne)
    {
        await using var database = await TestDatabase.CreateAsync();

        var trovate = await QueryStringsAsync(database, $"SELECT name AS Value FROM pragma_table_info('{tabella}')");

        Assert.Equivalent(colonne, trovate);
    }

    [Theory]
    [InlineData("ip_addresses", "indirizzo", true)]
    [InlineData("ip_addresses", "network_id", false)]
    [InlineData("ping_samples", "ip_id,scan_run_id", false)]
    [InlineData("hostname_history", "ip_id,visto_fino_al", false)]
    [InlineData("users", "utente_normalizzato", true)]
    public async Task Gli_indici_esistono(string tabella, string colonne, bool univoco)
    {
        await using var database = await TestDatabase.CreateAsync();
        await using var db = database.CreateContext();
        var connection = db.Database.GetDbConnection();
        await connection.OpenAsync(TestContext.Current.CancellationToken);

        var trovati = new List<(string Colonne, bool Univoco)>();
        await using (var command = connection.CreateCommand())
        {
            command.CommandText = $"SELECT name, \"unique\" FROM pragma_index_list('{tabella}')";
            await using var reader = await command.ExecuteReaderAsync(TestContext.Current.CancellationToken);
            var indici = new List<(string Nome, bool Univoco)>();
            while (await reader.ReadAsync(TestContext.Current.CancellationToken))
            {
                indici.Add((reader.GetString(0), reader.GetInt64(1) == 1));
            }

            foreach (var (nome, unico) in indici)
            {
                await using var info = connection.CreateCommand();
                info.CommandText = $"SELECT name FROM pragma_index_info('{nome}') ORDER BY seqno";
                await using var r = await info.ExecuteReaderAsync(TestContext.Current.CancellationToken);
                var nomi = new List<string>();
                while (await r.ReadAsync(TestContext.Current.CancellationToken))
                {
                    nomi.Add(r.GetString(0));
                }

                trovati.Add((string.Join(',', nomi), unico));
            }
        }

        Assert.Contains((colonne, univoco), trovati);
    }

    [Fact]
    public async Task Il_database_usa_il_journal_wal()
    {
        await using var database = await TestDatabase.CreateAsync();

        var modo = await QueryStringsAsync(database, "SELECT journal_mode AS Value FROM pragma_journal_mode");

        Assert.Equal("wal", Assert.Single(modo));
    }

    [Fact]
    public async Task Gli_orari_tornano_in_utc()
    {
        await using var database = await TestDatabase.CreateAsync();
        var adesso = new DateTime(2026, 12, 10, 9, 0, 0, DateTimeKind.Utc);
        await using (var db = database.CreateContext())
        {
            db.ScanRuns.Add(new() { Inizio = adesso });
            await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        await using var letto = database.CreateContext();
        var ciclo = await letto.ScanRuns.SingleAsync(TestContext.Current.CancellationToken);

        Assert.Equal(DateTimeKind.Utc, ciclo.Inizio.Kind);
        Assert.Equal(adesso, ciclo.Inizio);
    }

    [Fact]
    public async Task Lo_stato_di_un_ip_si_cancella_con_l_ip()
    {
        await using var database = await TestDatabase.CreateAsync();

        var chiavi = await QueryStringsAsync(database,
            "SELECT \"table\" || ':' || \"from\" || ':' || on_delete AS Value FROM pragma_foreign_key_list('ip_status')");
        var primaria = await QueryStringsAsync(database, "SELECT name AS Value FROM pragma_table_info('ip_status') WHERE pk > 0");

        Assert.Equal(["ip_addresses:ip_id:CASCADE"], chiavi);
        Assert.Equal(["ip_id"], primaria);
    }

    [Theory]
    [InlineData("user_home_networks", "user_id,network_id", new[] { "networks:network_id:CASCADE", "users:user_id:CASCADE" })]
    [InlineData("scan_run_networks", "scan_run_id,network_id", new[] { "networks:network_id:CASCADE", "scan_runs:scan_run_id:CASCADE" })]
    public async Task Le_tabelle_di_collegamento_hanno_chiave_composta_e_cascata(string tabella, string chiave, string[] esterne)
    {
        await using var database = await TestDatabase.CreateAsync();

        var chiavi = await QueryStringsAsync(database,
            $"SELECT \"table\" || ':' || \"from\" || ':' || on_delete AS Value FROM pragma_foreign_key_list('{tabella}')");
        var primaria = await QueryStringsAsync(database, $"SELECT name AS Value FROM pragma_table_info('{tabella}') WHERE pk > 0 ORDER BY pk");

        Assert.Equal(esterne, chiavi.Order(StringComparer.Ordinal));
        Assert.Equal(chiave.Split(','), primaria);
    }
}
