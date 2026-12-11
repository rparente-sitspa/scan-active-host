# Spec Delta

## Purpose

Definisce le pagine e i comandi con cui l'amministratore governa IP Monitor dal browser: aggiunta e modifica delle reti, storico dei cicli con dettaglio, eliminazione e scansione immediata, impostazioni.

## ADDED Requirements

### Requirement: Nuova rete

Il tab Reti SHALL avere, solo per l'amministratore, il pulsante "Nuova rete", che apre una pagina con i campi nome, CIDR e descrizione. Dopo il salvataggio l'amministratore MUST arrivare al dettaglio della nuova rete.

#### Scenario: Nuova rete

- **WHEN** l'amministratore preme "Nuova rete" e salva la rete "Produzione" con CIDR 10.100.5.0/24
- **THEN** vede il dettaglio di "Produzione", attiva, e la rete viene scansionata dal ciclo successivo

### Requirement: Modifica e attivazione di una rete

Il dettaglio di una rete SHALL avere, solo per l'amministratore, il comando "Modifica", che apre una pagina con nome, CIDR e descrizione già compilati, e il comando per disattivare o riattivare la rete.

#### Scenario: Modifica del nome

- **WHEN** l'amministratore apre "Modifica" sulla rete "Produzione", la rinomina "Produzione A" e salva
- **THEN** torna al dettaglio della rete, che mostra il nome "Produzione A"

#### Scenario: Disattivazione

- **WHEN** l'amministratore disattiva la rete "Produzione" dal suo dettaglio
- **THEN** la rete compare come non attiva e i suoi IP restano nell'elenco IP

### Requirement: Errori nel modulo delle reti

Se una rete non rispetta le regole di validazione, la pagina Nuova rete o Modifica MUST mostrare il messaggio accanto al campo, conservare i valori inseriti e non salvare nulla.

#### Scenario: Rete sovrapposta

- **GIVEN** esiste la rete "Uffici" 10.100.2.0/24
- **WHEN** l'amministratore aggiunge una rete con CIDR 10.100.2.128/25
- **THEN** il modulo mostra che la rete si sovrappone a "Uffici" e conserva i valori inseriti

#### Scenario: CIDR scritto con un indirizzo host

- **WHEN** l'amministratore inserisce 10.100.5.77/24
- **THEN** la rete viene salvata come 10.100.5.0/24

### Requirement: Storico delle scansioni

La pagina Scansioni SHALL elencare i cicli dal più recente, 50 per pagina, con inizio, fine, durata, esito, reti scansionate, IP controllati e IP attivi. Ogni ciclo SHALL portare al suo dettaglio. Tra due cicli consecutivi distanti più di una volta e mezza l'intervallo impostato, SHALL comparire una riga che segnala il periodo senza scansioni.

#### Scenario: Servizio fermo per una notte

- **GIVEN** l'intervallo è di 60 minuti, un ciclo è iniziato alle 20:00 e il successivo alle 07:00
- **WHEN** l'amministratore apre la pagina Scansioni
- **THEN** tra i due cicli compare la riga "Nessuna scansione dalle 20:00 alle 07:00"

#### Scenario: Ciclo in corso

- **GIVEN** un ciclo è in corso
- **WHEN** l'amministratore apre la pagina Scansioni
- **THEN** il ciclo compare come "in corso", senza fine né durata

### Requirement: Pulsante Scansiona ora

La pagina Scansioni SHALL avere il pulsante "Scansiona ora" con una casella per ogni rete attiva e la scelta "Tutte le reti attive". Dopo averlo premuto, l'amministratore MUST vedere se la scansione è stata avviata oppure rifiutata perché un ciclo è già in corso. Senza nessuna rete scelta, la richiesta MUST essere rifiutata con un messaggio.

#### Scenario: Servizio inattivo

- **GIVEN** nessun ciclo è in corso
- **WHEN** l'amministratore sceglie "Tutte le reti attive" e preme "Scansiona ora"
- **THEN** vede il messaggio "Scansione avviata" e il nuovo ciclo compare nello storico

#### Scenario: Due reti scelte

- **GIVEN** le reti attive "Uffici", "Produzione" e "Server"
- **WHEN** l'amministratore sceglie "Uffici" e "Server" e preme "Scansiona ora"
- **THEN** parte un ciclo che scansiona solo "Uffici" e "Server", e lo storico lo mostra con queste due reti

#### Scenario: Nessuna rete scelta

- **WHEN** l'amministratore preme "Scansiona ora" senza scegliere nessuna rete
- **THEN** vede il messaggio "Scegli almeno una rete" e non parte nessun ciclo

#### Scenario: Ciclo già in corso

- **GIVEN** un ciclo è in corso
- **WHEN** l'amministratore preme "Scansiona ora"
- **THEN** vede il messaggio "Una scansione è già in corso" e non parte un secondo ciclo

### Requirement: Dettaglio di una scansione

Il dettaglio di un ciclo SHALL mostrare inizio, fine, durata, esito e reti scansionate, poi per ogni rete IP controllati e IP che hanno risposto, e per ogni IP controllato se ha risposto e con quale tempo di risposta, in ordine di indirizzo. Se i campioni del ciclo sono già stati cancellati dalla conservazione, il dettaglio MUST indicarlo al posto dei risultati per IP. Per un ciclo inesistente il sistema MUST rispondere con una pagina "non trovato".

#### Scenario: Ciclo di ieri

- **GIVEN** un ciclo di ieri ha controllato 254 IP della rete "Uffici" e 54 hanno risposto
- **WHEN** l'amministratore apre il suo dettaglio
- **THEN** vede "Uffici" con 254 controllati e 54 risposte, e la riga di ogni IP con l'esito

#### Scenario: Campioni scaduti

- **GIVEN** la conservazione è di 180 giorni e un ciclo è di 200 giorni fa
- **WHEN** l'amministratore apre il suo dettaglio
- **THEN** vede i dati del ciclo e il messaggio che i risultati per IP non sono più disponibili

### Requirement: Eliminazione di una scansione

Il dettaglio di un ciclo concluso SHALL avere il comando "Elimina questa scansione", che chiede conferma su una pagina separata. Dopo la conferma il sistema SHALL cancellare il ciclo e i suoi risultati e ricalcolare i dati degli IP coinvolti. L'eliminazione MUST essere rifiutata con un messaggio se il ciclo è in corso, se è in corso un altro ciclo o se i campioni del ciclo sono già stati cancellati dalla conservazione.

#### Scenario: Eliminazione confermata

- **GIVEN** un ciclo concluso di ieri
- **WHEN** l'amministratore preme "Elimina questa scansione" e conferma
- **THEN** torna alla pagina Scansioni con il messaggio "Scansione eliminata" e il ciclo non compare più nello storico

#### Scenario: Conferma annullata

- **WHEN** l'amministratore preme "Elimina questa scansione" e poi "Annulla"
- **THEN** torna al dettaglio del ciclo e nulla viene cancellato

#### Scenario: Ciclo in corso

- **GIVEN** un ciclo è in corso
- **WHEN** l'amministratore prova a eliminare un ciclo
- **THEN** vede il messaggio "Una scansione è in corso: riprova quando è finita" e nulla viene cancellato

#### Scenario: Ciclo oltre la conservazione

- **GIVEN** la conservazione è di 180 giorni e un ciclo è di 200 giorni fa
- **WHEN** l'amministratore apre il suo dettaglio
- **THEN** il comando "Elimina questa scansione" non compare, e una richiesta di eliminazione inviata comunque viene rifiutata

### Requirement: Pagina Impostazioni

La pagina Impostazioni SHALL mostrare e permettere di modificare: intervallo di scansione, ping contemporanei, timeout, tentativi, server DNS, giorni di conservazione dei campioni e giorni della finestra delle metriche. Ogni campo MUST indicare l'intervallo di valori ammesso e il valore predefinito.

#### Scenario: Modifica dell'intervallo

- **WHEN** l'amministratore porta l'intervallo da 60 a 30 minuti e salva
- **THEN** vede il messaggio "Impostazioni salvate" e la pagina mostra 30 minuti

#### Scenario: Server DNS di sistema

- **WHEN** l'amministratore lascia vuoto il server DNS e salva
- **THEN** la scansione usa il server DNS di sistema

### Requirement: Errori nelle impostazioni

Se anche un solo valore è fuori dall'intervallo ammesso o non valido, la pagina MUST mostrare il messaggio accanto al campo, conservare i valori inseriti e non salvare nessuna impostazione.

#### Scenario: Due valori, uno errato

- **WHEN** l'amministratore porta l'intervallo a 30 minuti e i tentativi a 9, poi salva
- **THEN** la pagina segnala che i tentativi vanno da 1 a 5
- **AND** anche l'intervallo resta quello salvato in precedenza
