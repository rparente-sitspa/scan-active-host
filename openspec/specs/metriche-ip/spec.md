# metriche-ip Specification

## Purpose

Definisce le metriche con cui l'amministratore valuta se un IP è ancora in uso: ultimo collegamento, primo collegamento, giorni di presenza e tasso di risposta. Le metriche non penalizzano un IP per i periodi in cui il servizio non ha scansionato.

## Requirements

### Requirement: Ultimo collegamento

Il sistema SHALL fornire per ogni IP la data e l'ora dell'ultimo ping riuscito e il numero di giorni interi trascorsi da allora. Per un IP che non ha mai risposto SHALL indicare "mai visto".

#### Scenario: IP visto di recente

- **GIVEN** oggi è il 10/12/2026 e l'ultimo ping riuscito è del 07/12/2026 14:00
- **WHEN** si calcolano le metriche
- **THEN** l'ultimo collegamento è 07/12/2026 14:00, cioè 3 giorni fa

#### Scenario: IP mai visto

- **GIVEN** l'IP non ha mai risposto
- **WHEN** si calcolano le metriche
- **THEN** l'ultimo collegamento è "mai visto" e i giorni trascorsi non sono definiti

### Requirement: Primo collegamento

Il sistema SHALL fornire per ogni IP la data e l'ora del primo ping riuscito. Per un IP che non ha mai risposto SHALL indicare "mai visto".

#### Scenario: IP nuovo

- **GIVEN** l'IP ha risposto per la prima volta il 09/12/2026 10:00
- **WHEN** si calcolano le metriche
- **THEN** il primo collegamento è 09/12/2026 10:00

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

### Requirement: Tasso di risposta

Il sistema SHALL calcolare, per ogni IP, il rapporto in percentuale tra risposte ricevute e scansioni eseguite negli ultimi N giorni, con N uguale a quello dei giorni di presenza. Se nel periodo l'IP non è stato scansionato, il tasso MUST risultare non disponibile e non 0%.

#### Scenario: Server sempre acceso

- **GIVEN** negli ultimi 30 giorni l'IP ha 720 scansioni e 720 risposte
- **WHEN** si calcolano le metriche
- **THEN** il tasso di risposta è 100%

#### Scenario: PC usato poche ore

- **GIVEN** negli ultimi 30 giorni l'IP ha 720 scansioni e 120 risposte
- **WHEN** si calcolano le metriche
- **THEN** il tasso di risposta è 16,7%

#### Scenario: Rete disattivata da più di N giorni

- **GIVEN** la rete dell'IP è disattivata da 40 giorni e N vale 30
- **WHEN** si calcolano le metriche
- **THEN** il tasso di risposta è non disponibile e i giorni di presenza sono 0 su 0 giorni scansionati
