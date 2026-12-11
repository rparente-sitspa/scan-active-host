# Spec Delta

## Purpose

Definisce chi può usare il sito di IP Monitor e cosa può fare: login con utenti creati a mano, due ruoli, sessioni a scadenza, blocco dopo tentativi errati e gestione degli utenti da parte dell'amministratore.

## ADDED Requirements

### Requirement: Accesso solo dopo il login

Ogni pagina del sito, tranne la pagina di login, MUST essere accessibile solo a un utente autenticato. Chi non è autenticato SHALL essere portato alla pagina di login e, dopo il login, alla pagina che aveva chiesto. L'endpoint `/health` resta pubblico.

#### Scenario: Pagina chiesta senza login

- **WHEN** un visitatore non autenticato apre l'elenco IP
- **THEN** viene portato alla pagina di login
- **AND** dopo un login riuscito vede l'elenco IP

#### Scenario: Controllo dello stato del servizio

- **WHEN** un visitatore non autenticato chiama `/health`
- **THEN** riceve la risposta di stato senza login

### Requirement: Login con utente e password

Il sistema SHALL autenticare un utente attivo con nome utente e password. Il nome utente MUST essere confrontato senza distinguere maiuscole e minuscole. In caso di errore il messaggio MUST essere lo stesso per utente inesistente, password errata, utente disattivato o bloccato, così da non rivelare quali utenti esistono.

#### Scenario: Credenziali corrette

- **GIVEN** l'utente attivo "mrossi" con la sua password
- **WHEN** accede come "MRossi" con la password corretta
- **THEN** il login riesce

#### Scenario: Credenziali errate

- **WHEN** qualcuno accede con un utente inesistente oppure con una password errata
- **THEN** vede in entrambi i casi il messaggio "Utente o password non validi"

#### Scenario: Utente disattivato

- **GIVEN** l'utente "mrossi" è disattivato
- **WHEN** accede con la password corretta
- **THEN** il login fallisce con il messaggio "Utente o password non validi"

### Requirement: Blocco dopo tentativi errati

Dopo 5 tentativi di login errati consecutivi per lo stesso utente, l'account MUST restare bloccato per 15 minuti, anche se nel frattempo si inserisce la password corretta. Un login riuscito SHALL azzerare il conteggio dei tentativi errati.

#### Scenario: Quinto tentativo errato

- **GIVEN** l'utente "mrossi" ha sbagliato la password 4 volte di fila
- **WHEN** la sbaglia una quinta volta
- **THEN** l'account resta bloccato per 15 minuti
- **AND** un login con la password corretta in quei 15 minuti fallisce

#### Scenario: Fine del blocco

- **GIVEN** l'account di "mrossi" è stato bloccato 15 minuti fa
- **WHEN** accede con la password corretta
- **THEN** il login riesce e il conteggio dei tentativi errati torna a zero

### Requirement: Conservazione delle password

Le password MUST essere salvate solo come hash PBKDF2 con un salt casuale diverso per ogni utente, mai in chiaro né cifrate in modo reversibile. Una nuova password MUST avere almeno 10 caratteri.

#### Scenario: Due utenti con la stessa password

- **GIVEN** due utenti con la stessa password
- **WHEN** si legge il database
- **THEN** i due hash sono diversi e nessuno contiene la password in chiaro

#### Scenario: Password troppo corta

- **WHEN** si imposta una password di 9 caratteri
- **THEN** il sistema la rifiuta con un messaggio che indica la lunghezza minima

### Requirement: Sessione a scadenza

Dopo il login il sistema SHALL mantenere la sessione con un cookie non leggibile dagli script della pagina. La sessione MUST scadere dopo 8 ore senza richieste; ogni richiesta ne sposta in avanti la scadenza. L'utente SHALL poter uscire in qualsiasi momento.

#### Scenario: Inattività di 8 ore

- **GIVEN** un utente ha fatto l'ultima richiesta 8 ore e 1 minuto fa
- **WHEN** apre una pagina
- **THEN** viene portato alla pagina di login

#### Scenario: Uscita

- **WHEN** l'utente sceglie "Esci"
- **THEN** la sessione termina e le pagine richiedono di nuovo il login

#### Scenario: Utente disattivato durante la sessione

- **GIVEN** un utente ha una sessione aperta
- **WHEN** l'amministratore lo disattiva
- **THEN** alla richiesta successiva l'utente viene portato alla pagina di login

### Requirement: Ruoli

Il sistema SHALL avere due ruoli. Il lettore MUST poter vedere home, Reti con il dettaglio di ogni rete, elenco IP, dettaglio IP ed esportazione CSV, scegliere le reti della propria home e cambiare la propria password. L'amministratore SHALL poter fare tutto, comprese aggiunta e modifica delle reti, le pagine Scansioni, Utenti e Impostazioni e la modifica dello stato degli IP.

#### Scenario: Lettore su una pagina di amministrazione

- **GIVEN** un utente con ruolo lettore
- **WHEN** apre la pagina Scansioni o Nuova rete, oppure invia una modifica a una rete
- **THEN** riceve un accesso negato e nulla viene modificato

#### Scenario: Lettore sul tab Reti

- **GIVEN** un utente con ruolo lettore
- **WHEN** apre il tab Reti e il dettaglio di una rete
- **THEN** vede reti e conteggi, ma non i comandi Nuova rete, Modifica, Attiva e Disattiva

#### Scenario: Menu del lettore

- **GIVEN** un utente con ruolo lettore
- **WHEN** apre una pagina qualsiasi
- **THEN** il menu mostra Home, Reti ed Elenco IP, ma non Scansioni, Utenti e Impostazioni

### Requirement: Primo amministratore

Al primo avvio, se non esiste nessun utente, il sistema SHALL creare l'utente "admin" con ruolo amministratore e una password casuale. La password SHALL essere scritta nel log del servizio e in un file nella cartella dati, mai mostrata nel sito. Il file MUST essere cancellato quando la password viene cambiata.

#### Scenario: Primo avvio

- **GIVEN** il database non contiene utenti
- **WHEN** il servizio si avvia
- **THEN** esiste l'utente "admin" con ruolo amministratore
- **AND** la sua password si trova nel log e nel file nella cartella dati

#### Scenario: Avvii successivi

- **GIVEN** esiste già almeno un utente
- **WHEN** il servizio si riavvia
- **THEN** non viene creato nessun utente e nessuna password viene scritta

### Requirement: Cambio password obbligatorio

Un utente creato dal sistema o dall'amministratore, o la cui password è stata reimpostata dall'amministratore, MUST cambiare la password al primo accesso. Finché non la cambia, ogni pagina SHALL portarlo al cambio password. La nuova password MUST essere diversa da quella attuale.

#### Scenario: Primo accesso di admin

- **GIVEN** l'utente "admin" appena creato
- **WHEN** fa login e apre la home
- **THEN** viene portato alla pagina di cambio password
- **AND** dopo il cambio vede la home

#### Scenario: Stessa password

- **WHEN** l'utente prova a impostare come nuova password quella attuale
- **THEN** il cambio viene rifiutato

### Requirement: Cambio della propria password

Ogni utente SHALL poter cambiare la propria password indicando quella attuale. Se la password attuale è errata, il cambio MUST essere rifiutato.

#### Scenario: Password attuale errata

- **WHEN** un utente cambia password indicando una password attuale sbagliata
- **THEN** il cambio viene rifiutato e la password resta quella di prima

### Requirement: Gestione degli utenti

L'amministratore SHALL poter elencare gli utenti, crearne di nuovi con nome, ruolo e password iniziale, cambiarne il ruolo, disattivarli e riattivarli, e reimpostarne la password. I nomi utente MUST essere unici senza distinguere maiuscole e minuscole.

#### Scenario: Nuovo lettore

- **WHEN** l'amministratore crea l'utente "lbianchi" con ruolo lettore e una password iniziale
- **THEN** "lbianchi" può accedere e deve cambiare la password al primo accesso

#### Scenario: Nome già usato

- **GIVEN** esiste l'utente "mrossi"
- **WHEN** l'amministratore crea l'utente "MROSSI"
- **THEN** la creazione viene rifiutata con un messaggio che indica il nome già usato

#### Scenario: Sblocco con reimpostazione

- **GIVEN** l'account di "mrossi" è bloccato
- **WHEN** l'amministratore ne reimposta la password
- **THEN** il blocco termina e "mrossi" può accedere con la nuova password

### Requirement: Almeno un amministratore attivo

Il sistema MUST impedire che resti senza amministratori attivi: non si può disattivare, né portare a lettore, l'ultimo amministratore attivo. Un amministratore non SHALL poter disattivare il proprio utente.

#### Scenario: Ultimo amministratore

- **GIVEN** "admin" è l'unico amministratore attivo
- **WHEN** si prova a disattivarlo o a cambiarne il ruolo in lettore
- **THEN** l'operazione viene rifiutata con un messaggio che ne spiega il motivo

### Requirement: Protezioni delle pagine

Ogni modifica MUST avvenire con una richiesta POST che contiene un token antifalsificazione valido. Il sito MUST impedire di essere incluso in pagine di altri siti e SHALL vietare al browser di interpretare i file con un tipo diverso da quello dichiarato.

#### Scenario: Richiesta senza token

- **GIVEN** un amministratore autenticato
- **WHEN** arriva una richiesta POST di modifica senza token antifalsificazione valido
- **THEN** la richiesta viene rifiutata e nulla viene modificato

#### Scenario: Inclusione in un altro sito

- **WHEN** si apre una pagina del sito
- **THEN** la risposta vieta l'inclusione in frame di altri siti
