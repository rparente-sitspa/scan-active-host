# Proposal

## Why

L'inventario degli IP oggi si basa su uno script PowerShell che gira solo quando il PC dell'amministratore è acceso. I dati finiscono in file CSV letti da un Excel vicino al limite di righe. Il criterio "mai risposto" non tiene conto del tempo, e i nomi DNS non hanno storico.

IP Monitor V1 sostituisce questo sistema. Questa prima fase costruisce la base su cui poggia tutto il resto: un servizio che raccoglie i dati di presenza 24 ore su 24, li conserva in un database e ne calcola le metriche. La raccolta deve partire il prima possibile, perché lo storico parte da zero e acquista valore solo con il tempo.

## What Changes

- **BREAKING** Il repository passa da Node a .NET 10. Viene rimosso il prototipo `scan-active-host`, cioè la CLI Node con la scansione TCP. La versione 0.1.0 non è mai stata rilasciata, quindi nessun utente ne dipende.
- npm resta solo per gli strumenti di sviluppo: Husky, commitlint, Prettier, OpenSpec, release-please.
- La CI verifica build, formattazione, test e specifiche della soluzione .NET su Windows, il sistema operativo del server di destinazione.
- Gestione delle reti in formato CIDR: aggiunta, modifica, attivazione e disattivazione. Nessuna rete è fissa nel codice.
- Ciclo di scansione automatico, ogni ora per impostazione predefinita, su tutte le reti attive, più una richiesta di scansione immediata. Ogni ciclo fa:
  - ping ICMP con un secondo tentativo;
  - lettura dei MAC dalla cache ARP per le reti collegate direttamente al server;
  - ricerca DNS inversa (PTR).
- Database SQLite con queste tabelle: reti, IP, cicli, campioni di ping, presenza giornaliera, storico dei nomi DNS, impostazioni.
- La raccolta conserva lo stato corrente di ogni IP: primo e ultimo collegamento, ultimo RTT, nome host, MAC.
- La raccolta conserva anche lo storico: presenza giorno per giorno e storico dei nomi. I campioni di ping vengono cancellati dopo 180 giorni (valore modificabile).
- Calcolo delle quattro metriche per IP: ultimo collegamento, primo collegamento, giorni di presenza e tasso di risposta.
- Il servizio legge soltanto: non scrive mai su rete, DNS o DHCP.

Tipo Conventional Commits previsto: **`feat:`**, quindi una versione minor: da 0.1.0 a 0.2.0.

La rimozione del prototipo non richiede `feat!:`, perché il prototipo non è mai stato rilasciato. La versione 1.0.0 sarà assegnata alla fine della V1, quando saranno completi anche interfaccia web e installazione, con il footer `Release-As: 1.0.0`.

**Fuori ambito di questo change.** Queste parti arrivano con i prossimi change della V1:

- **Interfaccia web** (`ip-monitor-v1-web`): login, utenti e ruoli, pagine di riepilogo, elenco e dettaglio IP, filtri, esportazione CSV, stato manuale per IP, pagine per reti, scansioni e impostazioni.
- **Installazione** (`ip-monitor-v1-installazione`): script PowerShell, registrazione del servizio Windows, regola nel firewall, account di servizio senza privilegi, procedura di aggiornamento.

**Fuori dalla V1:**

- qualsiasi collegamento al server DHCP;
- Active Directory, HTTPS, notifiche email, report periodici;
- MAC letti da router e switch via SNMP;
- importazione dello storico CSV esistente;
- IPv6.

## Capabilities

### New Capabilities

- `gestione-reti`: definizione delle reti da scansionare. Copre validazione del CIDR, limiti di dimensione, sovrapposizioni, attivazione e disattivazione, e il rilevamento delle reti collegate direttamente al server.
- `scansione`: il ciclo di raccolta. Copre pianificazione, esclusione dei cicli sovrapposti, ping con secondo tentativo, ARP, DNS inverso, registro dei cicli, scansione immediata, parametri modificabili e vincolo di sola lettura.
- `storico-ip`: cosa viene conservato per ogni IP. Copre stato corrente, presenza giornaliera, storico dei nomi DNS, conservazione dei campioni grezzi.
- `metriche-ip`: le quattro metriche di presenza per IP, calcolate solo sui giorni in cui il servizio ha scansionato.

### Modified Capabilities

Nessuna: in `openspec/specs/` non ci sono ancora specifiche.

## Impact

- **Codice:**
  - rimossi `src/*.js` e `test/*.js`;
  - nuova soluzione .NET con il progetto di libreria `IpMonitor.Core`, l'host `IpMonitor.Service` e i test `IpMonitor.Core.Tests`.
- **Dipendenze:**
  - entrano .NET 10 SDK, EF Core con SQLite e DnsClient, con versioni gestite centralmente e lockfile;
  - escono ESLint e `globals`, che non servono più senza codice JavaScript.
- **Strumenti e CI:**
  - nuovi `global.json`, `Directory.Build.props`, `Directory.Packages.props` e `nuget.config`;
  - `ci.yml` gira su Windows con `setup-dotnet`;
  - Dependabot include l'ecosistema NuGet;
  - release-please aggiorna anche la versione in `Directory.Build.props`.
- **Documentazione:** README, CONTRIBUTING, CLAUDE.md e il contesto in `openspec/config.yaml` vanno riscritti per il nuovo progetto.
- **Sistemi:** il servizio invia ping ICMP e query DNS sulle reti configurate. Serve che ICMP non sia filtrato sulla rete interna, come confermato nelle specifiche.
