using IpMonitor.Core.Data;

namespace IpMonitor.Core.Inventory;

/// <summary>Codici e nomi degli stati manuali (spec stato-ip).</summary>
public static class IpStates
{
    private static readonly (IpState State, string Code, string Label)[] s_all =
    [
        (IpState.DaVerificare, "da_verificare", "Da verificare"),
        (IpState.InUso, "in_uso", "In uso"),
        (IpState.DaEliminare, "da_eliminare", "Da eliminare"),
        (IpState.Liberato, "liberato", "Liberato"),
    ];

    public static IReadOnlyList<IpState> All { get; } = [.. s_all.Select(s => s.State)];

    /// <summary>Il codice usato nel database e negli indirizzi, per esempio "in_uso".</summary>
    public static string Code(IpState state) => s_all.Single(s => s.State == state).Code;

    /// <summary>Il nome mostrato nelle pagine, per esempio "In uso"; vuoto se non c'è stato.</summary>
    public static string Label(IpState? state) => state is { } s ? s_all.Single(x => x.State == s).Label : string.Empty;

    public static bool TryParseCode(string? code, out IpState state)
    {
        foreach (var s in s_all)
        {
            if (s.Code == code)
            {
                state = s.State;
                return true;
            }
        }

        state = default;
        return false;
    }
}
