using IpMonitor.Core.Data;
using IpMonitor.Core.Users;
using Microsoft.Extensions.Time.Testing;

namespace IpMonitor.Core.Tests.Users;

/// <summary>Utenti di prova scritti direttamente nel database.</summary>
internal static class UserTestData
{
    public static readonly PasswordHasher Hasher = new(new PasswordHashingOptions { Iterations = 1_000 });

    public static FakeTimeProvider NewTime() => new(new DateTimeOffset(2026, 12, 10, 9, 0, 0, TimeSpan.Zero));

    public static async Task<User> AddUserAsync(TestDatabase database, string nome, string password, string ruolo = Roles.Lettore, bool attivo = true, bool deveCambiare = false)
    {
        await using var db = database.CreateContext();
        var user = new User
        {
            Utente = nome,
            UtenteNormalizzato = nome.ToLowerInvariant(),
            HashPassword = Hasher.Hash(password),
            Ruolo = ruolo,
            Attivo = attivo,
            DeveCambiarePassword = deveCambiare,
            SecurityStamp = Guid.NewGuid().ToString("N"),
            CreatoIl = new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc),
        };
        db.Users.Add(user);
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        return user;
    }

    public static async Task<User> ReadAsync(TestDatabase database, int id)
    {
        await using var db = database.CreateContext();
        return await db.Users.FindAsync([id], TestContext.Current.CancellationToken) ?? throw new InvalidOperationException();
    }
}
