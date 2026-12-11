namespace IpMonitor.Core.Users;

/// <summary>Operazione sugli utenti rifiutata, con un messaggio da mostrare nella pagina.</summary>
public sealed class UserValidationException : Exception
{
    public UserValidationException()
    {
    }

    public UserValidationException(string message)
        : base(message)
    {
    }

    public UserValidationException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
