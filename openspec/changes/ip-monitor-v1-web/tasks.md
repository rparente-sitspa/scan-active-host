# Tasks

## 1. Base del sito e progetto di test

- [x] 1.1 Aggiungere `Microsoft.AspNetCore.Mvc.Testing` 10.0.x a `Directory.Packages.props` e creare `tests/IpMonitor.Service.Tests` (xUnit v3, `FakeTimeProvider`) nella soluzione. Verificare con `dotnet restore --locked-mode` dopo aver generato il lockfile, e con `dotnet build -c Release` senza avvisi
- [x] 1.2 Scrivere `IpMonitorFactory` (`WebApplicationFactory<Program>`) come in design D15:
  - database temporaneo;
  - sonde finte;
  - scheduler rimosso dai servizi ospitati;
  - `FakeTimeProvider`;
  - iterazioni PBKDF2 basse.

  Verificare con un test che `/health` risponda 200 senza login.

- [x] 1.3 Scrivere il test che chiede `Content-Security-Policy`, `X-Content-Type-Options`, `X-Frame-Options` e `Referrer-Policy` su una pagina, poi aggiungere il middleware di design D14 e la cultura `it-IT`. Verificare che il test passi
- [x] 1.4 Aggiungere Razor Pages, il layout con il menu, `wwwroot/css/site.css` e la pagina 403. Verificare con un test che la pagina di login risponda 200 e contenga il modulo

## 2. Utenti e password (spec `accesso-utenti`)

- [x] 2.1 Scrivere i test di `PasswordHasher`:
  - formato `pbkdf2-sha256$...`;
  - salt diverso per due hash della stessa password;
  - verifica corretta ed errata;
  - lunghezza minima di 10 caratteri.

  Poi implementarlo come in design D5 e verificare che i test passino.

- [x] 2.2 Aggiungere l'entità `User` e la tabella `users` (design D10) e scrivere il test di schema per colonne e indice unico su `utente_normalizzato`. Creare la migrazione `UtentiEStatoIp` con il comando di `CLAUDE.md`, insieme all'entità `IpStatus` del task 5.1, e verificare che il test di schema passi
- [x] 2.3 Scrivere i test di `UserService.SignInAsync` con `FakeTimeProvider`:
  - nome senza distinzione di maiuscole;
  - stesso esito per utente inesistente, password errata e utente disattivato;
  - blocco al quinto errore per 15 minuti;
  - azzeramento dopo un login riuscito.

  Poi implementarlo come in design D5 e D8 e verificare che i test passino.

- [x] 2.4 Scrivere i test di gestione utenti:
  - creazione con nome unico;
  - cambio ruolo, disattivazione e riattivazione;
  - reimpostazione della password, che sblocca e obbliga al cambio;
  - cambio della propria password con verifica di quella attuale e rifiuto della stessa password;
  - ultimo amministratore attivo protetto;
  - nessuna autodisattivazione;
  - `security_stamp` cambiato a ogni modifica rilevante.

  Poi implementare i metodi di `UserService` e verificare che i test passino.

- [x] 2.5 Scrivere i test del primo amministratore:
  - "admin" creato solo con la tabella vuota, con password casuale e file `admin-password-iniziale.txt` nella cartella del database;
  - nessuna creazione ai riavvii;
  - file cancellato al cambio password.

  Poi estendere `InitializeIpMonitorAsync` come in design D9 e verificare che i test passino.

## 3. Login, sessione e ruoli nel sito (spec `accesso-utenti`)

- [x] 3.1 Scrivere i test di integrazione del login:
  - redirect a `/accesso` con ritorno alla pagina chiesta;
  - login riuscito;
  - messaggio unico "Utente o password non validi";
  - uscita solo con POST.

  Poi implementare autenticazione con cookie e pagine `/accesso` e `/uscita` come in design D6 e D11, e verificare che i test passino.

- [x] 3.2 Scrivere i test della sessione con `FakeTimeProvider`:
  - scadenza dopo 8 ore e 1 minuto senza richieste;
  - sessione ancora valida con una richiesta ogni 7 ore;
  - sessione terminata alla richiesta successiva quando l'utente viene disattivato o cambia ruolo.

  Poi implementare `OnValidatePrincipal` (rinnovo e `security_stamp`) e verificare che i test passino.

- [x] 3.3 Scrivere i test dei ruoli:
  - il lettore riceve 403 su `/reti`, `/scansioni`, `/utenti` e `/impostazioni`, anche in POST, senza modifiche nel database;
  - il menu del lettore non mostra quelle voci.

  Poi aggiungere le politiche e `AuthorizeFolder` come in design D7 e verificare che i test passino.

- [x] 3.4 Scrivere i test del cambio password obbligatorio:
  - "admin" appena creato viene portato a `/password` da ogni pagina;
  - dopo il cambio vede il riepilogo;
  - password attuale errata o identica rifiutata.

  Poi implementare il filtro e la pagina `/password` e verificare che i test passino.

- [x] 3.5 Scrivere il test che una POST senza token antifalsificazione viene rifiutata e non modifica nulla, e verificare che passi con le impostazioni predefinite di Razor Pages
- [x] 3.6 Scrivere i test della pagina `/utenti`:
  - elenco;
  - creazione, con errore per nome già usato;
  - cambio ruolo, disattivazione e reimpostazione della password;
  - messaggio per l'ultimo amministratore.

  Poi implementare la pagina e verificare che i test passino.

## 4. Elenco IP e riepilogo (spec `elenco-ip`, `riepilogo-reti`)

- [ ] 4.1 Scrivere i test di `IpListFilter.Parse` e `ToQuery`:
  - andata e ritorno di ogni parametro di design D3;
  - valori non validi ignorati.

  Poi implementarlo e verificare che i test passino.

- [ ] 4.2 Scrivere i test di `IpListService` con SQLite reale e `FakeTimeProvider`. Devono coprire:
  - colonne e valori mancanti ("mai visto", "n.d.");
  - IP di reti disattivate presenti;
  - filtro per una o più reti;
  - `visto` entro, oltre e mai, con le soglie esatte degli scenari;
  - presenza sotto N;
  - ricerca su indirizzo, nome e MAC senza separatori;
  - senza nome e nome duplicato senza distinzione di maiuscole;
  - stato manuale compreso "nessuno";
  - combinazione dei filtri;
  - ordinamento numerico degli indirizzi e mai visti per primi in "giorni fa" decrescente.

  Poi implementarlo come in design D2 e verificare che i test passino.

- [ ] 4.3 Scrivere i test di `CsvWriter` e `IpListColumns`:
  - BOM, `;`, CRLF;
  - virgolette dove servono;
  - apostrofo davanti a `=`, `+`, `-`, `@`, tabulazione e ritorno a capo;
  - stesse righe, colonne e ordine della vista.

  Poi implementarli come in design D4 e verificare che i test passino.

- [ ] 4.4 Scrivere il test di prestazioni con tratto `Prestazioni`: 1.000 IP e 180 giorni di presenza, elenco senza filtri, con un filtro combinato e CSV, ciascuno sotto i 2 secondi. Verificare che passi in locale
- [ ] 4.5 Scrivere i test di `SummaryService`:
  - conteggi per rete dello scenario della spec (5 IP);
  - soglia esatta dei 7 giorni;
  - rete disattivata;
  - ultima scansione ok, in corso, assente e "ferma" oltre il doppio dell'intervallo;
  - per ogni conteggio, un filtro che produce lo stesso numero di righe nell'elenco.

  Poi implementarlo e verificare che i test passino.

- [x] 4.6 Scrivere i test di `ServerTime`: conversione UTC→fuso del server con ora legale (12:00 UTC del 15/07/2026 → 14:00 a Roma) e formato `dd/MM/yyyy HH:mm`. Poi implementarlo e verificare che i test passino
- [ ] 4.7 Scrivere i test di integrazione:
  - `/` mostra i conteggi con i link all'elenco filtrato;
  - `/ip` applica i filtri dall'indirizzo e indica il numero di righe;
  - `/ip/esporta` restituisce `text/csv` con il nome `ip-monitor-AAAAMMGG-HHmm.csv` e le stesse righe della pagina.

  Poi implementare le pagine Riepilogo ed Elenco IP e verificare che i test passino.

## 5. Dettaglio e stato manuale (spec `dettaglio-ip`, `stato-ip`)

- [x] 5.1 Aggiungere l'entità `IpStatus` e la tabella `ip_status` (design D10), con il test di schema per chiave, FK con cascata e colonne. Verificare che passi con la migrazione `UtentiEStatoIp` del task 2.2
- [ ] 5.2 Scrivere i test di `PresenceCalendar`:
  - 180 giorni, oggi compreso, nel fuso del server;
  - tre casi per giorno;
  - testo "8 risposte su 24 scansioni";
  - giorni prima della creazione non scansionati.

  Poi implementarlo come in design D12 e verificare che i test passino.

- [ ] 5.3 Scrivere i test di `IpDetailService`:
  - dati principali coerenti con la riga dell'elenco;
  - storico dei nomi dal più recente con "ancora in uso";
  - ultimi 48 cicli in cui l'IP è stato scansionato;
  - sezione vuota quando i campioni sono scaduti;
  - IP inesistente.

  Poi implementarlo e verificare che i test passino.

- [ ] 5.4 Scrivere i test di `IpStatusService`:
  - stato predefinito "nessuno stato";
  - salvataggio con autore e data da `FakeTimeProvider`;
  - salvataggio senza modifiche che non cambia autore e data;
  - nota oltre 1.000 caratteri rifiutata;
  - stato conservato se la rete viene disattivata o l'IP cambia rete.

  Poi implementarlo e verificare che i test passino.

- [ ] 5.5 Scrivere i test di integrazione di `/ip/{id}`:
  - 404 per IP inesistente;
  - calendario, storico e ultime risposte presenti;
  - l'amministratore salva stato e nota;
  - il lettore non vede i comandi e riceve 403 se invia la modifica;
  - una nota `<script>` mostrata come testo codificato.

  Poi implementare la pagina e verificare che i test passino.

## 6. Pagine di amministrazione (spec `amministrazione`)

- [ ] 6.1 Scrivere i test di integrazione di `/reti`:
  - elenco con il numero di IP e "collegata al server";
  - aggiunta;
  - CIDR con indirizzo host normalizzato;
  - errore di sovrapposizione accanto al campo, con i valori conservati;
  - modifica, disattivazione e riattivazione.

  Poi implementare la pagina usando `NetworkService` e verificare che i test passino.

- [ ] 6.2 Scrivere i test di `ScanHistoryService`:
  - cicli dal più recente, 50 per pagina;
  - durata;
  - ciclo in corso senza fine;
  - riga di buco quando due cicli distano più di 1,5 volte l'intervallo.

  Poi implementarlo e verificare che i test passino.

- [ ] 6.3 Scrivere i test di integrazione di `/scansioni`:
  - storico con il buco;
  - "Scansiona ora" con il messaggio "Scansione avviata", oppure "Una scansione è già in corso" usando uno scheduler finto.

  Poi implementare la pagina e verificare che i test passino.

- [ ] 6.4 Scrivere i test di integrazione di `/impostazioni`:
  - valori, intervalli ammessi e predefiniti mostrati;
  - salvataggio con "Impostazioni salvate";
  - server DNS vuoto salvato come quello di sistema;
  - con un valore errato, messaggio accanto al campo, valori inseriti conservati e nessuna impostazione salvata.

  Poi implementare la pagina usando `SettingsService` e verificare che i test passino.

## 7. Documentazione e verifica d'insieme

- [ ] 7.1 Aggiornare il `README.md`: primo accesso con la password di "admin" (log e file), ruoli, pagine e indirizzi, `localhost` fino al change di installazione. Verificare che i passi descritti funzionino seguendoli su un database nuovo
- [ ] 7.2 Avviare il servizio in sviluppo sulla rete di prova `127.0.0.0/30` e provare a mano nel browser:
  - login di "admin" con cambio password;
  - riepilogo dopo un ciclo;
  - elenco con un filtro salvato nei preferiti ed esportazione aperta in Excel;
  - dettaglio con stato e nota;
  - "Scansiona ora";
  - creazione di un lettore e verifica del suo menu.

  Annotare nella PR quello che è stato verificato.

- [ ] 7.3 Verificare che `npm run lint`, `npm test` e `npm run spec` siano verdi

## Workflow follow-up

- Aprire la PR con il titolo `feat: IP Monitor V1 – interfaccia web`, attendere la CI verde e fare lo squash merge.
- Archiviare il change con `/opsx:archive` nella stessa PR, prima dello squash merge, come indicato in `openspec/config.yaml`.
- Proporre il change `ip-monitor-v1-installazione`.
