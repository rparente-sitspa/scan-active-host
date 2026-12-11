# storico-ip Specification

## Purpose

Definisce cosa IP Monitor conserva per ogni indirizzo IP e per quanto tempo. Conserva lo stato corrente, i campioni di ping, la presenza giornaliera e lo storico dei nomi DNS, così da poter valutare un IP sulla base della sua storia e non di una fotografia.

## Requirements

### Requirement: Stato corrente dell'IP

Il sistema SHALL mantenere per ogni IP:

- il primo collegamento (data e ora del primo ping riuscito);
- l'ultimo collegamento;
- l'RTT dell'ultimo ping riuscito;
- il nome DNS corrente;
- l'ultimo MAC noto, con la data in cui è stato visto.

Un ciclo in cui l'IP non risponde MUST lasciare invariati primo collegamento, ultimo collegamento e RTT.

#### Scenario: Prima risposta

- **GIVEN** l'IP `10.100.2.40` non ha mai risposto
- **WHEN** risponde nel ciclo delle 09:00 del 10/12/2026
- **THEN** primo e ultimo collegamento valgono entrambi 10/12/2026 09:00

#### Scenario: Risposta successiva

- **GIVEN** il primo collegamento dell'IP è il 10/12/2026 09:00
- **WHEN** risponde nel ciclo delle 15:00 dello stesso giorno
- **THEN** l'ultimo collegamento diventa 15:00 e il primo resta 09:00

#### Scenario: Nessuna risposta

- **GIVEN** l'ultimo collegamento dell'IP è il 10/12/2026 15:00
- **WHEN** non risponde nel ciclo delle 16:00
- **THEN** l'ultimo collegamento resta 10/12/2026 15:00

### Requirement: Campioni di ping

Per ogni IP scansionato in un ciclo, il sistema SHALL salvare un campione con il ciclo di appartenenza, l'esito (riuscito o no) e l'RTT se riuscito.

#### Scenario: Ciclo su una rete /24

- **WHEN** termina un ciclo su una sola rete /24
- **THEN** il ciclo ha 254 campioni, uno per IP

### Requirement: Presenza giornaliera

Il sistema SHALL mantenere per ogni IP e per ogni giorno il numero di scansioni eseguite e il numero di risposte ricevute. Il giorno MUST essere quello del fuso orario del server.

#### Scenario: Più cicli nello stesso giorno

- **GIVEN** il 10/12/2026 l'IP è stato scansionato in 24 cicli e ha risposto in 9
- **WHEN** si consulta la sua presenza giornaliera
- **THEN** per il 10/12/2026 risultano 24 scansioni e 9 risposte

#### Scenario: Ciclo a cavallo della mezzanotte

- **WHEN** un ciclo inizia alle 23:59 del 10/12/2026 ora del server
- **THEN** le sue scansioni vengono contate nel giorno 10/12/2026

### Requirement: Storico dei nomi DNS

Il sistema SHALL conservare per ogni IP i nomi DNS visti, ciascuno con la data da cui è stato visto e la data fino a cui è stato visto. Il nome corrente resta aperto, cioè senza data di fine, finché la ricerca PTR restituisce lo stesso nome.

#### Scenario: Primo nome

- **GIVEN** l'IP non ha nomi registrati
- **WHEN** la ricerca PTR restituisce `pc-rossi.sit.local`
- **THEN** lo storico contiene `pc-rossi.sit.local`, visto da quel ciclo e senza data di fine, e il nome corrente dell'IP è `pc-rossi.sit.local`

#### Scenario: Nome invariato

- **GIVEN** il nome corrente è `pc-rossi.sit.local`
- **WHEN** la ricerca PTR restituisce di nuovo `pc-rossi.sit.local`
- **THEN** lo storico non cambia

#### Scenario: Nome cambiato

- **GIVEN** il nome corrente è `pc-rossi.sit.local`
- **WHEN** la ricerca PTR restituisce `pc-bianchi.sit.local`
- **THEN** il record di `pc-rossi.sit.local` viene chiuso con la data del ciclo, ne viene aperto uno per `pc-bianchi.sit.local` e il nome corrente diventa `pc-bianchi.sit.local`

#### Scenario: Nome confrontato senza maiuscole

- **GIVEN** il nome corrente è `pc-rossi.sit.local`
- **WHEN** la ricerca PTR restituisce `PC-ROSSI.sit.local.`
- **THEN** il nome è considerato invariato e lo storico non cambia

### Requirement: Nome DNS rimosso o non disponibile

Quando il DNS risponde che non esiste un record PTR, il sistema SHALL chiudere il nome aperto e lasciare l'IP senza nome corrente. Quando invece la ricerca fallisce per un errore o un timeout del DNS, il sistema MUST lasciare invariati nome corrente e storico.

#### Scenario: Record PTR cancellato

- **GIVEN** il nome corrente è `pc-rossi.sit.local`
- **WHEN** il DNS risponde che per l'IP non esiste alcun record PTR
- **THEN** il record di `pc-rossi.sit.local` viene chiuso e l'IP risulta senza nome

#### Scenario: DNS non raggiungibile

- **GIVEN** il nome corrente è `pc-rossi.sit.local`
- **WHEN** la ricerca PTR va in timeout
- **THEN** il nome corrente resta `pc-rossi.sit.local` e lo storico non cambia

### Requirement: Conservazione dei dati

Il sistema SHALL cancellare i campioni di ping più vecchi della conservazione della rete dell'IP: 180 giorni per impostazione predefinita, modificabile tra 30 e 3.650 giorni anche per una singola rete. Presenza giornaliera, storico dei nomi e registro dei cicli MUST NOT essere cancellati automaticamente: solo l'amministratore SHALL poter eliminare un singolo ciclo, con i suoi campioni e la sua parte di presenza.

#### Scenario: Pulizia dei campioni vecchi

- **GIVEN** la conservazione è di 180 giorni
- **WHEN** termina un ciclo
- **THEN** non restano campioni di cicli iniziati più di 180 giorni prima

#### Scenario: Conservazione propria di una rete

- **GIVEN** la conservazione predefinita è di 180 giorni e la rete "Ospiti" conserva i campioni per 30 giorni
- **WHEN** termina un ciclo
- **THEN** degli IP di "Ospiti" restano solo i campioni degli ultimi 30 giorni, e degli IP delle altre reti quelli degli ultimi 180

#### Scenario: Riepiloghi conservati

- **GIVEN** la conservazione è di 180 giorni e un IP ha presenza giornaliera di 200 giorni fa
- **WHEN** viene eseguita la pulizia
- **THEN** la presenza giornaliera di 200 giorni fa è ancora presente

#### Scenario: Registro dopo la pulizia

- **GIVEN** la conservazione è di 180 giorni e un ciclo è di 200 giorni fa
- **WHEN** viene eseguita la pulizia
- **THEN** il ciclo di 200 giorni fa è ancora nel registro, senza campioni

### Requirement: Orari registrati in modo univoco

Il sistema MUST registrare tutte le date e gli orari in UTC, in modo da non avere ambiguità al cambio dell'ora legale. Solo il calcolo del giorno usa il fuso orario del server.

#### Scenario: Cambio dell'ora legale

- **WHEN** nella notte del ritorno all'ora solare due cicli partono alle 02:30 ora locale, a un'ora di distanza
- **THEN** i due cicli hanno orari di inizio distinti e ordinati correttamente

### Requirement: Ricalcolo dopo l'eliminazione di un ciclo

Quando un ciclo viene eliminato, il sistema SHALL togliere le sue scansioni e risposte dalla presenza giornaliera e ricalcolare primo collegamento, ultimo collegamento e ultimo RTT degli IP che in quel ciclo hanno risposto, usando i dati rimasti. Nome DNS, storico dei nomi e MAC MUST restare invariati. L'eliminazione MUST avvenire per intero oppure per niente.

#### Scenario: Ultima risposta eliminata

- **GIVEN** un IP ha risposto nei cicli delle 09:00 e delle 10:00 di oggi, con ultimo collegamento alle 10:00
- **WHEN** viene eliminato il ciclo delle 10:00
- **THEN** l'ultimo collegamento dell'IP torna alle 09:00 e l'RTT è quello del ciclo delle 09:00

#### Scenario: Presenza giornaliera

- **GIVEN** oggi un IP ha 24 scansioni e 9 risposte, e ha risposto nel ciclo delle 10:00
- **WHEN** viene eliminato il ciclo delle 10:00
- **THEN** per oggi risultano 23 scansioni e 8 risposte

#### Scenario: Unica risposta dell'IP

- **GIVEN** un IP ha risposto una sola volta, nel ciclo delle 10:00
- **WHEN** viene eliminato quel ciclo
- **THEN** l'IP torna "mai visto", senza primo né ultimo collegamento

#### Scenario: Risposta precedente fuori dalla conservazione

- **GIVEN** un IP ha risposto 200 giorni fa e poi solo nel ciclo delle 10:00 di oggi, e i campioni di 200 giorni fa sono stati cancellati
- **WHEN** viene eliminato il ciclo delle 10:00
- **THEN** l'ultimo collegamento dell'IP diventa il giorno di 200 giorni fa, ricavato dalla presenza giornaliera, senza RTT

#### Scenario: Nome DNS invariato

- **GIVEN** nel ciclo delle 10:00 l'IP ha preso il nome `pc-rossi.sit.local`
- **WHEN** viene eliminato quel ciclo
- **THEN** il nome corrente resta `pc-rossi.sit.local`
