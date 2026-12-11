# Spec Delta

## Purpose

Definisce il tab Reti, che riunisce riepilogo ed elenco delle reti: per ogni rete mostra quanti IP sono usati e liberi, e nel dettaglio quanti sono in uso, quanti non si vedono da tempo e come è andata l'ultima scansione.

## ADDED Requirements

### Requirement: Elenco delle reti

Il tab Reti SHALL mostrare una riga per ogni rete, anche disattivata, con nome, CIDR, descrizione, attiva sì o no, collegata al server sì o no, IP usati e IP liberi. Il nome della rete SHALL portare al dettaglio della rete. Il tab MUST essere visibile a entrambi i ruoli.

#### Scenario: Due reti, una disattivata

- **GIVEN** le reti "Uffici", attiva, e "Magazzino", disattivata
- **WHEN** un utente apre il tab Reti
- **THEN** vede entrambe le righe, con "Magazzino" segnata come non attiva

#### Scenario: Dal nome al dettaglio

- **WHEN** l'utente clicca sul nome "Uffici"
- **THEN** si apre il dettaglio della rete "Uffici"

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

### Requirement: Dettaglio della rete

Il dettaglio di una rete SHALL mostrare nome, CIDR, descrizione, attiva sì o no, collegata al server sì o no, IP usati e liberi e i conteggi per età. Per una rete inesistente il sistema MUST rispondere con una pagina "non trovato".

#### Scenario: Apertura del dettaglio

- **WHEN** l'utente apre il dettaglio della rete "Uffici"
- **THEN** vede i dati della rete, gli IP usati e liberi e i conteggi per età

#### Scenario: Rete inesistente

- **WHEN** l'utente apre il dettaglio di una rete che non esiste
- **THEN** riceve la pagina "non trovato"

### Requirement: Conteggi per età

Il dettaglio di una rete SHALL mostrare: IP raccolti, IP attivi negli ultimi 7 giorni, IP non visti da più di 30 giorni, IP non visti da più di 90 giorni, IP mai visti. Gli IP mai visti MUST contare solo tra i mai visti. Le soglie di 7, 30 e 90 giorni MUST usare i "giorni fa" delle metriche.

#### Scenario: Rete con IP di età diverse

- **GIVEN** una rete con 5 IP: visti 2, 10, 40 e 100 giorni fa, e uno mai visto
- **WHEN** si apre il dettaglio della rete
- **THEN** il dettaglio mostra 5 raccolti, 1 attivo negli ultimi 7 giorni, 2 non visti da più di 30 giorni, 1 non visto da più di 90 giorni e 1 mai visto

#### Scenario: Soglia dei 7 giorni

- **GIVEN** un IP visto l'ultima volta esattamente 7 giorni fa
- **WHEN** si apre il dettaglio della sua rete
- **THEN** l'IP conta tra gli attivi negli ultimi 7 giorni

#### Scenario: Rete disattivata

- **GIVEN** una rete disattivata con IP raccolti in passato
- **WHEN** si apre il suo dettaglio
- **THEN** la rete compare come non attiva, con i conteggi dei suoi IP

### Requirement: Collegamento all'elenco filtrato

Ogni conteggio per età diverso da zero nel dettaglio della rete SHALL essere un collegamento all'elenco IP filtrato sulla stessa rete e sullo stesso criterio, così che il numero di righe dell'elenco coincida con il conteggio.

#### Scenario: IP non visti da più di 90 giorni

- **GIVEN** il dettaglio della rete "Uffici" mostra 12 IP non visti da più di 90 giorni
- **WHEN** l'utente clicca sul numero 12
- **THEN** si apre l'elenco IP filtrato sulla rete "Uffici" e sugli IP non visti da più di 90 giorni, con 12 righe

### Requirement: Stato dell'ultima scansione

La home e il tab Reti SHALL mostrare data, ora di inizio ed esito dell'ultimo ciclo di scansione, oppure che è in corso un ciclo. Se nessun ciclo è mai stato eseguito SHALL indicarlo. Se l'ultimo ciclo è più vecchio del doppio dell'intervallo impostato, MUST segnalare che le scansioni sembrano ferme.

#### Scenario: Ultimo ciclo riuscito

- **GIVEN** l'ultimo ciclo è iniziato oggi alle 14:00 con esito ok
- **WHEN** si apre il tab Reti
- **THEN** il tab mostra "Ultima scansione: oggi 14:00, ok"

#### Scenario: Scansioni ferme

- **GIVEN** l'intervallo è di 60 minuti e l'ultimo ciclo è iniziato 3 ore fa
- **WHEN** si apre la home
- **THEN** la home segnala che le scansioni sembrano ferme

#### Scenario: Servizio appena installato

- **GIVEN** non è ancora stato eseguito nessun ciclo
- **WHEN** si apre il tab Reti
- **THEN** il tab indica che non ci sono ancora scansioni

### Requirement: Orari nel fuso del server

Tutte le date e gli orari mostrati nelle pagine MUST essere convertiti dal formato UTC del database al fuso orario del server, nel formato italiano giorno/mese/anno e ore:minuti.

#### Scenario: Ora legale

- **GIVEN** un ciclo registrato alle 12:00 UTC del 15/07/2026 e il server sul fuso di Roma
- **WHEN** si apre il tab Reti
- **THEN** l'orario mostrato è 15/07/2026 14:00
