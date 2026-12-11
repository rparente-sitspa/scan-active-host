# Spec Delta

## Purpose

Definisce la home, la prima pagina dopo il login: una dashboard con un riquadro per ogni rete scelta dall'utente, che mostra a colpo d'occhio quanti IP sono usati e quanti liberi.

## ADDED Requirements

### Requirement: Riquadri delle reti

La home SHALL mostrare un riquadro per ogni rete da vedere, al massimo 9, in ordine di nome. Ogni riquadro SHALL mostrare nome e CIDR della rete, IP usati, IP liberi e una barra con la quota di IP usati, contati come nel tab Reti. Il riquadro MUST portare al dettaglio della rete.

#### Scenario: Riquadro di una rete

- **GIVEN** la rete "Uffici" 10.100.2.0/24 con 54 IP usati
- **WHEN** l'utente apre la home
- **THEN** il riquadro di "Uffici" mostra 10.100.2.0/24, 54 usati, 200 liberi e la barra al 21%

#### Scenario: Dal riquadro al dettaglio

- **WHEN** l'utente clicca sul riquadro di "Uffici"
- **THEN** si apre il dettaglio della rete "Uffici"

#### Scenario: Rete disattivata tra quelle scelte

- **GIVEN** l'utente ha scelto la rete "Magazzino", poi disattivata
- **WHEN** apre la home
- **THEN** il riquadro di "Magazzino" compare segnato come non attivo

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
