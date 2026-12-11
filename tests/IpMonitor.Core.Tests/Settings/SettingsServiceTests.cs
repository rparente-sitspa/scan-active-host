using IpMonitor.Core.Settings;

namespace IpMonitor.Core.Tests.Settings;

public class SettingsServiceTests
{
    [Fact]
    public async Task Al_primo_avvio_salva_i_valori_predefiniti()
    {
        await using var database = await TestDatabase.CreateAsync();
        await using var db = database.CreateContext();
        var service = new SettingsService(db);

        await service.EnsureDefaultsAsync(TestContext.Current.CancellationToken);
        var impostazioni = await service.LoadAsync(TestContext.Current.CancellationToken);

        Assert.Equal(new ScanSettings(), impostazioni);
        Assert.Equal(60, impostazioni.IntervalMinutes);
        Assert.Equal(64, impostazioni.Parallelism);
        Assert.Equal(1000, impostazioni.TimeoutMs);
        Assert.Equal(2, impostazioni.Attempts);
        Assert.Null(impostazioni.DnsServer);
        Assert.Equal(180, impostazioni.RetentionDays);
        Assert.Equal(30, impostazioni.MetricsWindowDays);
        Assert.Equal(7, db.Settings.Count());
    }

    [Fact]
    public async Task EnsureDefaults_non_sovrascrive_valori_modificati()
    {
        await using var database = await TestDatabase.CreateAsync();
        await using var db = database.CreateContext();
        var service = new SettingsService(db);
        await service.SaveAsync(new ScanSettings { IntervalMinutes = 30 }, TestContext.Current.CancellationToken);

        await service.EnsureDefaultsAsync(TestContext.Current.CancellationToken);

        Assert.Equal(30, (await service.LoadAsync(TestContext.Current.CancellationToken)).IntervalMinutes);
    }

    [Fact]
    public async Task Salva_e_rilegge_le_impostazioni()
    {
        await using var database = await TestDatabase.CreateAsync();
        var modificate = new ScanSettings
        {
            IntervalMinutes = 30,
            Parallelism = 32,
            TimeoutMs = 500,
            Attempts = 3,
            DnsServer = "10.100.1.10",
            RetentionDays = 365,
            MetricsWindowDays = 60,
        };
        await using (var db = database.CreateContext())
        {
            await new SettingsService(db).SaveAsync(modificate, TestContext.Current.CancellationToken);
        }

        await using var letto = database.CreateContext();
        Assert.Equal(modificate, await new SettingsService(letto).LoadAsync(TestContext.Current.CancellationToken));
    }

    public static TheoryData<ScanSettings> FuoriIntervallo =>
    [
        new ScanSettings { IntervalMinutes = 4 },
        new ScanSettings { IntervalMinutes = 1441 },
        new ScanSettings { Parallelism = 0 },
        new ScanSettings { Parallelism = 1000 },
        new ScanSettings { TimeoutMs = 99 },
        new ScanSettings { TimeoutMs = 10_001 },
        new ScanSettings { Attempts = 0 },
        new ScanSettings { Attempts = 6 },
        new ScanSettings { RetentionDays = 29 },
        new ScanSettings { RetentionDays = 3651 },
        new ScanSettings { MetricsWindowDays = 0 },
        new ScanSettings { MetricsWindowDays = 366 },
        new ScanSettings { DnsServer = "non-un-ip" },
    ];

    [Theory]
    [MemberData(nameof(FuoriIntervallo))]
    public async Task Un_valore_fuori_intervallo_viene_rifiutato_e_resta_il_precedente(ScanSettings errate)
    {
        await using var database = await TestDatabase.CreateAsync();
        await using var db = database.CreateContext();
        var service = new SettingsService(db);
        await service.EnsureDefaultsAsync(TestContext.Current.CancellationToken);

        await Assert.ThrowsAsync<SettingsValidationException>(
            () => service.SaveAsync(errate, TestContext.Current.CancellationToken));

        Assert.Equal(new ScanSettings(), await service.LoadAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Un_valore_illeggibile_nel_database_torna_al_predefinito()
    {
        await using var database = await TestDatabase.CreateAsync();
        await using var db = database.CreateContext();
        db.Settings.Add(new() { Chiave = SettingKeys.Parallelism, Valore = "tanti" });
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);

        var impostazioni = await new SettingsService(db).LoadAsync(TestContext.Current.CancellationToken);

        Assert.Equal(64, impostazioni.Parallelism);
    }

    [Fact]
    public void Segnala_tutti_i_valori_errati_con_il_loro_campo()
    {
        var errori = SettingsService.FieldErrors(new ScanSettings { IntervalMinutes = 30, Attempts = 9, TimeoutMs = 50, DnsServer = "dns.local" });

        Assert.Equal([SettingKeys.TimeoutMs, SettingKeys.Attempts, SettingKeys.DnsServer], errori.Keys);
        Assert.Equal("Il numero di tentativi deve essere tra 1 e 5: 9 non è ammesso.", errori[SettingKeys.Attempts]);
        Assert.Empty(SettingsService.FieldErrors(new ScanSettings()));
    }

    [Fact]
    public void Ogni_impostazione_numerica_dichiara_intervallo_e_predefinito()
    {
        var attempts = Assert.Single(SettingsService.Ranges, r => r.Key == SettingKeys.Attempts);

        Assert.Equal((1, 5, 2), (attempts.Min, attempts.Max, attempts.Default));
        Assert.Equal(6, SettingsService.Ranges.Count);
    }
}
