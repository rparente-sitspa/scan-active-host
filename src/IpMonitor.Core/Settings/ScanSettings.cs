namespace IpMonitor.Core.Settings;

/// <summary>Parametri modificabili dall'interfaccia, con i valori predefiniti delle specifiche.</summary>
public sealed record ScanSettings
{
    public int IntervalMinutes { get; init; } = 60;

    public int Parallelism { get; init; } = 64;

    public int TimeoutMs { get; init; } = 1000;

    /// <summary>Numero totale di tentativi di ping per IP, il primo compreso.</summary>
    public int Attempts { get; init; } = 2;

    /// <summary>Server DNS per le ricerche PTR; null per quello di sistema.</summary>
    public string? DnsServer { get; init; }

    /// <summary>Giorni di conservazione dei campioni di ping.</summary>
    public int RetentionDays { get; init; } = 180;

    /// <summary>N degli "ultimi N giorni" per giorni di presenza e tasso di risposta.</summary>
    public int MetricsWindowDays { get; init; } = 30;
}

public static class SettingKeys
{
    public const string IntervalMinutes = "scansione.intervallo_minuti";
    public const string Parallelism = "scansione.parallelismo";
    public const string TimeoutMs = "scansione.timeout_ms";
    public const string Attempts = "scansione.tentativi";
    public const string DnsServer = "scansione.server_dns";
    public const string RetentionDays = "conservazione.campioni_giorni";
    public const string MetricsWindowDays = "metriche.finestra_giorni";
}

public sealed class SettingsValidationException : Exception
{
    public SettingsValidationException()
    {
    }

    public SettingsValidationException(string message)
        : base(message)
    {
    }

    public SettingsValidationException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
