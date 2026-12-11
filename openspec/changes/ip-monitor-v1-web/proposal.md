# Proposal

## Why

La prima fase di IP Monitor raccoglie i dati 24 ore su 24, ma per vederli oggi bisogna aprire il database a mano. L'obiettivo della V1 è sostituire l'Excel attuale: serve quindi un'interfaccia in cui l'amministratore trova gli IP non più usati, li filtra, li esporta e annota cosa ha deciso per ciascuno.

Questa fase rende IP Monitor utilizzabile. È anche il prerequisito per aprire il servizio in rete, che arriverà con il change di installazione: il login con ruoli deve esistere prima che il sito sia raggiungibile da altri PC.

## What Changes

- **Accesso e utenti**:
  - login con utente e password;
  - due ruoli: amministratore (tutto) e lettore (consultazione ed esportazione);
  - password salvate solo come hash PBKDF2 con salt;
  - sessione con cookie HttpOnly che scade dopo 8 ore di inattività;
  - blocco dell'account per 15 minuti dopo 5 tentativi errati;
  - al primo avvio viene creato un amministratore, che deve cambiare la password al primo accesso;
  - pagina Utenti per creare, disattivare e cambiare password.
- **Home**:
  - una dashboard con un riquadro per rete, al massimo 9, con IP usati, IP liberi e una barra;
  - un IP è usato se ha lo stato "In uso", oppure se è stato visto negli ultimi 180 giorni e non ha lo stato "Liberato";
  - ogni utente sceglie le reti della propria home; finché non sceglie, vede le prime 9 reti attive;
  - un clic sul riquadro apre l'elenco IP già filtrato su quella rete;
  - ora ed esito dell'ultima scansione.
- **Elenco IP**, la pagina che sostituisce l'Excel:
  - una riga per IP con indirizzo, rete, nome DNS, MAC, ultimo collegamento, giorni fa, giorni di presenza, tasso di risposta e stato;
  - filtri combinabili, salvati nell'indirizzo della pagina;
  - ordinamento per colonna;
  - esportazione CSV della vista filtrata.
- **Dettaglio IP**:
  - calendario della presenza degli ultimi 180 giorni;
  - storico dei nomi DNS;
  - ultime risposte al ping;
  - stato e nota.
- **Stato manuale per IP**: Da verificare, In uso, Da eliminare, Liberato, con nota libera. Registra chi l'ha modificato e quando. Lo modifica solo l'amministratore.
- **Nome impostato a mano**: l'amministratore può dare a un IP un nome, salvato solo in IP Monitor e mai nel DNS. Prevale sul nome DNS in elenco, ricerca, filtri e CSV; il dettaglio lo mostra con il nome DNS tra parentesi. Svuotato il campo, torna il nome DNS.
- **Pagine di amministrazione**:
  - Scansioni: storico dei cicli con durata, esito, reti e buchi; "Scansiona ora" su una, più o tutte le reti attive; dettaglio di ogni ciclo con i risultati per IP; eliminazione di un ciclo con ricalcolo della presenza e dell'ultimo collegamento;
  - Impostazioni: valori predefiniti di intervallo, ping contemporanei, timeout, tentativi, server DNS, conservazione e finestra delle metriche; elenco delle reti con "Nuova rete", "Modifica", attivazione e disattivazione;
  - ogni rete può avere un valore proprio per ciascuno dei sette parametri; senza valore proprio usa il predefinito in vigore. Ogni rete viene quindi scansionata con il proprio intervallo e i propri parametri.
- Il database ottiene quattro tabelle nuove: `users`, `ip_status`, `user_home_networks` (reti della home di ogni utente) e `scan_run_networks` (reti di ogni ciclo). La tabella `networks` ottiene sette colonne facoltative con i parametri propri della rete, e `ip_status` la colonna facoltativa `nome` per il nome impostato a mano. Le migrazioni si applicano da sole all'avvio.
- Il sito continua ad ascoltare solo su `localhost`.

Tipo Conventional Commits previsto: **`feat:`**, quindi una versione minor: da 0.2.0 a 0.3.0. Non ci sono breaking change, perché finora il servizio non aveva pagine né API pubbliche oltre a `/health`, che resta invariata.

**Fuori ambito di questo change.** Arriva con `ip-monitor-v1-installazione`:

- ascolto in rete oltre `localhost`;
- script di installazione, servizio Windows con account senza privilegi;
- regola nel firewall verso la subnet degli amministratori;
- configurazione per HTTPS (certificato e porta);
- procedura di aggiornamento.

**Fuori dalla V1:**

- Active Directory e accesso con un sistema esterno;
- HTTPS attivo;
- notifiche email e report periodici;
- recupero autonomo della password, perché non c'è un server di posta: la reimposta l'amministratore;
- storico delle modifiche allo stato manuale (si conserva solo l'ultima, con autore e data);
- interfaccia in lingue diverse dall'italiano.

## Capabilities

### New Capabilities

- `accesso-utenti`: autenticazione e autorizzazione del sito. Copre login, ruoli, sessione, blocco dopo tentativi errati, conservazione delle password, primo amministratore, gestione degli utenti e protezioni di base delle pagine.
- `home`: la dashboard con i riquadri delle reti, IP usati e liberi, la scelta delle reti da vedere e lo stato dell'ultima scansione.
- `elenco-ip`: l'elenco degli IP con colonne, filtri, ordinamento ed esportazione CSV.
- `dettaglio-ip`: la pagina di un singolo IP con calendario di presenza, storico dei nomi e ultime risposte.
- `stato-ip`: lo stato manuale e la nota di ogni IP, con autore e data della modifica.
- `amministrazione`: i comandi e le pagine riservati all'amministratore: impostazioni con predefiniti, reti e parametri delle reti, scansioni con dettaglio ed eliminazione.

### Modified Capabilities

- `scansione`: ogni rete ha il proprio intervallo e i propri parametri, con i predefiniti per quelli non impostati; un ciclo scansiona le reti in scadenza, una alla volta; la scansione immediata può riguardare solo alcune reti attive, e il registro dei cicli indica le reti scansionate.
- `storico-ip`: la conservazione dei campioni vale per rete; il registro dei cicli resta escluso dalla pulizia automatica, ma l'amministratore può eliminare un singolo ciclo; presenza giornaliera, primo e ultimo collegamento vengono ricalcolati.
- `metriche-ip`: la finestra dei giorni di presenza e del tasso di risposta è quella della rete dell'IP.

Resta invariata, e le nuove pagine la usano così com'è, la validazione delle reti (`gestione-reti`).

## Impact

- **Codice:**
  - `IpMonitor.Core`: entità e servizi per utenti, password e stato manuale; uso delle reti, elenco e dettaglio; esportazione CSV; parametri per rete, pianificazione per rete e ciclo sulle reti scelte; dettaglio ed eliminazione dei cicli; nuove migrazioni;
  - `IpMonitor.Service`: Razor Pages, autenticazione con cookie, autorizzazione per ruolo, foglio di stile;
  - test: nuovi test in `IpMonitor.Core.Tests` e un nuovo progetto `tests/IpMonitor.Service.Tests` per le pagine.
- **Dipendenze:** entra `Microsoft.AspNetCore.Mvc.Testing` 10.x, solo per i test, approvato dall'utente. Il resto usa solo il framework: Razor Pages, autenticazione con cookie e PBKDF2 sono inclusi in .NET. Nessun framework JavaScript o CSS.
- **Database:** nuove tabelle `users`, `ip_status`, `user_home_networks` e `scan_run_networks`, più sette colonne facoltative in `networks`. Le migrazioni non modificano i dati esistenti; l'eliminazione di un ciclo cancella righe di `scan_runs`, `ping_samples` e `daily_presence` e aggiorna `ip_addresses`.
- **Sicurezza:** finché il sito ascolta solo su `localhost`, il passaggio in HTTP non espone le password in rete. Il change di installazione dovrà limitare l'apertura alla subnet degli amministratori, come da specifiche.
- **Documentazione:** il README va aggiornato con primo accesso, ruoli e pagine.
