using IpMonitor.Core.Users;
using Microsoft.Extensions.Time.Testing;

namespace IpMonitor.Core.Tests.Users;

public class UserServiceSignInTests
{
    private const string Password = "password-di-mario";

    private static async Task<UserInfo?> AccediAsync(TestDatabase database, FakeTimeProvider time, string utente, string password)
    {
        await using var db = database.CreateContext();
        return await new UserService(db, UserTestData.Hasher, time, new DataDirectory(Path.GetTempPath())).SignInAsync(utente, password, TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task Accede_con_il_nome_senza_distinguere_le_maiuscole()
    {
        await using var database = await TestDatabase.CreateAsync();
        var mario = await UserTestData.AddUserAsync(database, "mrossi", Password, Roles.Amministratore);

        var utente = await AccediAsync(database, UserTestData.NewTime(), "MRossi", Password);

        Assert.NotNull(utente);
        Assert.Equal((mario.Id, "mrossi", Roles.Amministratore), (utente.Id, utente.Utente, utente.Ruolo));
    }

    [Fact]
    public async Task Utente_inesistente_password_errata_e_utente_disattivato_falliscono_allo_stesso_modo()
    {
        await using var database = await TestDatabase.CreateAsync();
        await UserTestData.AddUserAsync(database, "mrossi", Password);
        await UserTestData.AddUserAsync(database, "spento", Password, attivo: false);
        var time = UserTestData.NewTime();

        Assert.Null(await AccediAsync(database, time, "nessuno", Password));
        Assert.Null(await AccediAsync(database, time, "mrossi", "password-sbagliata"));
        Assert.Null(await AccediAsync(database, time, "spento", Password));
        Assert.Null(await AccediAsync(database, time, "", ""));
    }

    [Fact]
    public async Task Al_quinto_errore_l_account_resta_bloccato_15_minuti_anche_con_la_password_giusta()
    {
        await using var database = await TestDatabase.CreateAsync();
        var mario = await UserTestData.AddUserAsync(database, "mrossi", Password);
        var time = UserTestData.NewTime();

        for (var i = 0; i < 4; i++)
        {
            Assert.Null(await AccediAsync(database, time, "mrossi", "sbagliata"));
        }

        Assert.Equal(4, (await UserTestData.ReadAsync(database, mario.Id)).TentativiFalliti);
        Assert.Null(await AccediAsync(database, time, "mrossi", "sbagliata"));
        Assert.Equal(time.GetUtcNow().UtcDateTime.AddMinutes(15), (await UserTestData.ReadAsync(database, mario.Id)).BloccatoFinoAl);

        time.Advance(TimeSpan.FromMinutes(14));
        Assert.Null(await AccediAsync(database, time, "mrossi", Password));
    }

    [Fact]
    public async Task Dopo_15_minuti_il_login_riesce_e_azzera_i_tentativi()
    {
        await using var database = await TestDatabase.CreateAsync();
        var mario = await UserTestData.AddUserAsync(database, "mrossi", Password);
        var time = UserTestData.NewTime();
        for (var i = 0; i < 5; i++)
        {
            await AccediAsync(database, time, "mrossi", "sbagliata");
        }

        time.Advance(TimeSpan.FromMinutes(15));

        Assert.NotNull(await AccediAsync(database, time, "mrossi", Password));
        var letto = await UserTestData.ReadAsync(database, mario.Id);
        Assert.Equal(0, letto.TentativiFalliti);
        Assert.Null(letto.BloccatoFinoAl);
    }

    [Fact]
    public async Task Un_login_riuscito_azzera_i_tentativi_errati()
    {
        await using var database = await TestDatabase.CreateAsync();
        var mario = await UserTestData.AddUserAsync(database, "mrossi", Password);
        var time = UserTestData.NewTime();
        for (var i = 0; i < 4; i++)
        {
            await AccediAsync(database, time, "mrossi", "sbagliata");
        }

        Assert.NotNull(await AccediAsync(database, time, "mrossi", Password));
        Assert.Null(await AccediAsync(database, time, "mrossi", "sbagliata"));

        var letto = await UserTestData.ReadAsync(database, mario.Id);
        Assert.Equal(1, letto.TentativiFalliti);
        Assert.Null(letto.BloccatoFinoAl);
    }

    [Fact]
    public async Task Il_login_riporta_l_obbligo_di_cambiare_password_e_lo_stamp()
    {
        await using var database = await TestDatabase.CreateAsync();
        var mario = await UserTestData.AddUserAsync(database, "mrossi", Password, deveCambiare: true);

        var utente = await AccediAsync(database, UserTestData.NewTime(), "mrossi", Password);

        Assert.NotNull(utente);
        Assert.True(utente.DeveCambiarePassword);
        Assert.Equal(mario.SecurityStamp, utente.SecurityStamp);
    }
}
