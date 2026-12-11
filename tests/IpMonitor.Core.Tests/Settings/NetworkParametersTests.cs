using IpMonitor.Core.Data;
using IpMonitor.Core.Networking;
using IpMonitor.Core.Settings;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Time.Testing;

namespace IpMonitor.Core.Tests.Settings;

/// <summary>Parametri propri delle reti e parametri effettivi (spec scansione, design D19).</summary>
public sealed class NetworkParametersTests : IAsyncLifetime
{
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 12, 10, 9, 0, 0, TimeSpan.Zero));
    private TestDatabase _database = null!;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync() => _database = await TestDatabase.CreateAsync();

    public ValueTask DisposeAsync() => _database.DisposeAsync();

    private async Task<Network> AggiungiAsync(string nome, string cidr, NetworkParameters? parametri = null)
    {
        await using var db = _database.CreateContext();
        return await new NetworkService(db, _time).AddAsync(nome, cidr, null, parametri ?? NetworkParameters.None, Ct);
    }

    private async Task<Dictionary<int, ScanSettings>> EffettiviAsync()
    {
        await using var db = _database.CreateContext();
        return await new SettingsService(db).LoadForNetworksAsync(Ct);
    }

    private async Task SalvaPredefinitiAsync(ScanSettings predefiniti)
    {
        await using var db = _database.CreateContext();
        await new SettingsService(db).SaveAsync(predefiniti, Ct);
    }

    [Fact]
    public async Task Una_rete_senza_valori_propri_usa_tutti_i_predefiniti()
    {
        var predefiniti = new ScanSettings { IntervalMinutes = 30, DnsServer = "10.100.1.10", MetricsWindowDays = 14 };
        await SalvaPredefinitiAsync(predefiniti);
        var uffici = await AggiungiAsync("Uffici", "10.100.2.0/24");

        Assert.Equal(predefiniti, (await EffettiviAsync())[uffici.Id]);
    }

    [Fact]
    public async Task Un_valore_proprio_prende_il_posto_del_predefinito()
    {
        var server = await AggiungiAsync(
            "Server",
            "10.100.3.0/24",
            new NetworkParameters { IntervalMinutes = 15, Parallelism = 8, TimeoutMs = 3000, Attempts = 4, DnsServer = "10.100.9.10", RetentionDays = 30, MetricsWindowDays = 7 });
        var uffici = await AggiungiAsync("Uffici", "10.100.2.0/24");

        var effettivi = await EffettiviAsync();

        Assert.Equal(
            new ScanSettings { IntervalMinutes = 15, Parallelism = 8, TimeoutMs = 3000, Attempts = 4, DnsServer = "10.100.9.10", RetentionDays = 30, MetricsWindowDays = 7 },
            effettivi[server.Id]);
        Assert.Equal(new ScanSettings(), effettivi[uffici.Id]);
    }

    [Fact]
    public async Task Un_predefinito_modificato_arriva_alle_reti_senza_valore_proprio()
    {
        var uffici = await AggiungiAsync("Uffici", "10.100.2.0/24");
        var remota = await AggiungiAsync("Remota", "10.100.3.0/24", new NetworkParameters { TimeoutMs = 3000 });

        await SalvaPredefinitiAsync(new ScanSettings { TimeoutMs = 2000 });
        var effettivi = await EffettiviAsync();

        Assert.Equal(2000, effettivi[uffici.Id].TimeoutMs);
        Assert.Equal(3000, effettivi[remota.Id].TimeoutMs);
    }

    [Fact]
    public async Task La_modifica_salva_e_toglie_i_valori_propri()
    {
        var server = await AggiungiAsync("Server", "10.100.3.0/24", new NetworkParameters { IntervalMinutes = 15, DnsServer = "10.100.9.10" });

        await using (var db = _database.CreateContext())
        {
            await new NetworkService(db, _time).UpdateAsync(server.Id, "Server", "10.100.3.0/24", null, new NetworkParameters { Attempts = 3 }, Ct);
        }

        await using var lettura = _database.CreateContext();
        var salvata = await lettura.Networks.SingleAsync(n => n.Id == server.Id, Ct);
        Assert.Equal(new NetworkParameters { Attempts = 3 }, NetworkParameters.Of(salvata));
    }

    [Fact]
    public async Task La_modifica_senza_parametri_li_lascia_com_erano()
    {
        var server = await AggiungiAsync("Server", "10.100.3.0/24", new NetworkParameters { IntervalMinutes = 15 });

        await using (var db = _database.CreateContext())
        {
            await new NetworkService(db, _time).UpdateAsync(server.Id, "Server A", "10.100.3.0/24", null, Ct);
        }

        Assert.Equal(15, (await EffettiviAsync())[server.Id].IntervalMinutes);
    }

    [Theory]
    [InlineData(nameof(NetworkParameters.IntervalMinutes), 4, SettingKeys.IntervalMinutes)]
    [InlineData(nameof(NetworkParameters.Parallelism), 257, SettingKeys.Parallelism)]
    [InlineData(nameof(NetworkParameters.TimeoutMs), 99, SettingKeys.TimeoutMs)]
    [InlineData(nameof(NetworkParameters.Attempts), 9, SettingKeys.Attempts)]
    [InlineData(nameof(NetworkParameters.RetentionDays), 29, SettingKeys.RetentionDays)]
    [InlineData(nameof(NetworkParameters.MetricsWindowDays), 366, SettingKeys.MetricsWindowDays)]
    public async Task Un_valore_fuori_intervallo_viene_rifiutato_senza_salvare_nulla(string campo, int valore, string chiave)
    {
        var parametri = campo switch
        {
            nameof(NetworkParameters.IntervalMinutes) => new NetworkParameters { IntervalMinutes = valore },
            nameof(NetworkParameters.Parallelism) => new NetworkParameters { Parallelism = valore },
            nameof(NetworkParameters.TimeoutMs) => new NetworkParameters { TimeoutMs = valore },
            nameof(NetworkParameters.Attempts) => new NetworkParameters { Attempts = valore },
            nameof(NetworkParameters.RetentionDays) => new NetworkParameters { RetentionDays = valore },
            _ => new NetworkParameters { MetricsWindowDays = valore },
        };

        var errore = await Assert.ThrowsAsync<NetworkValidationException>(() => AggiungiAsync("Uffici", "10.100.2.0/24", parametri));

        Assert.Contains(chiave, errore.ParameterErrors.Keys);
        await using var db = _database.CreateContext();
        Assert.Equal(0, await db.Networks.CountAsync(Ct));
    }

    [Fact]
    public async Task Un_server_dns_non_valido_viene_rifiutato_anche_in_modifica()
    {
        var server = await AggiungiAsync("Server", "10.100.3.0/24", new NetworkParameters { Attempts = 3 });

        await using var db = _database.CreateContext();
        var errore = await Assert.ThrowsAsync<NetworkValidationException>(
            () => new NetworkService(db, _time).UpdateAsync(server.Id, "Server A", "10.100.3.0/24", null, new NetworkParameters { DnsServer = "dns.sit.local" }, Ct));

        Assert.Equal([SettingKeys.DnsServer], errore.ParameterErrors.Keys);
        await using var lettura = _database.CreateContext();
        var salvata = await lettura.Networks.SingleAsync(n => n.Id == server.Id, Ct);
        Assert.Equal(("Server", 3, null), (salvata.Nome, salvata.Tentativi, salvata.ServerDns));
    }

    [Fact]
    public void Un_parametro_senza_valore_proprio_non_compare_tra_quelli_della_rete()
    {
        var rete = new Network { Nome = "Uffici", Cidr = "10.100.2.0/24", IntervalloMinuti = 15 };

        Assert.Equal(new NetworkParameters { IntervalMinutes = 15 }, NetworkParameters.Of(rete));
        Assert.False(NetworkParameters.None.HasAny);
        Assert.True(NetworkParameters.Of(rete).HasAny);
    }
}
