# amministrazione Specification

## Purpose

Definisce le pagine e i comandi con cui l'amministratore governa IP Monitor dal browser: impostazioni con i valori predefiniti, le reti e i loro parametri, storico dei cicli con dettaglio, eliminazione e scansione immediata.

## Requirements

### Requirement: Reti nelle impostazioni

La pagina Impostazioni SHALL elencare tutte le reti, anche disattivate, con nome, CIDR, descrizione, attiva sì o no, collegata al server sì o no e i parametri che la rete ha diversi dai predefiniti. Da ogni riga l'amministratore SHALL poter aprire la modifica della rete e disattivarla o riattivarla. La pagina SHALL avere il pulsante "Nuova rete".

#### Scenario: Due reti, una disattivata

- **GIVEN** le reti "Uffici", attiva con intervallo di 15 minuti, e "Magazzino", disattivata, senza parametri propri
- **WHEN** l'amministratore apre Impostazioni
- **THEN** vede entrambe le reti, "Uffici" con l'intervallo di 15 minuti e "Magazzino" segnata come non attiva

#### Scenario: Disattivazione

- **WHEN** l'amministratore disattiva la rete "Produzione" da Impostazioni
- **THEN** la rete compare come non attiva, non viene più scansionata e i suoi IP restano nell'elenco IP

### Requirement: Nuova rete

Il pulsante "Nuova rete" SHALL aprire una pagina con nome, CIDR, descrizione e i parametri della rete, vuoti. Dopo il salvataggio l'amministratore MUST tornare a Impostazioni con un messaggio di conferma.

#### Scenario: Nuova rete con i valori predefiniti

- **WHEN** l'amministratore preme "Nuova rete" e salva la rete "Produzione" con CIDR 10.100.5.0/24, senza compilare i parametri
- **THEN** torna a Impostazioni, vede "Produzione" attiva con i valori predefiniti, e la rete viene scansionata entro un minuto

### Requirement: Modifica di una rete

La modifica di una rete SHALL mostrare nome, CIDR, descrizione e i parametri della rete già compilati. Accanto a ogni parametro SHALL comparire il valore predefinito che vale se il campo resta vuoto.

#### Scenario: Modifica del nome

- **WHEN** l'amministratore apre la modifica della rete "Produzione", la rinomina "Produzione A" e salva
- **THEN** torna a Impostazioni, che mostra il nome "Produzione A"

#### Scenario: Intervallo proprio

- **GIVEN** l'intervallo predefinito è di 60 minuti
- **WHEN** l'amministratore imposta 15 minuti nella rete "Server" e salva
- **THEN** la rete "Server" viene scansionata ogni 15 minuti e le altre reti restano a 60

#### Scenario: Ritorno al predefinito

- **GIVEN** la rete "Server" ha l'intervallo proprio di 15 minuti
- **WHEN** l'amministratore svuota il campo e salva
- **THEN** la rete "Server" torna all'intervallo predefinito

### Requirement: Errori nel modulo delle reti

Se una rete non rispetta le regole di validazione, oppure un suo parametro è fuori dall'intervallo ammesso, la pagina Nuova rete o Modifica MUST mostrare il messaggio accanto al campo, conservare i valori inseriti e non salvare nulla.

#### Scenario: Rete sovrapposta

- **GIVEN** esiste la rete "Uffici" 10.100.2.0/24
- **WHEN** l'amministratore aggiunge una rete con CIDR 10.100.2.128/25
- **THEN** il modulo mostra che la rete si sovrappone a "Uffici" e conserva i valori inseriti

#### Scenario: CIDR scritto con un indirizzo host

- **WHEN** l'amministratore inserisce 10.100.5.77/24
- **THEN** la rete viene salvata come 10.100.5.0/24

#### Scenario: Parametro fuori intervallo

- **WHEN** l'amministratore imposta 9 tentativi nella rete "Server" e salva
- **THEN** il modulo segnala che i tentativi vanno da 1 a 5 e la rete resta com'era

### Requirement: Storico delle scansioni

La pagina Scansioni SHALL elencare i cicli dal più recente, 50 per pagina, con inizio, fine, durata, esito, reti scansionate, IP controllati e IP attivi. Ogni ciclo SHALL portare al suo dettaglio. Tra due cicli consecutivi distanti più di una volta e mezza l'intervallo più breve tra le reti attive, SHALL comparire una riga che segnala il periodo senza scansioni.

#### Scenario: Servizio fermo per una notte

- **GIVEN** l'intervallo più breve tra le reti attive è di 60 minuti, un ciclo è iniziato alle 20:00 e il successivo alle 07:00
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

Il dettaglio di un ciclo SHALL mostrare inizio, fine, durata, esito e reti scansionate, poi per ogni rete IP controllati e IP che hanno risposto, e per ogni IP controllato se ha risposto e con quale tempo di risposta, in ordine di indirizzo. Se il ciclo è più vecchio della conservazione più breve tra le sue reti e non ha più campioni, il dettaglio MUST indicarlo al posto dei risultati per IP. Per un ciclo inesistente il sistema MUST rispondere con una pagina "non trovato".

#### Scenario: Ciclo di ieri

- **GIVEN** un ciclo di ieri ha controllato 254 IP della rete "Uffici" e 54 hanno risposto
- **WHEN** l'amministratore apre il suo dettaglio
- **THEN** vede "Uffici" con 254 controllati e 54 risposte, e la riga di ogni IP con l'esito

#### Scenario: Campioni scaduti

- **GIVEN** la rete "Uffici" conserva i campioni per 180 giorni e un ciclo su "Uffici" è di 200 giorni fa
- **WHEN** l'amministratore apre il suo dettaglio
- **THEN** vede i dati del ciclo e il messaggio che i risultati per IP non sono più disponibili

### Requirement: Eliminazione di una scansione

Il dettaglio di un ciclo concluso SHALL avere il comando "Elimina questa scansione", che chiede conferma su una pagina separata. Dopo la conferma il sistema SHALL cancellare il ciclo e i suoi risultati e ricalcolare i dati degli IP coinvolti. L'eliminazione MUST essere rifiutata con un messaggio se il ciclo è in corso, se è in corso un altro ciclo o se il ciclo è più vecchio della conservazione più breve tra le sue reti, perché parte dei suoi campioni potrebbe essere già stata cancellata.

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

- **GIVEN** un ciclo di 100 giorni fa ha scansionato "Uffici", che conserva i campioni per 180 giorni, e "Ospiti", che li conserva per 90
- **WHEN** l'amministratore apre il suo dettaglio
- **THEN** il comando "Elimina questa scansione" non compare, e una richiesta di eliminazione inviata comunque viene rifiutata

### Requirement: Pagina Impostazioni

La pagina Impostazioni SHALL mostrare e permettere di modificare i valori predefiniti di: intervallo di scansione, ping contemporanei, timeout, tentativi, server DNS, giorni di conservazione dei campioni e giorni della finestra delle metriche. Ogni valore predefinito vale per le reti che non hanno un valore proprio. Ogni campo MUST indicare l'intervallo di valori ammesso e il valore standard.

#### Scenario: Modifica dell'intervallo

- **GIVEN** la rete "Uffici" non ha un intervallo proprio e la rete "Server" ha 15 minuti
- **WHEN** l'amministratore porta l'intervallo predefinito da 60 a 30 minuti e salva
- **THEN** vede il messaggio "Impostazioni salvate", la pagina mostra 30 minuti, "Uffici" viene scansionata ogni 30 minuti e "Server" resta a 15

#### Scenario: Server DNS di sistema

- **WHEN** l'amministratore lascia vuoto il server DNS e salva
- **THEN** la scansione usa il server DNS di sistema

### Requirement: Errori nelle impostazioni

Se anche un solo valore è fuori dall'intervallo ammesso o non valido, la pagina MUST mostrare il messaggio accanto al campo, conservare i valori inseriti e non salvare nessuna impostazione.

#### Scenario: Due valori, uno errato

- **WHEN** l'amministratore porta l'intervallo a 30 minuti e i tentativi a 9, poi salva
- **THEN** la pagina segnala che i tentativi vanno da 1 a 5
- **AND** anche l'intervallo resta quello salvato in precedenza
