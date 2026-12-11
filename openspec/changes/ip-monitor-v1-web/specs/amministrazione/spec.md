# Spec Delta

## Purpose

Definisce le pagine con cui l'amministratore governa IP Monitor dal browser: le reti da scansionare, lo storico dei cicli con la scansione immediata e le impostazioni.

## ADDED Requirements

### Requirement: Pagina Reti

La pagina Reti SHALL elencare tutte le reti con nome, CIDR, descrizione, attiva sì o no, collegata al server sì o no e numero di IP raccolti. Da questa pagina l'amministratore SHALL poter aggiungere una rete, modificarla, disattivarla e riattivarla.

#### Scenario: Nuova rete

- **WHEN** l'amministratore aggiunge la rete "Produzione" con CIDR 10.100.5.0/24
- **THEN** la rete compare nell'elenco come attiva e viene scansionata dal ciclo successivo

#### Scenario: Disattivazione

- **WHEN** l'amministratore disattiva la rete "Produzione"
- **THEN** la rete compare come non attiva e i suoi IP restano nell'elenco IP

### Requirement: Errori nel modulo delle reti

Se una rete non rispetta le regole di validazione, la pagina MUST mostrare il messaggio accanto al campo, conservare i valori inseriti e non salvare nulla.

#### Scenario: Rete sovrapposta

- **GIVEN** esiste la rete "Uffici" 10.100.2.0/24
- **WHEN** l'amministratore aggiunge una rete con CIDR 10.100.2.128/25
- **THEN** il modulo mostra che la rete si sovrappone a "Uffici" e conserva i valori inseriti

#### Scenario: CIDR scritto con un indirizzo host

- **WHEN** l'amministratore inserisce 10.100.5.77/24
- **THEN** la rete viene salvata come 10.100.5.0/24

### Requirement: Storico delle scansioni

La pagina Scansioni SHALL elencare i cicli dal più recente, 50 per pagina, con inizio, fine, durata, esito, IP controllati e IP attivi. Tra due cicli consecutivi distanti più di una volta e mezza l'intervallo impostato, SHALL comparire una riga che segnala il periodo senza scansioni.

#### Scenario: Servizio fermo per una notte

- **GIVEN** l'intervallo è di 60 minuti, un ciclo è iniziato alle 20:00 e il successivo alle 07:00
- **WHEN** l'amministratore apre la pagina Scansioni
- **THEN** tra i due cicli compare la riga "Nessuna scansione dalle 20:00 alle 07:00"

#### Scenario: Ciclo in corso

- **GIVEN** un ciclo è in corso
- **WHEN** l'amministratore apre la pagina Scansioni
- **THEN** il ciclo compare come "in corso", senza fine né durata

### Requirement: Pulsante Scansiona ora

La pagina Scansioni SHALL avere il pulsante "Scansiona ora". Dopo averlo premuto, l'amministratore MUST vedere se la scansione è stata avviata oppure rifiutata perché un ciclo è già in corso.

#### Scenario: Servizio inattivo

- **GIVEN** nessun ciclo è in corso
- **WHEN** l'amministratore preme "Scansiona ora"
- **THEN** vede il messaggio "Scansione avviata" e il nuovo ciclo compare nello storico

#### Scenario: Ciclo già in corso

- **GIVEN** un ciclo è in corso
- **WHEN** l'amministratore preme "Scansiona ora"
- **THEN** vede il messaggio "Una scansione è già in corso" e non parte un secondo ciclo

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
