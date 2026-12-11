namespace IpMonitor.Core.Networking;

/// <summary>Una rete già definita, attiva o disattivata, da confrontare con quella in validazione.</summary>
public sealed record ExistingNetwork(int Id, string Name, Cidr Cidr);

/// <summary>Errore di validazione di una rete, con un messaggio da mostrare all'amministratore.</summary>
public sealed class NetworkValidationException : Exception
{
    public NetworkValidationException()
    {
    }

    public NetworkValidationException(string message)
        : base(message)
    {
    }

    public NetworkValidationException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}

/// <summary>Regole delle reti (spec gestione-reti).</summary>
public static class NetworkRules
{
    /// <summary>Prefisso più corto ammesso: /20, cioè al massimo 4.094 host.</summary>
    public const int MinPrefix = 20;

    /// <summary>
    /// Valida nome e CIDR di una rete e restituisce il CIDR normalizzato.
    /// <paramref name="excludeId"/> è la rete in modifica, che non va confrontata con sé stessa.
    /// </summary>
    public static Cidr Validate(string? name, string? cidrText, IEnumerable<ExistingNetwork> existing, int? excludeId = null)
    {
        ArgumentNullException.ThrowIfNull(existing);

        if (string.IsNullOrWhiteSpace(name))
        {
            throw new NetworkValidationException("Il nome è obbligatorio.");
        }

        if (!Cidr.TryParse(cidrText, out var cidr))
        {
            throw new NetworkValidationException(
                $"CIDR non valido: {cidrText}. Usa il formato IPv4 a.b.c.d/prefisso, per esempio 10.100.2.0/24.");
        }

        if (cidr.Prefix < MinPrefix)
        {
            throw new NetworkValidationException(
                $"La rete {cidr} è troppo grande: il limite è /{MinPrefix}, cioè 4.094 indirizzi.");
        }

        var overlapping = existing.FirstOrDefault(n => n.Id != excludeId && n.Cidr.Overlaps(cidr));
        if (overlapping is not null)
        {
            throw new NetworkValidationException(
                $"La rete {cidr} si sovrappone alla rete {overlapping.Name} ({overlapping.Cidr}).");
        }

        return cidr;
    }
}
