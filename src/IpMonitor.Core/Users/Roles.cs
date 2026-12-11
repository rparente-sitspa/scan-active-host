namespace IpMonitor.Core.Users;

/// <summary>I due ruoli del sito (spec accesso-utenti), come sono salvati nella colonna <c>ruolo</c>.</summary>
public static class Roles
{
    public const string Amministratore = "amministratore";
    public const string Lettore = "lettore";

    public static bool IsValid(string? role) => role is Amministratore or Lettore;
}
