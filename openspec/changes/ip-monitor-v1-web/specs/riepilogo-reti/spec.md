# Spec Delta

## Purpose

Definisce la pagina di riepilogo, la prima vista dopo il login: per ogni rete mostra quanti IP sono in uso, quanti non si vedono da tempo e come è andata l'ultima scansione.

## ADDED Requirements

### Requirement: Conteggi per rete

Il riepilogo SHALL mostrare una riga per ogni rete con: nome, CIDR, attiva sì o no, IP totali, IP attivi negli ultimi 7 giorni, IP non visti da più di 30 giorni, IP non visti da più di 90 giorni, IP mai visti. Gli IP mai visti MUST contare solo tra i mai visti. Le soglie di 7, 30 e 90 giorni MUST usare i "giorni fa" delle metriche.

#### Scenario: Rete con IP di età diverse

- **GIVEN** una rete con 5 IP: visti 2, 10, 40 e 100 giorni fa, e uno mai visto
- **WHEN** si apre il riepilogo
- **THEN** la riga della rete mostra 5 totali, 1 attivo negli ultimi 7 giorni, 2 non visti da più di 30 giorni, 1 non visto da più di 90 giorni e 1 mai visto

#### Scenario: Soglia dei 7 giorni

- **GIVEN** un IP visto l'ultima volta esattamente 7 giorni fa
- **WHEN** si apre il riepilogo
- **THEN** l'IP conta tra gli attivi negli ultimi 7 giorni

#### Scenario: Rete disattivata

- **GIVEN** una rete disattivata con IP raccolti in passato
- **WHEN** si apre il riepilogo
- **THEN** la rete compare come non attiva, con i conteggi dei suoi IP

### Requirement: Collegamento all'elenco filtrato

Ogni conteggio diverso da zero nel riepilogo SHALL essere un collegamento all'elenco IP filtrato sulla stessa rete e sullo stesso criterio, così che il numero di righe dell'elenco coincida con il conteggio.

#### Scenario: IP non visti da più di 90 giorni

- **GIVEN** il riepilogo mostra 12 IP non visti da più di 90 giorni nella rete "Uffici"
- **WHEN** l'utente clicca sul numero 12
- **THEN** si apre l'elenco IP filtrato sulla rete "Uffici" e sugli IP non visti da più di 90 giorni, con 12 righe

### Requirement: Stato dell'ultima scansione

Il riepilogo SHALL mostrare data, ora di inizio ed esito dell'ultimo ciclo di scansione, oppure che è in corso un ciclo. Se nessun ciclo è mai stato eseguito SHALL indicarlo. Se l'ultimo ciclo è più vecchio del doppio dell'intervallo impostato, il riepilogo MUST segnalare che le scansioni sembrano ferme.

#### Scenario: Ultimo ciclo riuscito

- **GIVEN** l'ultimo ciclo è iniziato oggi alle 14:00 con esito ok
- **WHEN** si apre il riepilogo
- **THEN** il riepilogo mostra "Ultima scansione: oggi 14:00, ok"

#### Scenario: Scansioni ferme

- **GIVEN** l'intervallo è di 60 minuti e l'ultimo ciclo è iniziato 3 ore fa
- **WHEN** si apre il riepilogo
- **THEN** il riepilogo segnala che le scansioni sembrano ferme

#### Scenario: Servizio appena installato

- **GIVEN** non è ancora stato eseguito nessun ciclo
- **WHEN** si apre il riepilogo
- **THEN** il riepilogo indica che non ci sono ancora scansioni

### Requirement: Orari nel fuso del server

Tutte le date e gli orari mostrati nelle pagine MUST essere convertiti dal formato UTC del database al fuso orario del server, nel formato italiano giorno/mese/anno e ore:minuti.

#### Scenario: Ora legale

- **GIVEN** un ciclo registrato alle 12:00 UTC del 15/07/2026 e il server sul fuso di Roma
- **WHEN** si apre il riepilogo
- **THEN** l'orario mostrato è 15/07/2026 14:00
