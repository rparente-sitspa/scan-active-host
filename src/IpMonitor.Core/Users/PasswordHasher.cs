using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace IpMonitor.Core.Users;

/// <summary>Iterazioni PBKDF2 per le nuove password. Si cambiano solo dal codice (i test le abbassano).</summary>
public sealed class PasswordHashingOptions
{
    /// <summary>Valore raccomandato da OWASP per PBKDF2-HMAC-SHA256.</summary>
    public int Iterations { get; init; } = 600_000;
}

/// <summary>
/// Hash delle password con PBKDF2-HMAC-SHA256 e salt casuale (design D5).
/// Formato salvato: <c>pbkdf2-sha256$iterazioni$salt$hash</c>, con salt e hash in Base64.
/// </summary>
public sealed class PasswordHasher(PasswordHashingOptions options)
{
    public const int MinLength = 10;

    private const string Algorithm = "pbkdf2-sha256";
    private const int SaltBytes = 16;
    private const int HashBytes = 32;

    private readonly Lazy<string> _dummyHash = new(() => new PasswordHasher(options).Hash("password-che-nessuno-usa"));

    public string Hash(string password)
    {
        ArgumentNullException.ThrowIfNull(password);
        var salt = RandomNumberGenerator.GetBytes(SaltBytes);
        var hash = Derive(password, salt, options.Iterations);
        return string.Join('$', Algorithm, options.Iterations.ToString(CultureInfo.InvariantCulture), Convert.ToBase64String(salt), Convert.ToBase64String(hash));
    }

    /// <summary>Confronto a tempo costante; un hash illeggibile non verifica mai.</summary>
    public static bool Verify(string password, string storedHash)
    {
        ArgumentNullException.ThrowIfNull(password);
        var parts = (storedHash ?? string.Empty).Split('$');
        if (parts.Length != 4
            || parts[0] != Algorithm
            || !int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out var iterations)
            || iterations < 1)
        {
            return false;
        }

        byte[] salt, expected;
        try
        {
            salt = Convert.FromBase64String(parts[2]);
            expected = Convert.FromBase64String(parts[3]);
        }
        catch (FormatException)
        {
            return false;
        }

        if (salt.Length == 0 || expected.Length != HashBytes)
        {
            return false;
        }

        return CryptographicOperations.FixedTimeEquals(Derive(password, salt, iterations), expected);
    }

    /// <summary>Calcola un hash e lo scarta: un login per un utente inesistente costa quanto uno vero.</summary>
    public void VerifyDummy(string password) => Verify(password, _dummyHash.Value);

    /// <summary>Regola per ogni nuova password (spec accesso-utenti).</summary>
    public static void ValidateNewPassword(string? password)
    {
        if (password is null || password.Length < MinLength)
        {
            throw new UserValidationException($"La password deve avere almeno {MinLength} caratteri.");
        }
    }

    private static byte[] Derive(string password, byte[] salt, int iterations) =>
        Rfc2898DeriveBytes.Pbkdf2(Encoding.UTF8.GetBytes(password), salt, iterations, HashAlgorithmName.SHA256, HashBytes);
}
