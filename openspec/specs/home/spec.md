# home Specification

## Purpose

Definisce la home, la prima pagina dopo il login: una dashboard con un riquadro per ogni rete scelta dall'utente, che mostra a colpo d'occhio quanti IP sono usati e quanti liberi e porta all'elenco IP della rete. Mostra anche come è andata l'ultima scansione.

## Requirements

### Requirement: Riquadri delle reti

La home SHALL mostrare un riquadro per ogni rete da vedere, al massimo 9, in ordine di nome. Ogni riquadro SHALL mostrare nome e CIDR della rete, IP usati, IP liberi e una barra con la quota di IP usati. Il riquadro MUST portare all'elenco IP filtrato su quella rete.

#### Scenario: Riquadro di una rete

- **GIVEN** la rete "Uffici" 10.100.2.0/24 con 54 IP usati
- **WHEN** l'utente apre la home
- **THEN** il riquadro di "Uffici" mostra 10.100.2.0/24, 54 usati, 200 liberi e la barra al 21%

#### Scenario: Dal riquadro all'elenco IP

- **WHEN** l'utente clicca sul riquadro di "Uffici"
- **THEN** si apre l'elenco IP con il filtro sulla rete "Uffici" già impostato, e l'elenco mostra solo gli IP di quella rete

#### Scenario: Rete disattivata tra quelle scelte

- **GIVEN** l'utente ha scelto la rete "Magazzino", poi disattivata
- **WHEN** apre la home
- **THEN** il riquadro di "Magazzino" compare segnato come non attivo

### Requirement: IP usati e liberi

Un IP SHALL contare come usato se ha lo stato manuale "In uso", oppure se è stato visto negli ultimi 180 giorni e non ha lo stato "Liberato". Gli IP liberi MUST essere gli indirizzi host del CIDR attuale della rete meno gli IP usati. Gli IP raccolti che sono fuori dal CIDR attuale MUST NOT essere contati. La soglia dei 180 giorni MUST usare i "giorni fa" delle metriche.

#### Scenario: Rete /24 con IP di età diverse

- **GIVEN** la rete 10.100.2.0/24 con un IP visto 2 giorni fa, uno visto 180 giorni fa, uno visto 181 giorni fa e gli altri mai visti
- **WHEN** si contano gli IP della rete
- **THEN** risultano 2 IP usati e 252 liberi

#### Scenario: Stato manuale In uso

- **GIVEN** un IP mai visto con lo stato "In uso"
- **WHEN** si contano gli IP della sua rete
- **THEN** l'IP conta tra gli usati

#### Scenario: Stato manuale Liberato

- **GIVEN** un IP visto ieri con lo stato "Liberato"
- **WHEN** si contano gli IP della sua rete
- **THEN** l'IP conta tra i liberi

#### Scenario: Rete non ancora scansionata

- **GIVEN** la rete 10.100.5.0/24 appena aggiunta, senza IP raccolti
- **WHEN** si contano gli IP della rete
- **THEN** risultano 0 IP usati e 254 liberi

#### Scenario: CIDR ristretto

- **GIVEN** una rete passata da /24 a /25, con un IP visto ieri nella metà rimasta fuori
- **WHEN** si contano gli IP della rete
- **THEN** quell'IP non conta né tra gli usati né tra i liberi

### Requirement: Reti predefinite della home

Finché un utente non ha scelto le reti della propria home, la home SHALL mostrare le prime 9 reti attive in ordine di nome. Se non esiste nessuna rete, la home MUST indicarlo, e all'amministratore SHALL offrire il collegamento per aggiungere una rete.

#### Scenario: Dodici reti attive, nessuna scelta

- **GIVEN** 12 reti attive e un utente che non ha mai scelto le reti
- **WHEN** l'utente apre la home
- **THEN** vede i riquadri delle prime 9 reti in ordine di nome

#### Scenario: Nessuna rete

- **GIVEN** non è configurata nessuna rete
- **WHEN** l'amministratore apre la home
- **THEN** la home indica che non ci sono reti e offre il collegamento "Nuova rete"

### Requirement: Scelta delle reti della home

Ogni utente, di qualsiasi ruolo, SHALL poter scegliere quali reti vedere nella propria home, al massimo 9, tra tutte le reti. La scelta MUST valere solo per quell'utente. Se l'utente sceglie più di 9 reti, il sistema MUST rifiutare la scelta con un messaggio e non salvare nulla. Se salva senza nessuna rete scelta, la home MUST tornare alle reti predefinite.

#### Scenario: Scelta di tre reti

- **GIVEN** 12 reti attive
- **WHEN** un lettore sceglie "Uffici", "Produzione" e "Server" e salva
- **THEN** la sua home mostra solo quei tre riquadri
- **AND** la home degli altri utenti non cambia

#### Scenario: Più di nove reti

- **WHEN** l'utente sceglie 10 reti e salva
- **THEN** vede il messaggio "Puoi scegliere al massimo 9 reti" e la scelta precedente resta invariata

#### Scenario: Nessuna rete scelta

- **GIVEN** l'utente aveva scelto tre reti
- **WHEN** toglie tutte le scelte e salva
- **THEN** la sua home mostra di nuovo le prime 9 reti attive in ordine di nome

#### Scenario: Nuova rete aggiunta

- **GIVEN** l'utente ha scelto tre reti
- **WHEN** l'amministratore aggiunge la rete "Laboratorio"
- **THEN** la home dell'utente mostra ancora solo le tre reti scelte

### Requirement: Stato dell'ultima scansione

La home SHALL mostrare data, ora di inizio ed esito dell'ultimo ciclo di scansione, oppure che è in corso un ciclo. Se nessun ciclo è mai stato eseguito SHALL indicarlo. Se l'ultimo ciclo è più vecchio del doppio dell'intervallo più breve tra le reti attive, MUST segnalare che le scansioni sembrano ferme.

#### Scenario: Ultimo ciclo riuscito

- **GIVEN** l'ultimo ciclo è iniziato oggi alle 14:00 con esito ok
- **WHEN** si apre la home
- **THEN** la home mostra "Ultima scansione: oggi 14:00, ok"

#### Scenario: Scansioni ferme

- **GIVEN** l'intervallo più breve tra le reti attive è di 60 minuti e l'ultimo ciclo è iniziato 3 ore fa
- **WHEN** si apre la home
- **THEN** la home segnala che le scansioni sembrano ferme

#### Scenario: Servizio appena installato

- **GIVEN** non è ancora stato eseguito nessun ciclo
- **WHEN** si apre la home
- **THEN** la home indica che non ci sono ancora scansioni

### Requirement: Orari nel fuso del server

Tutte le date e gli orari mostrati nelle pagine MUST essere convertiti dal formato UTC del database al fuso orario del server, nel formato italiano giorno/mese/anno e ore:minuti.

#### Scenario: Ora legale

- **GIVEN** un ciclo registrato alle 12:00 UTC del 15/07/2026 e il server sul fuso di Roma
- **WHEN** si apre la home
- **THEN** l'orario dell'ultima scansione è 15/07/2026 14:00
