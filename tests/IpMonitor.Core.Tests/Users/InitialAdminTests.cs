using IpMonitor.Core.Users;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace IpMonitor.Core.Tests.Users;

public class InitialAdminTests
{
    private static string FilePassword(string cartella) => Path.Combine(cartella, UserService.InitialPasswordFileName);

    [Fact]
    public async Task Con_la_tabella_vuota_crea_admin_con_password_casuale_e_file()
    {
        await using var database = await TestDatabase.CreateAsync();
        var cartella = Directory.CreateTempSubdirectory("ipmonitor-admin").FullName;
        await using var db = database.CreateContext();
        var servizio = new UserService(db, UserTestData.Hasher, UserTestData.NewTime(), new DataDirectory(cartella));

        var password = await servizio.EnsureInitialAdminAsync(TestContext.Current.CancellationToken);

        Assert.NotNull(password);
        Assert.Equal(16, password.Length);
        var admin = Assert.Single(db.Users);
        Assert.Equal(("admin", Roles.Amministratore, true, true), (admin.Utente, admin.Ruolo, admin.Attivo, admin.DeveCambiarePassword));
        Assert.True(PasswordHasher.Verify(password, admin.HashPassword));
        Assert.Contains(password, await File.ReadAllTextAsync(FilePassword(cartella), TestContext.Current.CancellationToken), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Due_installazioni_hanno_password_diverse()
    {
        await using var primo = await TestDatabase.CreateAsync();
        await using var secondo = await TestDatabase.CreateAsync();
        await using var db1 = primo.CreateContext();
        await using var db2 = secondo.CreateContext();
        var cartella = Directory.CreateTempSubdirectory("ipmonitor-admin").FullName;

        var a = await new UserService(db1, UserTestData.Hasher, UserTestData.NewTime(), new DataDirectory(cartella)).EnsureInitialAdminAsync(TestContext.Current.CancellationToken);
        var b = await new UserService(db2, UserTestData.Hasher, UserTestData.NewTime(), new DataDirectory(cartella)).EnsureInitialAdminAsync(TestContext.Current.CancellationToken);

        Assert.NotEqual(a, b);
    }

    [Fact]
    public async Task Se_esiste_gia_un_utente_non_crea_nulla()
    {
        await using var database = await TestDatabase.CreateAsync();
        await UserTestData.AddUserAsync(database, "mrossi", "password-di-mario", Roles.Amministratore);
        var cartella = Directory.CreateTempSubdirectory("ipmonitor-admin").FullName;
        await using var db = database.CreateContext();

        var password = await new UserService(db, UserTestData.Hasher, UserTestData.NewTime(), new DataDirectory(cartella)).EnsureInitialAdminAsync(TestContext.Current.CancellationToken);

        Assert.Null(password);
        Assert.Single(db.Users);
        Assert.False(File.Exists(FilePassword(cartella)));
    }

    [Fact]
    public async Task Il_file_viene_cancellato_quando_admin_cambia_la_password()
    {
        await using var database = await TestDatabase.CreateAsync();
        var cartella = Directory.CreateTempSubdirectory("ipmonitor-admin").FullName;
        await using var db = database.CreateContext();
        var servizio = new UserService(db, UserTestData.Hasher, UserTestData.NewTime(), new DataDirectory(cartella));
        var password = await servizio.EnsureInitialAdminAsync(TestContext.Current.CancellationToken);
        var admin = Assert.Single(db.Users);

        await servizio.ChangeOwnPasswordAsync(admin.Id, password!, "la-mia-password-nuova", TestContext.Current.CancellationToken);

        Assert.False(File.Exists(FilePassword(cartella)));
    }

    [Fact]
    public async Task All_avvio_la_password_iniziale_finisce_nel_log_una_volta_sola()
    {
        await using var database = await TestDatabase.CreateAsync();
        var log = new RegistroLog();
        var services = new ServiceCollection()
            .AddLogging(b => b.AddProvider(log))
            .AddIpMonitorCore(database.ConnectionString);
        services.AddSingleton(new PasswordHashingOptions { Iterations = 1_000 });
        await using var provider = services.BuildServiceProvider();

        await provider.InitializeIpMonitorAsync(seedNetworks: null, TestContext.Current.CancellationToken);
        await provider.InitializeIpMonitorAsync(seedNetworks: null, TestContext.Current.CancellationToken);

        var avviso = Assert.Single(log.Messaggi, m => m.Contains("admin", StringComparison.Ordinal));
        await using var db = database.CreateContext();
        Assert.True(PasswordHasher.Verify(avviso.Split(' ')[^1], db.Users.Single().HashPassword));
        Assert.True(File.Exists(Path.Combine(Path.GetDirectoryName(new Microsoft.Data.Sqlite.SqliteConnectionStringBuilder(database.ConnectionString).DataSource)!, UserService.InitialPasswordFileName)));
    }

    private sealed class RegistroLog : ILoggerProvider
    {
        public List<string> Messaggi { get; } = [];

        public ILogger CreateLogger(string categoryName) => new Logger(this);

        public void Dispose()
        {
        }

        private sealed class Logger(RegistroLog registro) : ILogger
        {
            public IDisposable? BeginScope<TState>(TState state)
                where TState : notnull => null;

            public bool IsEnabled(LogLevel logLevel) => logLevel >= LogLevel.Warning;

            public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
            {
                if (IsEnabled(logLevel))
                {
                    lock (registro.Messaggi)
                    {
                        registro.Messaggi.Add(formatter(state, exception));
                    }
                }
            }
        }
    }
}
