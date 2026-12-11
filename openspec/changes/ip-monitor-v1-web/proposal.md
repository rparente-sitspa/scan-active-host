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
- **Riepilogo**: per ogni rete mostra IP totali, attivi negli ultimi 7 giorni, non visti da più di 30 e 90 giorni, mai visti, più l'ora e l'esito dell'ultima scansione.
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
- **Pagine di amministrazione**:
  - Reti: elenco, aggiunta, modifica, attivazione;
  - Scansioni: storico dei cicli con durata, esito e buchi, più il pulsante "Scansiona ora";
  - Impostazioni: parametri di scansione, conservazione, finestra delle metriche.
- Il database ottiene due tabelle nuove, `users` e `ip_status`, con una migrazione applicata da sola all'avvio.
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
- `riepilogo-reti`: la pagina di riepilogo con i conteggi per rete e lo stato dell'ultima scansione.
- `elenco-ip`: l'elenco degli IP con colonne, filtri, ordinamento ed esportazione CSV.
- `dettaglio-ip`: la pagina di un singolo IP con calendario di presenza, storico dei nomi e ultime risposte.
- `stato-ip`: lo stato manuale e la nota di ogni IP, con autore e data della modifica.
- `amministrazione`: le pagine per reti, scansioni e impostazioni, riservate all'amministratore.

### Modified Capabilities

Nessuna. Le regole già specificate restano invariate e le nuove pagine le usano così come sono:

- validazione delle reti (`gestione-reti`);
- scansione immediata e intervalli ammessi per i parametri (`scansione`);
- metriche (`metriche-ip`).

## Impact

- **Codice:**
  - `IpMonitor.Core`: entità e servizi per utenti, password e stato manuale; query di riepilogo, elenco e dettaglio; esportazione CSV; nuova migrazione;
  - `IpMonitor.Service`: Razor Pages, autenticazione con cookie, autorizzazione per ruolo, foglio di stile;
  - test: nuovi test in `IpMonitor.Core.Tests` e un nuovo progetto `tests/IpMonitor.Service.Tests` per le pagine.
- **Dipendenze:** entra `Microsoft.AspNetCore.Mvc.Testing` 10.x, solo per i test, approvato dall'utente. Il resto usa solo il framework: Razor Pages, autenticazione con cookie e PBKDF2 sono inclusi in .NET. Nessun framework JavaScript o CSS.
- **Database:** nuove tabelle `users` e `ip_status`. La migrazione non tocca le tabelle esistenti.
- **Sicurezza:** finché il sito ascolta solo su `localhost`, il passaggio in HTTP non espone le password in rete. Il change di installazione dovrà limitare l'apertura alla subnet degli amministratori, come da specifiche.
- **Documentazione:** il README va aggiornato con primo accesso, ruoli e pagine.
