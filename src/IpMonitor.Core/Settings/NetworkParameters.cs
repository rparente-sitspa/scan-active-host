using IpMonitor.Core.Data;

namespace IpMonitor.Core.Settings;

/// <summary>
/// I parametri propri di una rete (design D19). Un valore null vuol dire "usa il predefinito delle impostazioni",
/// così una modifica del predefinito arriva alle reti che non hanno un valore proprio.
/// </summary>
public sealed record NetworkParameters
{
    public static NetworkParameters None { get; } = new();

    public int? IntervalMinutes { get; init; }

    public int? Parallelism { get; init; }

    public int? TimeoutMs { get; init; }

    public int? Attempts { get; init; }

    public string? DnsServer { get; init; }

    public int? RetentionDays { get; init; }

    public int? MetricsWindowDays { get; init; }

    /// <summary>La rete ha almeno un valore proprio.</summary>
    public bool HasAny => this != None;

    public static NetworkParameters Of(Network network)
    {
        ArgumentNullException.ThrowIfNull(network);
        return new NetworkParameters
        {
            IntervalMinutes = network.IntervalloMinuti,
            Parallelism = network.Parallelismo,
            TimeoutMs = network.TimeoutMs,
            Attempts = network.Tentativi,
            DnsServer = network.ServerDns,
            RetentionDays = network.ConservazioneGiorni,
            MetricsWindowDays = network.FinestraMetricheGiorni,
        };
    }

    /// <summary>I parametri effettivi: il valore proprio dove c'è, altrimenti il predefinito.</summary>
    public ScanSettings ApplyTo(ScanSettings defaults)
    {
        ArgumentNullException.ThrowIfNull(defaults);
        return new ScanSettings
        {
            IntervalMinutes = IntervalMinutes ?? defaults.IntervalMinutes,
            Parallelism = Parallelism ?? defaults.Parallelism,
            TimeoutMs = TimeoutMs ?? defaults.TimeoutMs,
            Attempts = Attempts ?? defaults.Attempts,
            DnsServer = DnsServer ?? defaults.DnsServer,
            RetentionDays = RetentionDays ?? defaults.RetentionDays,
            MetricsWindowDays = MetricsWindowDays ?? defaults.MetricsWindowDays,
        };
    }

    /// <summary>Scrive i valori propri nella rete, togliendo quelli non impostati.</summary>
    public void WriteTo(Network network)
    {
        ArgumentNullException.ThrowIfNull(network);
        network.IntervalloMinuti = IntervalMinutes;
        network.Parallelismo = Parallelism;
        network.TimeoutMs = TimeoutMs;
        network.Tentativi = Attempts;
        network.ServerDns = DnsServer;
        network.ConservazioneGiorni = RetentionDays;
        network.FinestraMetricheGiorni = MetricsWindowDays;
    }
}
