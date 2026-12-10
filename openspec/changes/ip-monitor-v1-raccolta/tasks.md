# Tasks

## 1. Migrazione del repository a .NET

- [x] 1.1 Rimuovere il prototipo Node (`src/*.js`, `test/*.js`, `bin` e `start` in `package.json`) e verificare con `git status` che non restino file JavaScript dell'app
- [x] 1.2 Aggiungere `global.json` (SDK 10.0.405, `rollForward: latestPatch`) e verificare che `dotnet --version` nella cartella restituisca 10.0.405
- [x] 1.3 Aggiungere `Directory.Build.props`, `Directory.Packages.props` e `nuget.config` come in design D11, poi verificare con `dotnet restore` che produca `packages.lock.json`
- [x] 1.4 Creare `IpMonitor.slnx` con `src/IpMonitor.Core`, `src/IpMonitor.Service` (SDK Web) e `tests/IpMonitor.Core.Tests` (xUnit v3), e verificare che `dotnet build -c Release` passi senza avvisi
- [x] 1.5 Aggiornare `.gitignore` (`bin/`, `obj/`, `TestResults/`, `.vs/`, `*.user`, `data/`) e `.editorconfig` (regole C# con indentazione a 4 e stile `dotnet`), e verificare che `dotnet format --verify-no-changes` passi
- [x] 1.6 Aggiornare `package.json`:
  - nome `ip-monitor`;
  - script `lint`, `format`, `test`, `spec`;
  - rimozione di ESLint, `globals` ed `eslint.config.js`;
  - lint-staged con `dotnet format --include` per `*.cs`.

  Verificare che un commit con un `.cs` formattato male venga corretto dall'hook.

- [x] 1.7 Fissare `actions/setup-dotnet` v6.1.0 a uno SHA verificato con `git ls-remote`. Aggiornare `ci.yml` (`windows-latest` e i passi di design D11), lasciando il job `verifica`, e verificare la sintassi del workflow con `npx prettier --check`
- [x] 1.8 Aggiungere a `dependabot.yml` l'ecosistema `nuget` con cooldown, e a `release-please-config.json` l'`extra-files` per `Directory.Build.props`. Verificare con `npm run lint` che i file siano validi
- [x] 1.9 Riscrivere:
  - `README.md`: scopo, requisiti, avvio con `dotnet run`, test;
  - `CONTRIBUTING.md`: preparazione con l'SDK .NET, comandi;
  - `CLAUDE.md`: struttura .NET e regole;
  - il `context` in `openspec/config.yaml`.

  Verificare che i comandi documentati funzionino come scritti.

- [x] 1.10 Aggiungere `ms-dotnettools.csdevkit` a `.vscode/extensions.json`

## 2. Reti e indirizzi (spec `gestione-reti`)

- [x] 2.1 Implementare `Cidr`:
  - parsing IPv4 con normalizzazione all'indirizzo di rete;
  - rifiuto di IPv6 e valori non validi;
  - elenco degli host (esclusi rete e broadcast fino a /30);
  - contenimento di un indirizzo e sovrapposizione tra due CIDR.

  Verificare con i test di parsing, /24, /30, /31, /32 e sovrapposizioni.

- [x] 2.2 Implementare la validazione delle reti (nome obbligatorio, limite /20, nessuna sovrapposizione con reti esistenti, anche disattivate) e verificare con un test per ogni scenario della spec

## 3. Database (spec `storico-ip`, `scansione`)

- [x] 3.1 Definire le entità e `IpMonitorDbContext`:
  - le sette tabelle di design D8 in snake_case;
  - orari UTC;
  - `DateOnly` per `daily_presence`;
  - gli indici di design D8.

  Verificare con un test che le tabelle e gli indici esistano dopo la migrazione.

- [x] 3.2 Creare la migrazione iniziale con `dotnet ef migrations add Iniziale` e verificare che `MigrateAsync` su un file nuovo crei lo schema
- [x] 3.3 Configurare WAL e `busy_timeout` all'apertura della connessione, e verificare con un test che `PRAGMA journal_mode` restituisca `wal`
- [x] 3.4 Implementare `ScanSettings`:
  - lettura con i valori predefiniti;
  - scrittura con validazione degli intervalli: intervallo, parallelismo, timeout, tentativi, server DNS, conservazione e finestra delle metriche.

  Verificare con i test su primo avvio e valore fuori intervallo.

- [x] 3.5 Preparare una fixture di test con un database SQLite in un file temporaneo, migrato e cancellato alla fine, e verificare che i test del gruppo 3 la usino
- [x] 3.6 Implementare `NetworkService` (aggiungi, modifica, attiva, disattiva) sopra il `DbContext`, usando la validazione del task 2.2. Verificare con i test di modifica del CIDR, disattivazione e riattivazione senza duplicati

## 4. Sonde di rete (spec `scansione`)

- [x] 4.1 Implementare `IcmpPinger`:
  - `SendPingAsync` con timeout;
  - tentativi ripetuti fino al numero impostato;
  - solo `IPStatus.Success` conta come riuscito;
  - RTT registrato.

  Verificare con i test su `127.0.0.1` (risponde) e `192.0.2.1` (non risponde).

- [x] 4.2 Implementare `DnsClientReverseResolver`, con server di sistema o impostato e i tre esiti trovato, nessun record ed errore. Normalizzare i nomi in minuscolo e senza punto finale. Verificare con i test sulla normalizzazione e sulla classificazione degli esiti
- [x] 4.3 Implementare `WindowsArpTable` (P/Invoke `GetIpNetTable2`, scarto di voci non valide e MAC a zero, formato `00-11-22-33-44-55`) e verificare con un test su Windows che la lettura non fallisca e restituisca MAC ben formati
- [x] 4.4 Implementare `LocalInterfaces` (indirizzi IPv4 delle interfacce attive) e verificare con un test che contenga `127.0.0.1` oppure un indirizzo della macchina

## 5. Ciclo di scansione (spec `scansione`, `storico-ip`)

- [x] 5.1 Implementare `ScanCycle`:
  - apertura del ciclo in `scan_runs`;
  - reti attive;
  - calcolo di "collegata al server";
  - creazione degli IP mancanti;
  - ping in parallelo entro il limite impostato.

  Verificare con sonde finte: 254 IP creati alla prima scansione, nessun duplicato alla seconda, parallelismo mai superato.

- [x] 5.2 Aggiornare lo stato corrente dell'IP (primo e ultimo collegamento, RTT) e salvare i campioni. Verificare con i test sugli scenari "prima risposta", "risposta successiva" e "nessuna risposta"
- [x] 5.3 Leggere i MAC dalla cache ARP, solo per le reti collegate e gli IP che hanno risposto. Verificare con i test sugli scenari MAC trovato, non trovato e rete instradata
- [x] 5.4 Eseguire le ricerche PTR per tutti gli IP e aggiornare lo storico dei nomi (apertura, chiusura, cambio, nessun record, errore DNS). Verificare con un test per ogni scenario di `storico-ip`
- [x] 5.5 Aggiornare `daily_presence` con il giorno nel fuso del server. Verificare con i test su più cicli nello stesso giorno e su un ciclo alle 23:59, usando `FakeTimeProvider` e un fuso orario fissato nel test
- [x] 5.6 Chiudere il ciclo con esito, IP controllati e IP attivi, ed esito "errore" se c'è un'eccezione. Verificare con i test sul ciclo completato e su un ciclo con un errore simulato
- [x] 5.7 Cancellare i campioni più vecchi del periodo di conservazione, a blocchi. Verificare con un test che lasci i campioni recenti e mantenga presenza giornaliera, storico dei nomi e cicli

## 6. Pianificazione e host (spec `scansione`)

- [x] 6.1 Implementare `ScanScheduler`:
  - primo ciclo entro un minuto dall'avvio;
  - ciclo successivo all'inizio del precedente più l'intervallo, riletto a ogni giro;
  - nessuna sovrapposizione.

  Verificare con i test basati su `FakeTimeProvider` per l'intervallo predefinito, l'intervallo modificato e un ciclo più lungo dell'intervallo.

- [x] 6.2 Implementare la richiesta di scansione immediata (`Channel` con capacità 1, rifiuto con "ciclo già in corso") e verificare con i test sugli scenari della spec
- [x] 6.3 All'avvio, segnare come "interrotto" i cicli rimasti senza fine, e verificare con un test
- [x] 6.4 Configurare `Program.cs`:
  - migrazioni all'avvio;
  - `UseWindowsService`;
  - registrazione delle dipendenze;
  - endpoint `/health`;
  - log su console ed Event Log;
  - database in `appsettings.json`;
  - reti di prova in `appsettings.Development.json`, caricate solo in sviluppo e solo con la tabella vuota.

  Verificare che `dotnet run` crei il database e risponda su `/health`.

## 7. Metriche (spec `metriche-ip`)

- [ ] 7.1 Implementare `MetricsCalculator` come funzione pura:
  - ultimo collegamento con i giorni trascorsi;
  - primo collegamento;
  - giorni di presenza su giorni scansionati;
  - tasso di risposta, oppure "non disponibile".

  Verificare con un test per ogni scenario della spec.

- [ ] 7.2 Implementare la query che carica le metriche di tutti gli IP in una sola volta, aggregando `daily_presence` negli ultimi N giorni. Verificare con un test su database che confronti il risultato con `MetricsCalculator`

## 8. Verifica d'insieme

- [x] 8.1 Avviare il servizio in sviluppo sulla rete di prova `127.0.0.0/30` con un intervallo di 5 minuti. Verificare nel database:
  - un ciclo con esito "ok";
  - IP creati;
  - `127.0.0.1` attivo;
  - campioni e presenza giornaliera presenti.
- [ ] 8.2 Verificare che `npm run lint`, `npm test` e `npm run spec` siano verdi

## Workflow follow-up

- Aprire la PR con il titolo `feat: IP Monitor V1 – raccolta dei dati`, far fare la review e attendere la CI verde.
- Archiviare il change con `/opsx:archive` nella stessa PR, prima dello squash merge, come indicato in `openspec/config.yaml`.
- Proporre i change successivi: `ip-monitor-v1-web` e `ip-monitor-v1-installazione`.
