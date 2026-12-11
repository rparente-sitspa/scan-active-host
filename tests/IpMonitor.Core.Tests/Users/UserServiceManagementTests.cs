using IpMonitor.Core.Users;

namespace IpMonitor.Core.Tests.Users;

public class UserServiceManagementTests
{
    private const string Password = "password-iniziale";

    private static UserService Servizio(Core.Data.IpMonitorDbContext db, string? cartella = null) =>
        new(db, UserTestData.Hasher, UserTestData.NewTime(), new DataDirectory(cartella ?? Path.GetTempPath()));

    [Fact]
    public async Task Crea_un_utente_che_deve_cambiare_password_al_primo_accesso()
    {
        await using var database = await TestDatabase.CreateAsync();
        await using var db = database.CreateContext();

        var creato = await Servizio(db).CreateAsync("  lbianchi ", Roles.Lettore, Password, TestContext.Current.CancellationToken);

        var letto = await UserTestData.ReadAsync(database, creato.Id);
        Assert.Equal(("lbianchi", "lbianchi", Roles.Lettore, true, true), (letto.Utente, letto.UtenteNormalizzato, letto.Ruolo, letto.Attivo, letto.DeveCambiarePassword));
        Assert.True(PasswordHasher.Verify(Password, letto.HashPassword));
        Assert.Equal(UserTestData.NewTime().GetUtcNow().UtcDateTime, letto.CreatoIl);
    }

    [Fact]
    public async Task Un_nome_gia_usato_viene_rifiutato_senza_distinguere_le_maiuscole()
    {
        await using var database = await TestDatabase.CreateAsync();
        await UserTestData.AddUserAsync(database, "mrossi", Password);
        await using var db = database.CreateContext();

        var errore = await Assert.ThrowsAsync<UserValidationException>(() => Servizio(db).CreateAsync("MROSSI", Roles.Lettore, Password, TestContext.Current.CancellationToken));

        Assert.Contains("già usato", errore.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("", Roles.Lettore, Password, "nome")]
    [InlineData("nuovo", "ospite", Password, "ruolo")]
    [InlineData("nuovo", Roles.Lettore, "corta", "10 caratteri")]
    public async Task Dati_non_validi_vengono_rifiutati(string nome, string ruolo, string password, string messaggio)
    {
        await using var database = await TestDatabase.CreateAsync();
        await using var db = database.CreateContext();

        var errore = await Assert.ThrowsAsync<UserValidationException>(() => Servizio(db).CreateAsync(nome, ruolo, password, TestContext.Current.CancellationToken));

        Assert.Contains(messaggio, errore.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Empty(db.Users);
    }

    [Fact]
    public async Task Cambio_di_ruolo_disattivazione_e_riattivazione_cambiano_lo_stamp()
    {
        await using var database = await TestDatabase.CreateAsync();
        var admin = await UserTestData.AddUserAsync(database, "admin", Password, Roles.Amministratore);
        var mario = await UserTestData.AddUserAsync(database, "mrossi", Password);
        var stamp = mario.SecurityStamp;
        await using var db = database.CreateContext();
        var servizio = Servizio(db);

        await servizio.SetRoleAsync(mario.Id, Roles.Amministratore, TestContext.Current.CancellationToken);
        var dopoRuolo = (await UserTestData.ReadAsync(database, mario.Id)).SecurityStamp;
        await servizio.SetActiveAsync(mario.Id, false, admin.Id, TestContext.Current.CancellationToken);
        var disattivato = await UserTestData.ReadAsync(database, mario.Id);
        await servizio.SetActiveAsync(mario.Id, true, admin.Id, TestContext.Current.CancellationToken);
        var riattivato = await UserTestData.ReadAsync(database, mario.Id);

        Assert.Equal(Roles.Amministratore, disattivato.Ruolo);
        Assert.False(disattivato.Attivo);
        Assert.True(riattivato.Attivo);
        Assert.Equal(4, new HashSet<string> { stamp, dopoRuolo, disattivato.SecurityStamp, riattivato.SecurityStamp }.Count);
    }

    [Fact]
    public async Task L_ultimo_amministratore_attivo_non_si_disattiva_e_non_diventa_lettore()
    {
        await using var database = await TestDatabase.CreateAsync();
        var admin = await UserTestData.AddUserAsync(database, "admin", Password, Roles.Amministratore);
        await UserTestData.AddUserAsync(database, "vecchio", Password, Roles.Amministratore, attivo: false);
        var mario = await UserTestData.AddUserAsync(database, "mrossi", Password, Roles.Amministratore);
        await using var db = database.CreateContext();
        var servizio = Servizio(db);

        await servizio.SetActiveAsync(admin.Id, false, mario.Id, TestContext.Current.CancellationToken);

        var ruolo = await Assert.ThrowsAsync<UserValidationException>(() => servizio.SetRoleAsync(mario.Id, Roles.Lettore, TestContext.Current.CancellationToken));
        var attivo = await Assert.ThrowsAsync<UserValidationException>(() => servizio.SetActiveAsync(mario.Id, false, admin.Id, TestContext.Current.CancellationToken));

        Assert.Contains("ultimo amministratore", ruolo.Message, StringComparison.Ordinal);
        Assert.Contains("ultimo amministratore", attivo.Message, StringComparison.Ordinal);
        var letto = await UserTestData.ReadAsync(database, mario.Id);
        Assert.Equal((Roles.Amministratore, true), (letto.Ruolo, letto.Attivo));
    }

    [Fact]
    public async Task Un_amministratore_non_puo_disattivare_se_stesso()
    {
        await using var database = await TestDatabase.CreateAsync();
        var admin = await UserTestData.AddUserAsync(database, "admin", Password, Roles.Amministratore);
        await UserTestData.AddUserAsync(database, "secondo", Password, Roles.Amministratore);
        await using var db = database.CreateContext();

        var errore = await Assert.ThrowsAsync<UserValidationException>(() => Servizio(db).SetActiveAsync(admin.Id, false, admin.Id, TestContext.Current.CancellationToken));

        Assert.Contains("proprio utente", errore.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task La_reimpostazione_sblocca_e_obbliga_al_cambio_password()
    {
        await using var database = await TestDatabase.CreateAsync();
        var admin = await UserTestData.AddUserAsync(database, "admin", Password, Roles.Amministratore);
        var mario = await UserTestData.AddUserAsync(database, "mrossi", Password);
        await using (var db = database.CreateContext())
        {
            var bloccato = await db.Users.FindAsync([mario.Id], TestContext.Current.CancellationToken);
            bloccato!.TentativiFalliti = 3;
            bloccato.BloccatoFinoAl = new DateTime(2026, 12, 10, 9, 10, 0, DateTimeKind.Utc);
            await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        await using (var db = database.CreateContext())
        {
            await Servizio(db).ResetPasswordAsync(mario.Id, "nuova-password-1", TestContext.Current.CancellationToken);
        }

        var letto = await UserTestData.ReadAsync(database, mario.Id);
        Assert.Null(letto.BloccatoFinoAl);
        Assert.Equal(0, letto.TentativiFalliti);
        Assert.True(letto.DeveCambiarePassword);
        Assert.NotEqual(mario.SecurityStamp, letto.SecurityStamp);
        await using var accesso = database.CreateContext();
        Assert.NotNull(await new UserService(accesso, UserTestData.Hasher, UserTestData.NewTime(), new DataDirectory(Path.GetTempPath()))
            .SignInAsync("mrossi", "nuova-password-1", TestContext.Current.CancellationToken));
        _ = admin;
    }

    [Fact]
    public async Task Cambio_della_propria_password()
    {
        await using var database = await TestDatabase.CreateAsync();
        var mario = await UserTestData.AddUserAsync(database, "mrossi", Password, deveCambiare: true);
        await using var db = database.CreateContext();

        var aggiornato = await Servizio(db).ChangeOwnPasswordAsync(mario.Id, Password, "password-nuova-1", TestContext.Current.CancellationToken);

        var letto = await UserTestData.ReadAsync(database, mario.Id);
        Assert.False(letto.DeveCambiarePassword);
        Assert.False(aggiornato.DeveCambiarePassword);
        Assert.True(PasswordHasher.Verify("password-nuova-1", letto.HashPassword));
        Assert.NotEqual(mario.SecurityStamp, letto.SecurityStamp);
        Assert.Equal(letto.SecurityStamp, aggiornato.SecurityStamp);
    }

    [Theory]
    [InlineData("sbagliata-123", "password-nuova-1", "attuale")]
    [InlineData(Password, Password, "diversa")]
    [InlineData(Password, "corta", "10 caratteri")]
    public async Task Il_cambio_password_viene_rifiutato(string attuale, string nuova, string messaggio)
    {
        await using var database = await TestDatabase.CreateAsync();
        var mario = await UserTestData.AddUserAsync(database, "mrossi", Password);
        await using var db = database.CreateContext();

        var errore = await Assert.ThrowsAsync<UserValidationException>(() => Servizio(db).ChangeOwnPasswordAsync(mario.Id, attuale, nuova, TestContext.Current.CancellationToken));

        Assert.Contains(messaggio, errore.Message, StringComparison.OrdinalIgnoreCase);
        Assert.True(PasswordHasher.Verify(Password, (await UserTestData.ReadAsync(database, mario.Id)).HashPassword));
    }

    [Fact]
    public async Task L_elenco_e_ordinato_per_nome()
    {
        await using var database = await TestDatabase.CreateAsync();
        await UserTestData.AddUserAsync(database, "zeta", Password);
        await UserTestData.AddUserAsync(database, "Alfa", Password, Roles.Amministratore);
        await using var db = database.CreateContext();

        var elenco = await Servizio(db).ListAsync(TestContext.Current.CancellationToken);

        Assert.Equal(["Alfa", "zeta"], elenco.Select(u => u.Utente));
    }
}
