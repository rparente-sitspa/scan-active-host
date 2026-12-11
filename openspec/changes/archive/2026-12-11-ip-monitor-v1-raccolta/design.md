# Design

## Context

Il repository oggi contiene un prototipo Node: una CLI con scansione TCP e 9 test. È impostato con:

- Husky, lint-staged, commitlint e Prettier;
- una CI con i check `verifica` e `titolo`;
- release-please di tipo `node`, alla versione 0.1.0, mai rilasciata;
- OpenSpec, validato in CI.

Il server di destinazione è Windows. Il servizio girerà con un account locale senza privilegi di amministratore. Il volume previsto è di circa 10 reti e 1.000 IP.

Le specifiche della V1 propongono .NET 10 LTS, ASP.NET Core, EF Core e SQLite, in un unico servizio Windows. Sul PC di sviluppo è installato l'SDK 10.0.405, l'ultimo della serie 10, supportato fino al 14/11/2028. Per motivazione e perimetro vedi `proposal.md`; per i requisiti vedi `specs/`.

## Goals / Non-Goals

**Goals:**

- Portare il repo a .NET mantenendo le stesse garanzie di qualità della versione Node:
  - formattazione e analisi bloccanti;
  - dipendenze bloccate da un lockfile;
  - action fissate a uno SHA;
  - release automatiche.
- Una struttura che accolga l'interfaccia web del prossimo change senza riorganizzare i progetti.
- Logica di dominio testabile senza rete: tempo, ping, DNS e ARP sostituibili nei test.

**Non-Goals:**

- Pagine web, autenticazione, script di installazione: arrivano con i prossimi change.
- Prestazioni oltre i circa 1.000 IP delle specifiche.
- Compatibilità con Linux del servizio. Il dominio resta portabile, ma ARP e servizio Windows no.

## Decisions

### D1. Tre progetti, un solo processo

```
IpMonitor.slnx
src/IpMonitor.Core/        libreria: dominio, EF Core, ciclo di scansione, sonde di rete
src/IpMonitor.Service/     host ASP.NET Core (SDK Web): worker, servizio Windows, /health
tests/IpMonitor.Core.Tests/
```

- **L'host usa già l'SDK Web**, anche se in questa fase espone solo `/health`. Le Razor Pages del prossimo change si aggiungono allo stesso processo, come vuole l'architettura (un servizio con dentro scanner e sito).
- **Alternativa scartata: dividere dominio, dati e infrastruttura in tre librerie.** Con questo volume aggiunge interfacce di repository senza un beneficio concreto: EF Core è già l'astrazione verso il database.

### D2. Ciclo di scansione con dipendenze sostituibili, database reale nei test

Il ciclo (`ScanCycle`) usa `IpMonitorDbContext` direttamente. Dipende da quattro interfacce: `IPinger`, `IReverseDnsResolver`, `IArpTable`, `ILocalInterfaces`. Il tempo arriva da `TimeProvider`.

- **Nei test:** sonde finte e `FakeTimeProvider`, e un database SQLite vero in un file temporaneo con le migrazioni applicate.
- **Perché:** si verifica il comportamento reale, cioè query, vincoli e migrazioni, senza simulare EF.
- **Alternativa scartata: SQLite in memoria.** Si comporta diversamente su WAL e connessioni concorrenti.

### D3. Ping ICMP con `System.Net.NetworkInformation.Ping`

- **Come funziona:** `SendPingAsync` con timeout, un'istanza per richiesta, e `SemaphoreSlim` per limitare il parallelismo.
  - Su Windows usa `IcmpSendEcho2` e non richiede privilegi di amministratore, quindi va bene per l'account di servizio limitato.
  - Conta solo `IPStatus.Success`: una risposta «destinazione non raggiungibile» da un router è un fallimento (vedi la spec `scansione`).
- **Alternativa scartata: lanciare `ping.exe` e leggerne l'output.** È lento, dipende dalla lingua del sistema e restituisce exit code 0 anche con «destinazione non raggiungibile».

### D4. DNS inverso con la libreria DnsClient

`LookupClient.QueryReverseAsync` distingue tre esiti: nome trovato, nessun record (NXDOMAIN o risposta vuota) ed errore o timeout. Questa distinzione serve alla spec `storico-ip`. La libreria permette anche di indicare il server DNS dalle impostazioni; senza impostazione usa quelli configurati sulle schede di rete.

- **Alternativa scartata: `System.Net.Dns.GetHostEntryAsync`.** Non permette di scegliere il server e su Windows può rispondere da NetBIOS, LLMNR o dal file hosts invece che dal PTR. Inoltre non distingue «nessun record» da «errore».
- **Rischio:** l'ultima versione, la 1.8.0, è del luglio 2024 (licenza Apache-2.0). Vedi Rischi.

### D5. ARP dalla tabella del sistema (`GetIpNetTable2`)

- **Come funziona:** una chiamata P/Invoke a `iphlpapi.dll` legge la tabella dei vicini IPv4 dopo i ping, che la popolano. Si scartano le voci con stato `Unreachable` o `Incomplete` e il MAC tutto zeri. Il codice è marcato `[SupportedOSPlatform("windows")]`; su altri sistemi restituisce una tabella vuota.
- **Alternativa scartata: `arp -a` o `Get-NetNeighbor`.** Bisognerebbe avviare un processo e interpretarne l'output, che dipende dalla lingua del sistema.

### D6. Rete collegata al server

- **Come funziona:** a ogni ciclo si leggono gli indirizzi IPv4 delle interfacce attive con `NetworkInterface.GetAllNetworkInterfaces()`. Una rete è collegata se il suo CIDR contiene uno di quegli indirizzi.
- **Perché si ricalcola a ogni ciclo:** le schede del server possono cambiare senza riavviare il servizio.

### D7. Pianificazione: un solo worker e un canale

- **Come funziona:** `ScanScheduler`, un `BackgroundService`, esegue i cicli in sequenza. Il prossimo ciclo è fissato a «inizio dell'ultimo ciclo + intervallo»; l'intervallo viene riletto dalle impostazioni a ogni giro. Il worker attende la scadenza oppure una richiesta di scansione immediata, che arriva su un `Channel` con capacità 1.
- **Perché i cicli non si sovrappongono:** c'è un solo consumatore. Se una richiesta arriva durante un ciclo, un flag `IsRunning` la respinge con «ciclo già in corso».
- **Al riavvio:** i cicli rimasti senza fine vengono chiusi come `interrotto` (spec `scansione`).
- **Alternativa scartata: Quartz.NET o Hangfire.** Una dipendenza in più per un solo job periodico.

### D8. Database: SQLite in WAL, migrazioni EF all'avvio

- **Connessione:** il file è indicato in `appsettings.json` (`ConnectionStrings:IpMonitor`), con `journal_mode=WAL` così le pagine web leggono mentre lo scanner scrive. Le migrazioni vengono applicate all'avvio con `Database.MigrateAsync()`, come chiedono le specifiche per gli aggiornamenti.
- **Tabelle di questo change:** `networks`, `ip_addresses`, `scan_runs`, `ping_samples`, `daily_presence`, `hostname_history`, `settings`.
  - Con il change web arrivano `users` e `ip_status`.
  - Nomi in snake_case come nelle specifiche, tramite una convenzione nel `DbContext`.
- **Orari:** tutti gli orari sono `DateTime` UTC. `daily_presence.data` è un `DateOnly` calcolato con il fuso del server (`TimeZoneInfo.Local`). Così si rispettano entrambi i requisiti di `storico-ip`: orari univoci e giorno locale.
- **Indici:**
  - `ip_addresses(indirizzo)` univoco su tutto il database, più un indice su `network_id`. Un indirizzo ha una sola riga e un solo storico: se un IP lasciato fuori da una rete ristretta viene poi coperto da un'altra rete, la sua riga passa alla rete che lo scansiona;
  - `ping_samples(scan_run_id)` e `ping_samples(ip_id, scan_run_id)`;
  - `daily_presence(ip_id, data)` come chiave primaria;
  - `hostname_history(ip_id, visto_fino_al)`.
- **Indirizzo IP:** salvato come testo e come intero a 32 bit (`indirizzo_num`), per ordinare e filtrare per intervallo.
- **Scrittura di un ciclo:** una sola transazione alla fine, con inserimento dei campioni in blocco, aggiornamento di `ip_addresses`, upsert di `daily_presence` e aggiornamento dello storico nomi. 1.000 righe per transazione sono trascurabili per SQLite.
- **Pulizia:** dopo il ciclo, `ExecuteDeleteAsync` sui campioni dei cicli più vecchi del periodo di conservazione, a blocchi di 50.000 righe per non tenere bloccato il file a lungo.
- **Alternativa scartata: SQL Server Express.** Un'installazione e un servizio in più; le specifiche chiedono un solo file.

### D9. Impostazioni in tabella chiave/valore con un tipo per leggerle

- **Come funziona:** `settings(chiave, valore)` contiene i valori modificabili. `ScanSettings` li legge con valori predefiniti e controlla gli intervalli ammessi (spec `scansione`).
- **Separazione da `appsettings.json`:** il file resta solo per ciò che serve prima del database, cioè porta e percorso del file. Questo rispetta la divisione indicata nelle specifiche.

### D10. Metriche calcolate al momento, non salvate

- **Da dove arrivano:**
  - `MetricsCalculator` calcola giorni di presenza e tasso di risposta dalle righe di `daily_presence` degli ultimi N giorni;
  - ultimo e primo collegamento arrivano da `ip_addresses`.
- **Come si comporta:** è una funzione pura (righe e data di oggi in ingresso, metriche in uscita), testabile senza database. La query aggrega lato SQL per tutti gli IP in una volta: al massimo circa 1.000 × 30 righe.
- **Alternativa scartata: colonne precalcolate.** Andrebbero ricalcolate quando cambia N, e N è un filtro che l'amministratore modifica.

### D11. Strumenti e CI

- **Versioni dell'SDK e dei pacchetti:**
  - `global.json` fissa l'SDK 10.0.405 con `rollForward: latestPatch`, l'equivalente di `.nvmrc`;
  - `Directory.Build.props` imposta per tutti i progetti `net10.0`, `Nullable`, `TreatWarningsAsErrors`, `AnalysisLevel=latest-recommended`, `EnforceCodeStyleInBuild`, la `Version` con il marcatore `x-release-please-version`, `RestorePackagesWithLockFile` e `NuGetAuditMode=all`;
  - `Directory.Packages.props` gestisce le versioni centralmente;
  - `nuget.config` ha la sola sorgente nuget.org, con `packageSourceMapping`.
- **Pacchetti:** EF Core, hosting e TimeProvider.Testing alla serie 10.0.x, perché la 11.x richiede .NET 11, che non è LTS. xUnit v3 per i test.
- **npm:** resta solo per gli strumenti di sviluppo. Escono ESLint e `globals`. Gli script diventano:
  - `lint`: `dotnet format --verify-no-changes` e `prettier --check .`;
  - `test`: `dotnet test`;
  - `spec`: invariato.
  - lint-staged lancia `dotnet format --include` sui `.cs` in staging.
- **`ci.yml`:** gira su `windows-latest`, perché ARP e servizio sono specifici di Windows ed è il sistema del server. Il job si chiama ancora `verifica`, così il ruleset non cambia. I passi sono:
  1. checkout;
  2. setup-node;
  3. setup-dotnet (v6.1.0, fissato a uno SHA) con `global-json-file`;
  4. `npm ci`;
  5. `dotnet restore --locked-mode`, l'equivalente di `npm ci`;
  6. `dotnet build --no-restore -c Release`, con gli avvisi trattati come errori;
  7. `npm run lint`;
  8. `dotnet test --no-build -c Release`;
  9. `npm run spec`.
- **release-please:** resta di tipo `node`, che aggiorna `package.json` e il lockfile npm, con `extra-files` per `Directory.Build.props`. Il manifest resta a 0.1.0.
- **Dependabot:** si aggiunge l'ecosistema `nuget`, con cooldown di 3 giorni e prefissi `fix`/`chore`, e un gruppo per i pacchetti dei test. Gestisce `Directory.Packages.props`.
- **Alternativa scartata: Husky.Net e commitlint in .NET.** Sono meno diffusi; npm è già presente per OpenSpec e release-please.

## Risks / Trade-offs

- **[DnsClient senza release dal 2024]** → La libreria è stabile e molto usata, ed è isolata dietro `IReverseDnsResolver`. Se diventasse un problema, si sostituisce con una query PTR su UDP scritta a mano (circa 150 righe) senza toccare il resto.
- **[CI su Windows più lenta di Linux]** → Nei repo pubblici è gratuita. Si accetta un job di qualche minuto in cambio di test sul sistema reale.
- **[Ping senza risposta per un firewall sul dispositivo]** → Alcuni dispositivi, come i PC Windows con il firewall attivo, non rispondono al ping. Le specifiche lo accettano. Il MAC da ARP mitiga solo sulle reti collegate, perché la voce ARP compare anche se il ping viene filtrato. La V1 però registra il MAC solo per gli IP che rispondono, come chiede la spec.
- **[SQLite e scritture concorrenti]** → Lo scanner è l'unico che scrive in massa, e la modalità WAL permette letture in parallelo. Le scritture dal web (impostazioni, stato) saranno brevi; si imposta `busy_timeout` a 5 secondi.
- **[Volume di `ping_samples`]** → Con 180 giorni di conservazione si arriva a circa 4,4 milioni di righe, cioè qualche centinaio di MB, gestibile da SQLite. La pulizia a blocchi evita blocchi lunghi del file.
- **[Rete grande per errore]** → Il limite a /20 è un'ipotesi ragionevole per «circa 10 VLAN e 1.000 dispositivi». Se servisse di più è una costante, ma cambiarlo modifica la spec `gestione-reti`.

## Migration Plan

1. Tutto in un'unica PR `feat: IP Monitor V1 – raccolta dei dati`, con rimozione del prototipo, nuova soluzione e aggiornamento della CI. Il check `verifica` conserva il nome, quindi il ruleset non va toccato.
2. Non c'è nessun dato da migrare: lo storico parte da zero, come concordato.
3. Rollback: revert della PR. Il prototipo Node non è mai stato rilasciato.
4. Finché non arriva il change di installazione, il servizio si prova con `dotnet run --project src/IpMonitor.Service`. Il database viene creato nella cartella `data/`, esclusa da Git.

## Open Questions

- Dove mettere la cartella dati sul server (es. `C:\ProgramData\IpMonitor`). La si decide nel change di installazione; qui è solo una voce di `appsettings.json`.
