# Design

## Context

La fase di raccolta (`ip-monitor-v1-raccolta`) ha già costruito:

- `IpMonitor.Core`: entità e `IpMonitorDbContext`, servizi `NetworkService`, `SettingsService` e `MetricsService`, ciclo e `ScanScheduler`, con `RequestImmediateScan()` e `IsRunning`;
- `IpMonitor.Service`: un host ASP.NET Core che espone solo `/health` e ascolta su `localhost:5080`.

Le metriche si calcolano al momento (D10 della raccolta). Gli orari sono salvati in UTC; il giorno della presenza usa il fuso del server.

Vincoli che guidano le scelte:

- circa 1.000 IP, pochi utenti contemporanei, un solo server Windows;
- HTTP per ora, con il passaggio ad HTTPS che deve richiedere solo configurazione;
- nessuna dipendenza nuova a runtime; per i test è approvato `Microsoft.AspNetCore.Mvc.Testing`;
- ogni modifica ha il suo test, scritto prima del codice.

## Goals / Non-Goals

**Goals:**

- pagine generate dal server, senza JavaScript, così il sito resta semplice da mantenere e funziona con una CSP rigida;
- logica di filtri, riepilogo, CSV, utenti e stato in `IpMonitor.Core`, testabile con SQLite reale e `FakeTimeProvider`; le pagine restano sottili;
- un'unica definizione delle colonne dell'elenco, usata sia dalla pagina sia dal CSV, così le due viste non possono divergere.

**Non-Goals:**

- API JSON o un frontend separato;
- paginazione dell'elenco IP: 1.000 righe stanno comodamente in una pagina, e l'Excel di oggi le mostra tutte;
- personalizzazione grafica, tema scuro, adattamento a schermi piccoli oltre al minimo.

## Decisions

### D1. Razor Pages nel servizio, query nel Core

Le pagine sono Razor Pages in `IpMonitor.Service/Pages`. Ogni pagina chiama un servizio del Core che restituisce un modello già pronto:

- `IpListService`: elenco filtrato e ordinato;
- `SummaryService`: riepilogo e tab Reti, con gli IP usati e liberi di ogni rete calcolati da `NetworkUsage` (D16);
- `IpDetailService`: dettaglio;
- `UserService`: utenti e password;
- `IpStatusService`: stato manuale;
- `HomeNetworksService`: reti scelte per la home di ogni utente (D16);
- `ScanHistoryService`: storico, dettaglio ed eliminazione dei cicli (D18).

Alternativa scartata: query EF scritte nei `PageModel`. Si possono testare solo avviando il sito, e la logica dei filtri finirebbe sparsa tra le pagine.

### D2. Elenco filtrato in memoria

`IpListService` carica in due query tutte le righe (IP, rete, stato manuale) e le metriche, con l'aggregazione già esistente di `MetricsService`. Poi filtra e ordina in C#.

Il motivo è il volume: con 1.000 IP è irrilevante. In più, i "giorni fa" dipendono dal fuso del server, e il filtro sui nomi duplicati richiede un conteggio su tutto l'insieme. In SQL entrambi sarebbero complicati.

Il riepilogo usa le stesse righe, così i suoi conteggi coincidono per costruzione con l'elenco filtrato (spec `riepilogo-reti`, collegamento all'elenco). Anche IP usati e liberi (D16) si calcolano da queste righe.

Alternativa scartata: filtri tradotti in SQL. Si ottiene più velocità che non serve, al prezzo di due implementazioni dei "giorni fa".

### D3. Filtri nell'indirizzo

`IpListFilter` è un record con un metodo `Parse(IQueryCollection)` e uno `ToQuery()`. Un valore non valido viene ignorato, non causa un errore.

I parametri sono in italiano:

- `rete` (ripetibile);
- `visto` (`entro`, `oltre`, `mai`) con `giorni`;
- `presenza_sotto`;
- `q`;
- `senza_nome`;
- `nome_duplicato`;
- `stato` (ripetibile, `nessuno` compreso);
- `ordina` e `verso`.

Il modulo dei filtri usa GET. I link del riepilogo, le intestazioni ordinabili e il link "Esporta CSV" si costruiscono con `ToQuery()`.

### D4. CSV scritto a mano

`CsvWriter` nel Core scrive il file così:

- UTF-8 con BOM, separatore `;`, righe CRLF;
- virgolette solo dove servono;
- apostrofo davanti ai valori che iniziano con `=`, `+`, `-`, `@`, tabulazione o ritorno a capo, come raccomanda OWASP per la CSV injection.

Le colonne vengono da `IpListColumns`, la stessa definizione usata dalla tabella HTML. Il nome del file è `ip-monitor-AAAAMMGG-HHmm.csv`.

Alternativa scartata: CsvHelper. È una dipendenza in più per un formato che qui ha poche regole.

### D5. Password con PBKDF2 della libreria standard

L'hash usa `Rfc2898DeriveBytes.Pbkdf2`, con questi parametri:

- HMAC-SHA256, 600.000 iterazioni, come raccomandato da OWASP;
- salt casuale di 16 byte, hash di 32 byte.

Il valore salvato ha la forma `pbkdf2-sha256$<iterazioni>$<salt>$<hash>` in Base64. Così in futuro si possono alzare le iterazioni senza invalidare le password esistenti. Il confronto usa `CryptographicOperations.FixedTimeEquals`.

Se il nome utente non esiste, il login calcola comunque un hash fittizio. In questo modo il tempo di risposta non rivela quali utenti esistono.

Le iterazioni stanno in `PasswordHashingOptions`, registrate nel container. I test le abbassano tramite DI, mentre in produzione non c'è nessuna chiave di configurazione per cambiarle.

Alternativa scartata: `PasswordHasher<T>` di ASP.NET Core Identity. Funziona, ma vive nel framework web e non nel Core, e il suo formato è meno leggibile.

### D6. Autenticazione con cookie, senza ASP.NET Core Identity

L'autenticazione usa lo schema cookie del framework, con un `UserService` proprio. Identity porterebbe con sé tabelle, pacchetti e funzioni (email, 2FA, token) che la V1 non usa.

Impostazioni del cookie:

- `HttpOnly`, `SameSite=Strict`;
- `SecurePolicy=SameAsRequest`: con HTTPS diventa `Secure` da solo, quindi il passaggio richiede solo configurazione;
- `ExpireTimeSpan` di 8 ore.

Lo scorrimento predefinito rinnova il cookie solo dopo metà della durata. La spec chiede invece "8 ore senza richieste". Per questo `OnValidatePrincipal` imposta `ShouldRenew = true` a ogni richiesta.

Sempre in `OnValidatePrincipal`, il sistema confronta il `security_stamp` del cookie con quello nel database. Lo stamp cambia quando l'utente viene disattivato, quando cambia ruolo o password e quando la password viene reimpostata. Se non coincide, la sessione termina. È una query per richiesta su SQLite, trascurabile.

### D7. Autorizzazione per cartella

- **Politica predefinita:** il fallback richiede un utente autenticato.
- **Pagine pubbliche:** `Account/Accesso` e `/health` sono `AllowAnonymous`.
- **Pagine di amministrazione:** stanno in `Pages/Amministrazione` (Scansioni con dettaglio ed eliminazione, Utenti, Impostazioni), protette con `AuthorizeFolder` e la politica del ruolo amministratore.
- **Tab Reti:** le pagine stanno in `Pages/Reti`. Elenco e dettaglio sono aperti a ogni utente autenticato; Nuova rete e Modifica hanno l'attributo `[Authorize]` con la politica dell'amministratore sul `PageModel`.
- **Comandi nelle pagine aperte a tutti:** Razor Pages non autorizza il singolo handler. Il salvataggio dello stato (dettaglio IP) e l'attivazione o disattivazione (dettaglio rete) controllano il ruolo nell'handler e rispondono con `Forbid()`, quindi con la pagina 403. Il lettore non vede i comandi.
- **Accesso negato:** si risponde con una pagina 403.
- **Cambio password obbligatorio:** è un filtro di pagina globale. Se il cookie porta la claim `deve_cambiare_password`, reindirizza al cambio password, tranne che per quella pagina e per l'uscita. Dopo il cambio il sistema emette un nuovo cookie senza la claim.

### D8. Blocco per utente

Nella tabella `users` ci sono le colonne `tentativi_falliti` e `bloccato_fino_al`. Il tempo viene da `TimeProvider`, così i test coprono i 15 minuti con `FakeTimeProvider`. Una reimpostazione della password da parte dell'amministratore azzera il blocco.

Il blocco vale solo per utente e non per indirizzo IP, come chiede la spec.

### D9. Primo amministratore

`InitializeIpMonitorAsync` crea l'utente "admin" se la tabella `users` è vuota:

- password casuale di 16 caratteri, generata con `RandomNumberGenerator`, da un alfabeto senza caratteri ambigui;
- `deve_cambiare_password` attivo;
- password scritta in un log di livello Warning e nel file `admin-password-iniziale.txt`, nella cartella del database.

Il file viene cancellato quando "admin" cambia la password. Con `dotnet run` il log rende la password visibile subito nel terminale; sul server il file è nella cartella dati, che il change di installazione proteggerà con i permessi.

### D10. Dati: due tabelle nuove, una migrazione

- **`users`:**
  - `id`, `utente`, `utente_normalizzato` (unico, in minuscolo);
  - `hash_password`, `ruolo` (`amministratore` o `lettore`), `attivo`;
  - `deve_cambiare_password`, `tentativi_falliti`, `bloccato_fino_al`;
  - `security_stamp`, `creato_il`.
- **`ip_status`:**
  - `ip_id` (chiave e FK verso `ip_addresses`, con cancellazione a cascata);
  - `stato`: `da_verificare`, `in_uso`, `da_eliminare` o `liberato`, oppure null per "nessuno stato";
  - `nota`, `modificato_da` (nome utente come testo), `modificato_il`.

`modificato_da` è testo e non una FK: lo storico resta leggibile anche se l'utente viene rinominato o disattivato. Gli utenti non si cancellano mai.

La migrazione si chiama `UtentiEStatoIp` e si crea con il comando di `CLAUDE.md`. Non tocca le tabelle esistenti.

Una seconda migrazione, `HomeEScansioniPerRete`, aggiunge:

- **`user_home_networks`:** `user_id` e `network_id`, chiave composta, FK con cancellazione a cascata verso `users` e `networks`;
- **`scan_run_networks`:** `scan_run_id` e `network_id`, chiave composta, FK con cascata verso `scan_runs` e verso `networks`.

I cicli già registrati non hanno righe in `scan_run_networks`: la pagina mostra le reti ricavate dai campioni, se ci sono, altrimenti "non registrate".

### D11. Indirizzi delle pagine

| Pagina                 | Indirizzo                 |
| ---------------------- | ------------------------- |
| Home                   | `/`                       |
| Scelta reti della home | `/home/reti`              |
| Reti                   | `/reti`                   |
| Dettaglio rete         | `/reti/{id}`              |
| Nuova rete             | `/reti/nuova`             |
| Modifica rete          | `/reti/{id}/modifica`     |
| Elenco IP              | `/ip`                     |
| Esportazione           | `/ip/esporta`             |
| Dettaglio IP           | `/ip/{id}`                |
| Scansioni              | `/scansioni`              |
| Dettaglio scansione    | `/scansioni/{id}`         |
| Conferma eliminazione  | `/scansioni/{id}/elimina` |
| Utenti                 | `/utenti`                 |
| Impostazioni           | `/impostazioni`           |
| Login                  | `/accesso`                |
| Uscita                 | `/uscita`, solo POST      |
| Cambio password        | `/password`               |

Il menu mostra Home, Reti ed Elenco IP a tutti; Scansioni, Utenti e Impostazioni solo all'amministratore.

Le rotte sono impostate con `@page "..."` e convenzioni di cartella.

### D12. Calendario di presenza senza JavaScript

Il calendario è una griglia HTML: colonne per settimana, righe per giorno, da lunedì a domenica, come i calendari di contributi. Ogni cella ha una classe tra `presente`, `assente` e `non-scansionato`, e un `title` del tipo "8 risposte su 24 scansioni".

Il modello (`PresenceCalendar`) si costruisce nel Core dai giorni della tabella `daily_presence`, ed è testabile senza browser.

### D13. Interfaccia: un foglio di stile, nessun framework

`wwwroot/css/site.css` è scritto a mano: layout, tabelle, moduli e colori del calendario. Nessun file JavaScript.

I filtri sono un modulo GET, l'ordinamento è fatto di link, e "Scansiona ora" e le modifiche sono moduli POST.

Alternativa scartata: Bootstrap o htmx. Comodi, ma aggiungono file da aggiornare, e la CSP con `script-src 'none'` non sarebbe più possibile.

### D14. Intestazioni di sicurezza e lingua

Un middleware aggiunge a ogni risposta:

- `Content-Security-Policy`: `default-src 'self'; script-src 'none'; frame-ancestors 'none'; form-action 'self'; base-uri 'none'`;
- `X-Content-Type-Options: nosniff`;
- `X-Frame-Options: DENY`;
- `Referrer-Policy: same-origin`.

Razor codifica l'output, e questo copre la nota mostrata come testo. La cultura delle richieste è `it-IT`, quindi date in `dd/MM/yyyy HH:mm` e numeri con la virgola.

Gli orari si convertono con l'helper `ServerTime`, basato sul `TimeZoneInfo` già registrato.

### D15. Test del sito con WebApplicationFactory

Il nuovo progetto `tests/IpMonitor.Service.Tests` usa `WebApplicationFactory<Program>`, con un `public partial class Program` per renderlo visibile. Nei test:

- **Database:** un file SQLite temporaneo, come `TestDatabase` nei test del Core;
- **Sonde e scansioni:** sonde finte; `ScanScheduler` resta tra i servizi ospitati ma con un `IScanRunner` che non fa nulla, e le pagine parlano con un `IScanControl` finto che registra le reti chieste. Così i test non fanno scansioni vere e "Scansiona ora" si prova anche con un ciclo già in corso;
- **Tempo:** `FakeTimeProvider`, sia per il Core sia per lo schema cookie (`AuthenticationOptions.TimeProvider`), così la scadenza delle 8 ore si prova senza aspettare;
- **Password:** iterazioni PBKDF2 basse;
- **Antiforgery:** un helper fa il login leggendo il token dal modulo.

I test di prestazioni (1.000 IP con 180 giorni) stanno nei test del Core, su `IpListService` e sul CSV. Hanno la soglia di 2 secondi della spec e il tratto `Prestazioni`.

### D16. Home: uso delle reti e scelta per utente

`NetworkUsage.Compute`, un calcolo senza database, conta per ogni rete gli IP usati dalle righe di `IpListService.LoadAllAsync` (D2). `SummaryService` lo usa per ogni rete, e la home e il tab Reti leggono il risultato dal riepilogo:

- una riga conta se l'indirizzo sta nel CIDR attuale della rete;
- è usata se lo stato è "In uso", oppure se `GiorniFa <= 180` e lo stato non è "Liberato";
- i liberi sono il numero di indirizzi host del CIDR, con la stessa regola dello scanner (/31 e /32 compresi), meno gli usati.

I 180 giorni sono una costante (`NetworkUsage.UsedWithinDays`), non un'impostazione: la spec li fissa, e una regola in più nelle Impostazioni non serve finché nessuno la chiede.

La barra è un elemento `<meter>`, che non richiede stili in linea e rispetta la CSP `style-src 'self'`. Accanto c'è la percentuale come testo, arrotondata all'intero.

`HomeNetworksService` legge e salva le righe di `user_home_networks`:

- senza righe, la home usa le prime 9 reti attive in ordine di nome;
- il salvataggio sostituisce tutte le righe dell'utente in una transazione, e rifiuta più di 9 reti;
- salvare senza reti cancella le righe e quindi torna al predefinito: non serve un campo in più per distinguere "mai scelto".

La pagina `/home/reti` è un modulo con una casella per rete, aperto a ogni utente autenticato, e modifica solo le righe dell'utente della sessione.

### D17. Scansione immediata su reti scelte

`IScanControl.RequestImmediateScan` riceve un insieme facoltativo di id di rete; `null` significa tutte le reti attive. Lo scheduler conserva la richiesta in attesa e la passa a `IScanRunner.RunCycleAsync`. Il ciclo pianificato passa sempre `null`.

`ScanCycle` filtra le reti attive con l'insieme ricevuto, al momento dell'avvio: una rete disattivata nel frattempo resta esclusa. Il ciclo scrive in `scan_run_networks` le reti effettivamente scansionate.

Il resto del ciclo non cambia: presenza giornaliera, campioni e metriche contano solo gli IP scansionati, quindi un ciclo parziale non abbassa il tasso di risposta delle reti escluse.

### D18. Dettaglio ed eliminazione di un ciclo

Il dettaglio di un ciclo unisce `ping_samples` con `ip_addresses` e `networks`: per rete, controllati e risposte; per IP, esito e RTT, in ordine di `indirizzo_num`. Se il ciclo non ha campioni ed è più vecchio della conservazione, la pagina lo dice.

L'eliminazione, in `ScanHistoryService.DeleteAsync`, avviene in una sola transazione:

1. rifiuta se lo scheduler ha un ciclo in corso, se il ciclo non è concluso o se è più vecchio della conservazione;
2. legge i campioni del ciclo;
3. per il giorno del ciclo, nel fuso del server, toglie una scansione a ogni IP campionato e una risposta a chi ha risposto; cancella le righe di `daily_presence` che restano a zero scansioni;
4. cancella campioni, righe di `scan_run_networks` e il ciclo;
5. per gli IP che hanno risposto nel ciclo ricalcola:
   - ultimo collegamento e RTT dal campione riuscito più recente rimasto (inizio del suo ciclo);
   - se non ce ne sono, l'ultimo collegamento è la mezzanotte, nel fuso del server, dell'ultimo giorno con risposte in `daily_presence`, senza RTT;
   - il primo collegamento, solo se coincideva con l'inizio del ciclo eliminato, dal campione riuscito più vecchio rimasto, oppure null;
   - se non resta nessuna risposta, l'IP torna "mai visto".

Nome DNS, storico dei nomi e MAC non si toccano: non sono legati a un ciclo, e ricostruirli richiederebbe dati che non si conservano.

Il controllo "ciclo in corso" e l'eliminazione non sono atomici rispetto allo scheduler. Per questo l'eliminazione prende lo stesso lock dello scheduler (`IScanControl.TryRunExclusiveAsync`), così un ciclo non può partire a metà.

La pagina `/scansioni/{id}/elimina` mostra in GET cosa verrà cancellato e in POST esegue. Il servizio scrive un log di livello Warning con il ciclo e l'utente.

## Risks / Trade-offs

- **[Password del primo amministratore nel log]** Su Windows, il registro eventi delle applicazioni è leggibile dagli utenti del server. → La password vale una volta sola: va cambiata al primo accesso, e solo allora il sito è utilizzabile. Il change di installazione proteggerà la cartella dati, e il README indicherà di cambiarla subito.
- **[Blocco usato per impedire l'accesso all'amministratore]** Chi conosce il nome "admin" può bloccarlo con 5 tentativi. → Dura solo 15 minuti, e il sito sarà raggiungibile solo dalla subnet degli amministratori. Un secondo amministratore può reimpostare la password.
- **[HTTP]** Finché non c'è HTTPS, password e cookie viaggiano in chiaro. → In questo change il sito resta su `localhost`. L'apertura in rete, limitata alla subnet IT, arriva con il change di installazione.
- **[Cookie rinnovato a ogni richiesta]** Ogni risposta riscrive il cookie. → È un costo trascurabile, che serve a rispettare la regola delle "8 ore di inattività".
- **[Test di prestazioni su una CI condivisa]** I runner di GitHub hanno tempi variabili. → La soglia di 2 secondi è molto sopra il tempo atteso, che è inferiore a 300 ms. Se diventasse instabile, il test resta eseguibile in locale con il filtro sul tratto.
- **[Eliminazione di un ciclo irreversibile]** Un clic sbagliato cancella dati di presenza. → Solo l'amministratore la può fare, passando da una pagina di conferma; il log registra chi e quando. Per recuperare serve la copia del database.
- **[Ultimo collegamento ricostruito al giorno]** Se l'ultima risposta rimasta è fuori dalla conservazione, l'ora esatta è persa. → I "giorni fa" dipendono solo dal giorno, quindi filtri e conteggi restano corretti; il dettaglio mostra la mezzanotte di quel giorno.
- **[600.000 iterazioni PBKDF2]** Ogni login costa circa 0,3 s di CPU. → Con pochi utenti è accettabile, e rende costosi gli attacchi offline.

## Migration Plan

1. All'avvio le migrazioni `UtentiEStatoIp` e `HomeEScansioniPerRete` creano le quattro tabelle; i dati raccolti restano intatti.
2. Viene creato "admin". La password è nel log e nel file `admin-password-iniziale.txt`.
3. Rollback: si ferma il servizio, si ripristina la copia del file del database fatta prima dell'aggiornamento e si rimette la versione precedente. La versione precedente non conosce le nuove tabelle, quindi senza ripristino le ignorerebbe comunque.
