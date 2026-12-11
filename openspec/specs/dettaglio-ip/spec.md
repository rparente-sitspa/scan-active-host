# dettaglio-ip Specification

## Purpose

Definisce la pagina di dettaglio di un IP, dove l'amministratore verifica prima di decidere: presenza giorno per giorno, nomi DNS avuti nel tempo e ultime risposte al ping.

## Requirements

### Requirement: Dati principali dell'IP

Il dettaglio SHALL mostrare indirizzo, rete, nome (quello impostato a mano seguito tra parentesi dal nome DNS corrente, altrimenti il nome DNS corrente), MAC con la data in cui è stato visto, primo e ultimo collegamento, ultimo tempo di risposta e le metriche dell'elenco: giorni fa, giorni di presenza e tasso di risposta. Un IP inesistente MUST dare una pagina "non trovato".

#### Scenario: IP esistente

- **WHEN** l'utente apre il dettaglio di 10.100.2.15
- **THEN** vede gli stessi valori mostrati nella riga dell'elenco, più primo collegamento, data del MAC e ultimo tempo di risposta

#### Scenario: Nome impostato a mano

- **GIVEN** l'IP ha il nome impostato "PC Rossi contabilità" e il nome DNS "pc-015.sit.local"
- **WHEN** l'utente apre il dettaglio
- **THEN** il nome è "PC Rossi contabilità (pc-015.sit.local)"; senza nome DNS è "PC Rossi contabilità (nessun nome DNS)"

#### Scenario: IP inesistente

- **WHEN** l'utente apre il dettaglio di un IP che non esiste
- **THEN** riceve una pagina "non trovato"

### Requirement: Calendario di presenza

Il dettaglio SHALL mostrare un calendario degli ultimi 180 giorni, oggi compreso, nel fuso del server. Ogni giorno MUST distinguere tre casi: almeno una risposta, scansionato senza risposte, non scansionato. Per ogni giorno SHALL essere consultabile il numero di risposte e di scansioni.

#### Scenario: Giorni diversi

- **GIVEN** l'IP ha risposto lunedì 8 volte su 24, martedì 0 su 24 e mercoledì il servizio era fermo
- **WHEN** l'utente apre il dettaglio
- **THEN** lunedì è segnato come presente con "8 risposte su 24 scansioni", martedì come assente e mercoledì come non scansionato

#### Scenario: IP creato da poco

- **GIVEN** l'IP è stato creato 10 giorni fa
- **WHEN** l'utente apre il dettaglio
- **THEN** i giorni precedenti la creazione risultano non scansionati

### Requirement: Storico dei nomi DNS

Il dettaglio SHALL elencare tutti i nomi DNS avuti dall'IP, dal più recente, ciascuno con la data da cui è stato visto e la data fino a cui è stato visto, oppure "ancora in uso" per il nome corrente.

#### Scenario: Nome cambiato

- **GIVEN** l'IP si chiamava "pc-old.sit.local" fino al 01/12/2026 e da allora si chiama "pc-new.sit.local"
- **WHEN** l'utente apre il dettaglio
- **THEN** vede prima "pc-new.sit.local" ancora in uso, poi "pc-old.sit.local" fino al 01/12/2026

### Requirement: Ultime risposte al ping

Il dettaglio SHALL elencare i risultati dell'IP negli ultimi 48 cicli in cui è stato scansionato, dal più recente: data e ora del ciclo, risposta sì o no e tempo di risposta.

#### Scenario: Risultati recenti

- **GIVEN** l'IP è stato scansionato in 100 cicli
- **WHEN** l'utente apre il dettaglio
- **THEN** vede i 48 cicli più recenti, ciascuno con orario, esito e tempo di risposta se ha risposto

#### Scenario: Campioni scaduti

- **GIVEN** l'IP non è più scansionato da oltre il periodo di conservazione dei campioni
- **WHEN** l'utente apre il dettaglio
- **THEN** la sezione indica che non ci sono risultati recenti, mentre calendario e storico dei nomi restano visibili
