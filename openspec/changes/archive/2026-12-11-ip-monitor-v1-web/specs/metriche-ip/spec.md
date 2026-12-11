# Spec Delta

## MODIFIED Requirements

### Requirement: Giorni di presenza

Il sistema SHALL contare, per ogni IP, i giorni con almeno una risposta negli ultimi N giorni, oggi compreso. N è la finestra delle metriche della rete dell'IP: quella propria della rete, se impostata, altrimenti quella predefinita, che vale 30 ed è modificabile tra 1 e 365. Insieme al conteggio SHALL fornire il numero di giorni in cui l'IP è stato scansionato nello stesso periodo.

#### Scenario: Dispositivo a giorni alterni

- **GIVEN** negli ultimi 30 giorni l'IP è stato scansionato in 30 giorni e ha risposto in 15
- **WHEN** si calcolano le metriche
- **THEN** i giorni di presenza sono 15 su 30 giorni scansionati

#### Scenario: Servizio fermo per una settimana

- **GIVEN** negli ultimi 30 giorni il servizio ha scansionato solo in 23 giorni, e l'IP ha risposto in tutti e 23
- **WHEN** si calcolano le metriche
- **THEN** i giorni di presenza sono 23 su 23 giorni scansionati, e i 7 giorni senza scansioni non contano come assenze

#### Scenario: Finestra propria di una rete

- **GIVEN** la finestra predefinita è di 30 giorni e la rete "Server" ha una finestra propria di 7 giorni
- **WHEN** si calcolano le metriche di un IP di "Server" scansionato e presente ogni giorno
- **THEN** i giorni di presenza sono 7 su 7 giorni scansionati
