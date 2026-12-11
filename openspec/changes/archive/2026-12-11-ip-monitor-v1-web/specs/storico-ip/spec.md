# Spec Delta

## MODIFIED Requirements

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

## ADDED Requirements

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
