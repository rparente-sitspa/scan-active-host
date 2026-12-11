using System.Security.Cryptography;
using IpMonitor.Core.Data;
using Microsoft.EntityFrameworkCore;

namespace IpMonitor.Core.Users;

/// <summary>La cartella del database: lì il servizio scrive il file con la password iniziale.</summary>
public sealed record DataDirectory(string Path);

/// <summary>Quello che serve al sito di un utente autenticato.</summary>
public sealed record UserInfo(int Id, string Utente, string Ruolo, bool DeveCambiarePassword, string SecurityStamp);

/// <summary>Una riga della pagina Utenti.</summary>
public sealed record UserRow(int Id, string Utente, string Ruolo, bool Attivo, bool Bloccato, bool DeveCambiarePassword, DateTime CreatoIl);

/// <summary>Login, blocco, gestione degli utenti e primo amministratore (spec accesso-utenti).</summary>
public sealed class UserService(IpMonitorDbContext db, PasswordHasher hasher, TimeProvider time, DataDirectory dataDirectory)
{
    public const int MaxFailedAttempts = 5;
    public const string InitialAdminName = "admin";
    public const string InitialPasswordFileName = "admin-password-iniziale.txt";
    public const int MaxNameLength = 100;

    public static readonly TimeSpan LockoutDuration = TimeSpan.FromMinutes(15);

    // Alfabeto senza caratteri che si confondono (0/O, 1/l/I) per la password iniziale.
    private const string PasswordAlphabet = "ABCDEFGHJKLMNPQRSTUVWXYZabcdefghijkmnopqrstuvwxyz23456789";

    private DateTime Now => time.GetUtcNow().UtcDateTime;

    /// <summary>
    /// Verifica le credenziali. Restituisce null in tutti i casi di errore, sempre dopo aver calcolato
    /// un hash, così né il risultato né il tempo rivelano quali utenti esistono.
    /// </summary>
    public async Task<UserInfo?> SignInAsync(string? username, string? password, CancellationToken cancellationToken = default)
    {
        password ??= string.Empty;
        var normalized = Normalize(username);
        var user = normalized.Length == 0
            ? null
            : await db.Users.SingleOrDefaultAsync(u => u.UtenteNormalizzato == normalized, cancellationToken).ConfigureAwait(false);

        if (user is null || !user.Attivo || user.BloccatoFinoAl > Now)
        {
            hasher.VerifyDummy(password);
            return null;
        }

        if (!PasswordHasher.Verify(password, user.HashPassword))
        {
            user.TentativiFalliti++;
            if (user.TentativiFalliti >= MaxFailedAttempts)
            {
                user.BloccatoFinoAl = Now + LockoutDuration;
                user.TentativiFalliti = 0;
            }

            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            return null;
        }

        if (user.TentativiFalliti != 0 || user.BloccatoFinoAl is not null)
        {
            user.TentativiFalliti = 0;
            user.BloccatoFinoAl = null;
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }

        return ToInfo(user);
    }

    /// <summary>L'utente attivo con questo id, per controllare a ogni richiesta che la sessione sia ancora valida.</summary>
    public async Task<UserInfo?> FindActiveAsync(int id, CancellationToken cancellationToken = default)
    {
        var user = await db.Users.AsNoTracking().SingleOrDefaultAsync(u => u.Id == id && u.Attivo, cancellationToken).ConfigureAwait(false);
        return user is null ? null : ToInfo(user);
    }

    public async Task<List<UserRow>> ListAsync(CancellationToken cancellationToken = default)
    {
        var now = Now;
        var users = await db.Users.AsNoTracking().ToListAsync(cancellationToken).ConfigureAwait(false);
        return [.. users
            .OrderBy(u => u.UtenteNormalizzato, StringComparer.Ordinal)
            .Select(u => new UserRow(u.Id, u.Utente, u.Ruolo, u.Attivo, u.BloccatoFinoAl > now, u.DeveCambiarePassword, u.CreatoIl))];
    }

    /// <summary>Crea un utente che dovrà cambiare la password al primo accesso.</summary>
    public async Task<UserInfo> CreateAsync(string? username, string? role, string? initialPassword, CancellationToken cancellationToken = default)
    {
        var name = username?.Trim() ?? string.Empty;
        if (name.Length == 0)
        {
            throw new UserValidationException("Il nome utente è obbligatorio.");
        }

        if (name.Length > MaxNameLength)
        {
            throw new UserValidationException($"Il nome utente può avere al massimo {MaxNameLength} caratteri.");
        }

        if (!Roles.IsValid(role))
        {
            throw new UserValidationException("Il ruolo deve essere amministratore o lettore.");
        }

        PasswordHasher.ValidateNewPassword(initialPassword);

        var normalized = Normalize(name);
        if (await db.Users.AnyAsync(u => u.UtenteNormalizzato == normalized, cancellationToken).ConfigureAwait(false))
        {
            throw new UserValidationException($"Il nome utente {name} è già usato.");
        }

        var user = new User
        {
            Utente = name,
            UtenteNormalizzato = normalized,
            HashPassword = hasher.Hash(initialPassword!),
            Ruolo = role!,
            DeveCambiarePassword = true,
            SecurityStamp = NewStamp(),
            CreatoIl = Now,
        };
        db.Users.Add(user);
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return ToInfo(user);
    }

    public async Task SetRoleAsync(int id, string? role, CancellationToken cancellationToken = default)
    {
        if (!Roles.IsValid(role))
        {
            throw new UserValidationException("Il ruolo deve essere amministratore o lettore.");
        }

        var user = await FindAsync(id, cancellationToken).ConfigureAwait(false);
        if (user.Ruolo == role)
        {
            return;
        }

        if (role == Roles.Lettore)
        {
            await EnsureAnotherActiveAdminAsync(user, cancellationToken).ConfigureAwait(false);
        }

        user.Ruolo = role!;
        user.SecurityStamp = NewStamp();
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task SetActiveAsync(int id, bool active, int actingUserId, CancellationToken cancellationToken = default)
    {
        var user = await FindAsync(id, cancellationToken).ConfigureAwait(false);
        if (user.Attivo == active)
        {
            return;
        }

        if (!active)
        {
            if (id == actingUserId)
            {
                throw new UserValidationException("Non puoi disattivare il tuo proprio utente: chiedi a un altro amministratore.");
            }

            await EnsureAnotherActiveAdminAsync(user, cancellationToken).ConfigureAwait(false);
        }

        user.Attivo = active;
        user.SecurityStamp = NewStamp();
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>L'amministratore imposta una nuova password: sblocca l'account e obbliga al cambio.</summary>
    public async Task ResetPasswordAsync(int id, string? newPassword, CancellationToken cancellationToken = default)
    {
        PasswordHasher.ValidateNewPassword(newPassword);
        var user = await FindAsync(id, cancellationToken).ConfigureAwait(false);
        user.HashPassword = hasher.Hash(newPassword!);
        user.DeveCambiarePassword = true;
        user.TentativiFalliti = 0;
        user.BloccatoFinoAl = null;
        user.SecurityStamp = NewStamp();
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        DeleteInitialPasswordFileIfAdmin(user);
    }

    /// <summary>Cambio della propria password, con verifica di quella attuale.</summary>
    public async Task<UserInfo> ChangeOwnPasswordAsync(int id, string? currentPassword, string? newPassword, CancellationToken cancellationToken = default)
    {
        var user = await FindAsync(id, cancellationToken).ConfigureAwait(false);
        if (!PasswordHasher.Verify(currentPassword ?? string.Empty, user.HashPassword))
        {
            throw new UserValidationException("La password attuale non è corretta.");
        }

        PasswordHasher.ValidateNewPassword(newPassword);
        if (newPassword == currentPassword)
        {
            throw new UserValidationException("La nuova password deve essere diversa da quella attuale.");
        }

        user.HashPassword = hasher.Hash(newPassword!);
        user.DeveCambiarePassword = false;
        user.SecurityStamp = NewStamp();
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        DeleteInitialPasswordFileIfAdmin(user);
        return ToInfo(user);
    }

    /// <summary>
    /// Al primo avvio, senza utenti, crea "admin" con una password casuale che scrive nella cartella dati.
    /// Restituisce la password, oppure null se esisteva già almeno un utente.
    /// </summary>
    public async Task<string?> EnsureInitialAdminAsync(CancellationToken cancellationToken = default)
    {
        if (await db.Users.AnyAsync(cancellationToken).ConfigureAwait(false))
        {
            return null;
        }

        var password = new string(RandomNumberGenerator.GetItems<char>(PasswordAlphabet, 16));
        db.Users.Add(new User
        {
            Utente = InitialAdminName,
            UtenteNormalizzato = InitialAdminName,
            HashPassword = hasher.Hash(password),
            Ruolo = Roles.Amministratore,
            DeveCambiarePassword = true,
            SecurityStamp = NewStamp(),
            CreatoIl = Now,
        });
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        Directory.CreateDirectory(dataDirectory.Path);
        await File.WriteAllTextAsync(
            InitialPasswordFilePath,
            $"""
            Utente: {InitialAdminName}
            Password iniziale: {password}

            Al primo accesso IP Monitor chiede di cambiarla; questo file viene cancellato subito dopo.
            """,
            cancellationToken).ConfigureAwait(false);
        return password;
    }

    private string InitialPasswordFilePath => System.IO.Path.Combine(dataDirectory.Path, InitialPasswordFileName);

    private void DeleteInitialPasswordFileIfAdmin(User user)
    {
        if (user.UtenteNormalizzato == InitialAdminName)
        {
            File.Delete(InitialPasswordFilePath);
        }
    }

    private async Task EnsureAnotherActiveAdminAsync(User user, CancellationToken cancellationToken)
    {
        if (user.Ruolo != Roles.Amministratore || !user.Attivo)
        {
            return;
        }

        var others = await db.Users.CountAsync(u => u.Id != user.Id && u.Attivo && u.Ruolo == Roles.Amministratore, cancellationToken).ConfigureAwait(false);
        if (others == 0)
        {
            throw new UserValidationException($"{user.Utente} è l'ultimo amministratore attivo: il sistema deve averne almeno uno.");
        }
    }

    private async Task<User> FindAsync(int id, CancellationToken cancellationToken) =>
        await db.Users.FindAsync([id], cancellationToken).ConfigureAwait(false)
            ?? throw new KeyNotFoundException($"Utente {id} non trovato.");

    private static string Normalize(string? username) => (username ?? string.Empty).Trim().ToLowerInvariant();

    private static string NewStamp() => Convert.ToHexString(RandomNumberGenerator.GetBytes(16));

    private static UserInfo ToInfo(User user) => new(user.Id, user.Utente, user.Ruolo, user.DeveCambiarePassword, user.SecurityStamp);
}
