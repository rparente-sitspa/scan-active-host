using System.Globalization;
using IpMonitor.Core.Data;
using IpMonitor.Core.Networking;
using IpMonitor.Core.Settings;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace IpMonitor.Service.Pages.Amministrazione;

/// <summary>Un campo numerico del modulo: nome nel modulo, chiave dell'impostazione ed etichetta.</summary>
public sealed record SettingField(string Nome, string Chiave, string Etichetta, SettingRange Intervallo);

/// <summary>Una riga della tabella delle reti: i dati della rete e i suoi parametri propri, in parole.</summary>
public sealed record NetworkRow(int Id, string Nome, string Cidr, string? Descrizione, bool Attiva, bool CollegataAlServer, string ParametriPropri);

/// <summary>
/// Impostazioni: valori predefiniti della scansione e reti con i loro parametri (spec amministrazione).
/// Solo amministratori: vedi la cartella.
/// </summary>
public sealed class ImpostazioniModel(SettingsService settings, NetworkService networks, IpMonitorDbContext db) : PageModel
{
    public const string DnsField = nameof(ScanSettings.DnsServer);

    public static IReadOnlyList<SettingField> Campi { get; } =
    [
        Campo(nameof(ScanSettings.IntervalMinutes), SettingKeys.IntervalMinutes, "Intervallo di scansione (minuti)"),
        Campo(nameof(ScanSettings.Parallelism), SettingKeys.Parallelism, "Ping contemporanei"),
        Campo(nameof(ScanSettings.TimeoutMs), SettingKeys.TimeoutMs, "Timeout del ping (millisecondi)"),
        Campo(nameof(ScanSettings.Attempts), SettingKeys.Attempts, "Tentativi per IP"),
        Campo(nameof(ScanSettings.RetentionDays), SettingKeys.RetentionDays, "Conservazione dei risultati dei singoli cicli (giorni)"),
        Campo(nameof(ScanSettings.MetricsWindowDays), SettingKeys.MetricsWindowDays, "Finestra di presenza e tasso di risposta (giorni)"),
    ];

    /// <summary>I valori mostrati nel modulo, per nome del campo: quelli salvati o quelli appena inviati.</summary>
    public Dictionary<string, string> Valori { get; } = [];

    /// <summary>Errori accanto ai campi, per nome del campo.</summary>
    public Dictionary<string, string> Errori { get; } = [];

    /// <summary>Tutte le reti, anche disattivate, in ordine di nome.</summary>
    public IReadOnlyList<NetworkRow> Reti { get; private set; } = [];

    /// <summary>I parametri propri di una rete in parole, per esempio "intervallo 15 minuti, tentativi 4"; "predefiniti" se non ne ha.</summary>
    public static string DescribeParameters(NetworkParameters parameters)
    {
        ArgumentNullException.ThrowIfNull(parameters);
        var parts = new List<string>();
        void Add(int? value, string format)
        {
            if (value is { } v)
            {
                parts.Add(string.Format(CultureInfo.InvariantCulture, format, v));
            }
        }

        Add(parameters.IntervalMinutes, "intervallo {0} minuti");
        Add(parameters.Parallelism, "ping contemporanei {0}");
        Add(parameters.TimeoutMs, "timeout {0} ms");
        Add(parameters.Attempts, "tentativi {0}");
        if (parameters.DnsServer is { } dns)
        {
            parts.Add($"server DNS {dns}");
        }

        Add(parameters.RetentionDays, "conservazione {0} giorni");
        Add(parameters.MetricsWindowDays, "finestra {0} giorni");
        return parts.Count == 0 ? "predefiniti" : string.Join(", ", parts);
    }

    public async Task OnGetAsync(CancellationToken cancellationToken)
    {
        await LoadNetworksAsync(cancellationToken);
        var current = await settings.LoadAsync(cancellationToken);
        Valori[nameof(ScanSettings.IntervalMinutes)] = Text(current.IntervalMinutes);
        Valori[nameof(ScanSettings.Parallelism)] = Text(current.Parallelism);
        Valori[nameof(ScanSettings.TimeoutMs)] = Text(current.TimeoutMs);
        Valori[nameof(ScanSettings.Attempts)] = Text(current.Attempts);
        Valori[nameof(ScanSettings.RetentionDays)] = Text(current.RetentionDays);
        Valori[nameof(ScanSettings.MetricsWindowDays)] = Text(current.MetricsWindowDays);
        Valori[DnsField] = current.DnsServer ?? string.Empty;
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken cancellationToken)
    {
        int Number(string field)
        {
            var text = Request.Form[field].ToString().Trim();
            Valori[field] = text;
            if (int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value))
            {
                return value;
            }

            Errori[field] = "Scrivi un numero intero.";
            return Campi.Single(c => c.Nome == field).Intervallo.Default;
        }

        var dns = Request.Form[DnsField].ToString().Trim();
        Valori[DnsField] = dns;

        var nuove = new ScanSettings
        {
            IntervalMinutes = Number(nameof(ScanSettings.IntervalMinutes)),
            Parallelism = Number(nameof(ScanSettings.Parallelism)),
            TimeoutMs = Number(nameof(ScanSettings.TimeoutMs)),
            Attempts = Number(nameof(ScanSettings.Attempts)),
            RetentionDays = Number(nameof(ScanSettings.RetentionDays)),
            MetricsWindowDays = Number(nameof(ScanSettings.MetricsWindowDays)),
            DnsServer = dns.Length == 0 ? null : dns,
        };

        foreach (var (chiave, messaggio) in SettingsService.FieldErrors(nuove))
        {
            var field = chiave == SettingKeys.DnsServer ? DnsField : Campi.Single(c => c.Chiave == chiave).Nome;
            Errori.TryAdd(field, messaggio);
        }

        // Anche un solo errore e non si salva niente (spec amministrazione, errori nelle impostazioni).
        if (Errori.Count > 0)
        {
            await LoadNetworksAsync(cancellationToken);
            return Page();
        }

        await settings.SaveAsync(nuove, cancellationToken);
        TempData["Messaggio"] = "Impostazioni salvate. Valgono dal prossimo ciclo di scansione.";
        return RedirectToPage();
    }

    /// <summary>Disattiva o riattiva una rete dalla sua riga.</summary>
    public async Task<IActionResult> OnPostAttivaAsync(int id, bool attiva, CancellationToken cancellationToken)
    {
        try
        {
            await networks.SetActiveAsync(id, attiva, cancellationToken);
        }
        catch (KeyNotFoundException)
        {
            return NotFound();
        }

        var nome = await db.Networks.Where(n => n.Id == id).Select(n => n.Nome).SingleAsync(cancellationToken);
        TempData["Messaggio"] = attiva
            ? $"Rete {nome} riattivata: sarà scansionata entro un minuto."
            : $"Rete {nome} disattivata: non viene più scansionata, ma i suoi IP restano nell'elenco.";
        return RedirectToPage();
    }

    private async Task LoadNetworksAsync(CancellationToken cancellationToken)
    {
        var all = await db.Networks.AsNoTracking().OrderBy(n => n.Nome).ToListAsync(cancellationToken);
        Reti = all.ConvertAll(n => new NetworkRow(n.Id, n.Nome, n.Cidr, n.Descrizione, n.Attiva, n.CollegataAlServer, DescribeParameters(NetworkParameters.Of(n))));
    }

    private static SettingField Campo(string nome, string chiave, string etichetta) =>
        new(nome, chiave, etichetta, SettingsService.Ranges.Single(r => r.Key == chiave));

    private static string Text(int value) => value.ToString(CultureInfo.InvariantCulture);
}
