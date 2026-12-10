using IpMonitor.Core.Data;
using IpMonitor.Core.Networking;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Time.Testing;

namespace IpMonitor.Core.Tests.Networking;

public class NetworkServiceTests
{
    private static readonly DateTimeOffset s_adesso = new(2026, 12, 10, 9, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Aggiunge_una_rete_attiva_con_cidr_normalizzato_e_data()
    {
        await using var database = await TestDatabase.CreateAsync();
        await using var db = database.CreateContext();
        var service = new NetworkService(db, new FakeTimeProvider(s_adesso));

        var rete = await service.AddAsync("Uffici", "10.100.2.77/24", "Primo piano", TestContext.Current.CancellationToken);

        Assert.Equal("10.100.2.0/24", rete.Cidr);
        Assert.True(rete.Attiva);
        Assert.Equal(s_adesso.UtcDateTime, rete.CreataIl);
        Assert.Equal("Primo piano", rete.Descrizione);
    }

    [Fact]
    public async Task Rifiuta_una_rete_che_si_sovrappone_anche_se_disattivata()
    {
        await using var database = await TestDatabase.CreateAsync();
        await using var db = database.CreateContext();
        var service = new NetworkService(db, new FakeTimeProvider(s_adesso));
        var sede = await service.AddAsync("Sede", "10.100.0.0/22", null, TestContext.Current.CancellationToken);
        await service.SetActiveAsync(sede.Id, false, TestContext.Current.CancellationToken);

        await Assert.ThrowsAsync<NetworkValidationException>(
            () => service.AddAsync("Uffici", "10.100.2.0/24", null, TestContext.Current.CancellationToken));
        Assert.Equal(1, await db.Networks.CountAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Restringere_il_cidr_conserva_gli_ip_rimasti_fuori()
    {
        await using var database = await TestDatabase.CreateAsync();
        await using var db = database.CreateContext();
        var service = new NetworkService(db, new FakeTimeProvider(s_adesso));
        var rete = await service.AddAsync("Uffici", "10.100.2.0/23", null, TestContext.Current.CancellationToken);
        db.IpAddresses.Add(new IpAddress { NetworkId = rete.Id, Indirizzo = "10.100.3.10", IndirizzoNum = Ipv4.Parse("10.100.3.10"), UltimoVisto = s_adesso.UtcDateTime });
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);

        await service.UpdateAsync(rete.Id, "Uffici", "10.100.2.0/24", null, TestContext.Current.CancellationToken);

        var ip = await db.IpAddresses.SingleAsync(TestContext.Current.CancellationToken);
        Assert.Equal("10.100.3.10", ip.Indirizzo);
        Assert.Equal(s_adesso.UtcDateTime, ip.UltimoVisto);
        Assert.Equal("10.100.2.0/24", (await db.Networks.SingleAsync(TestContext.Current.CancellationToken)).Cidr);
    }

    [Fact]
    public async Task La_modifica_usa_le_stesse_regole_dell_aggiunta()
    {
        await using var database = await TestDatabase.CreateAsync();
        await using var db = database.CreateContext();
        var service = new NetworkService(db, new FakeTimeProvider(s_adesso));
        var rete = await service.AddAsync("Uffici", "10.100.2.0/24", null, TestContext.Current.CancellationToken);

        await Assert.ThrowsAsync<NetworkValidationException>(
            () => service.UpdateAsync(rete.Id, "Uffici", "10.0.0.0/16", null, TestContext.Current.CancellationToken));
        await Assert.ThrowsAsync<NetworkValidationException>(
            () => service.UpdateAsync(rete.Id, " ", "10.100.2.0/24", null, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Disattiva_e_riattiva_una_rete()
    {
        await using var database = await TestDatabase.CreateAsync();
        await using var db = database.CreateContext();
        var service = new NetworkService(db, new FakeTimeProvider(s_adesso));
        var rete = await service.AddAsync("Ospiti", "10.100.9.0/24", null, TestContext.Current.CancellationToken);

        await service.SetActiveAsync(rete.Id, false, TestContext.Current.CancellationToken);
        Assert.False((await db.Networks.SingleAsync(TestContext.Current.CancellationToken)).Attiva);

        await service.SetActiveAsync(rete.Id, true, TestContext.Current.CancellationToken);
        Assert.True((await db.Networks.SingleAsync(TestContext.Current.CancellationToken)).Attiva);
    }

    [Fact]
    public async Task Una_rete_inesistente_da_errore()
    {
        await using var database = await TestDatabase.CreateAsync();
        await using var db = database.CreateContext();
        var service = new NetworkService(db, new FakeTimeProvider(s_adesso));

        await Assert.ThrowsAsync<KeyNotFoundException>(
            () => service.SetActiveAsync(99, false, TestContext.Current.CancellationToken));
    }
}
