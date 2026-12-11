namespace IpMonitor.Core.Data;

// Nomi delle proprietà in italiano: diventano le colonne in snake_case descritte nelle specifiche.
// Tutti i DateTime sono in UTC.

/// <summary>Una rete da scansionare.</summary>
public class Network
{
    public int Id { get; set; }

    public required string Nome { get; set; }

    /// <summary>CIDR normalizzato all'indirizzo di rete, per esempio 10.100.2.0/24.</summary>
    public required string Cidr { get; set; }

    public string? Descrizione { get; set; }

    public bool Attiva { get; set; } = true;

    /// <summary>Calcolato a ogni ciclo: il CIDR contiene un indirizzo di un'interfaccia del server.</summary>
    public bool CollegataAlServer { get; set; }

    public DateTime CreataIl { get; set; }

    // Parametri propri della rete (design D19): null vuol dire "usa il predefinito delle impostazioni".

    public int? IntervalloMinuti { get; set; }

    public int? Parallelismo { get; set; }

    public int? TimeoutMs { get; set; }

    public int? Tentativi { get; set; }

    public string? ServerDns { get; set; }

    public int? ConservazioneGiorni { get; set; }

    public int? FinestraMetricheGiorni { get; set; }
}

/// <summary>Stato corrente di un indirizzo IP. Un indirizzo ha una sola riga in tutto il database.</summary>
public class IpAddress
{
    public int Id { get; set; }

    public int NetworkId { get; set; }

    public Network? Network { get; set; }

    public required string Indirizzo { get; set; }

    /// <summary>L'indirizzo come numero a 32 bit, per ordinare e filtrare per intervallo.</summary>
    public long IndirizzoNum { get; set; }

    public DateTime? PrimoVisto { get; set; }

    public DateTime? UltimoVisto { get; set; }

    public double? UltimoRttMs { get; set; }

    public string? HostnameCorrente { get; set; }

    public string? Mac { get; set; }

    public DateTime? MacVistoIl { get; set; }
}

public enum ScanOutcome
{
    Ok,
    Errore,
    Interrotto,
}

/// <summary>Un ciclo di scansione. Senza <see cref="Fine"/> e <see cref="Esito"/> è in corso.</summary>
public class ScanRun
{
    public int Id { get; set; }

    public DateTime Inizio { get; set; }

    public DateTime? Fine { get; set; }

    public ScanOutcome? Esito { get; set; }

    public int IpControllati { get; set; }

    public int IpAttivi { get; set; }
}

/// <summary>Esito del ping di un IP in un ciclo. Conservato per un periodo limitato.</summary>
public class PingSample
{
    public int ScanRunId { get; set; }

    public int IpId { get; set; }

    public bool Riuscito { get; set; }

    public double? RttMs { get; set; }
}

/// <summary>Riepilogo di un IP in un giorno (fuso del server). Non viene mai cancellato.</summary>
public class DailyPresence
{
    public int IpId { get; set; }

    public DateOnly Data { get; set; }

    public int Scansioni { get; set; }

    public int Risposte { get; set; }
}

/// <summary>Un nome DNS visto per un IP. Senza <see cref="VistoFinoAl"/> è il nome corrente.</summary>
public class HostnameHistory
{
    public int Id { get; set; }

    public int IpId { get; set; }

    public required string Hostname { get; set; }

    public DateTime VistoDal { get; set; }

    public DateTime? VistoFinoAl { get; set; }
}

/// <summary>Un'impostazione modificabile dall'interfaccia.</summary>
public class Setting
{
    public required string Chiave { get; set; }

    public required string Valore { get; set; }
}

/// <summary>Un utente del sito (spec accesso-utenti). Gli utenti non si cancellano: si disattivano.</summary>
public class User
{
    public int Id { get; set; }

    /// <summary>Il nome come è stato scritto alla creazione, mostrato nelle pagine.</summary>
    public required string Utente { get; set; }

    /// <summary>Il nome in minuscolo: unico, usato per il login senza distinzione di maiuscole.</summary>
    public required string UtenteNormalizzato { get; set; }

    public required string HashPassword { get; set; }

    /// <summary>"amministratore" o "lettore" (<see cref="Users.Roles"/>).</summary>
    public required string Ruolo { get; set; }

    public bool Attivo { get; set; } = true;

    public bool DeveCambiarePassword { get; set; }

    public int TentativiFalliti { get; set; }

    public DateTime? BloccatoFinoAl { get; set; }

    /// <summary>Cambia a ogni modifica che deve chiudere le sessioni aperte (design D6).</summary>
    public required string SecurityStamp { get; set; }

    public DateTime CreatoIl { get; set; }
}

/// <summary>Stato manuale di un IP (spec stato-ip). Senza riga, o con stato null, l'IP non ha stato.</summary>
public enum IpState
{
    DaVerificare,
    InUso,
    DaEliminare,
    Liberato,
}

/// <summary>Stato e nota di un IP, con l'ultima modifica.</summary>
public class IpStatus
{
    public int IpId { get; set; }

    public IpState? Stato { get; set; }

    public string? Nota { get; set; }

    /// <summary>Nome dato all'IP dall'amministratore; prevale sul nome DNS. Null: si usa il nome DNS.</summary>
    public string? Nome { get; set; }

    /// <summary>Nome dell'utente come testo: resta leggibile anche se l'utente viene disattivato.</summary>
    public required string ModificatoDa { get; set; }

    public DateTime ModificatoIl { get; set; }
}

/// <summary>Una rete scelta da un utente per la propria home (spec home). Senza righe la home usa le reti predefinite.</summary>
public class UserHomeNetwork
{
    public int UserId { get; set; }

    public int NetworkId { get; set; }
}

/// <summary>Una rete scansionata in un ciclo (spec scansione, registro dei cicli).</summary>
public class ScanRunNetwork
{
    public int ScanRunId { get; set; }

    public int NetworkId { get; set; }
}
