# gestione-reti Specification

## Purpose

Definisce quali reti IPv4 IP Monitor deve scansionare e come l'amministratore le aggiunge, le modifica, le attiva e le disattiva, senza reti fisse nel codice.

## Requirements

### Requirement: Rete definita in formato CIDR

Il sistema SHALL accettare una rete con nome obbligatorio, CIDR IPv4 obbligatorio e descrizione facoltativa. Il CIDR SHALL essere normalizzato all'indirizzo di rete. Per ogni rete il sistema MUST registrare la data di creazione.

#### Scenario: Rete valida

- **WHEN** l'amministratore aggiunge la rete "Uffici" con CIDR `10.100.2.0/24`
- **THEN** la rete viene salvata, attiva, con data di creazione

#### Scenario: CIDR scritto con un indirizzo host

- **WHEN** l'amministratore aggiunge una rete con CIDR `10.100.2.77/24`
- **THEN** la rete viene salvata con CIDR `10.100.2.0/24`

#### Scenario: CIDR non valido

- **WHEN** l'amministratore aggiunge una rete con CIDR `10.100.300.0/24`, `10.100.2.0/33` oppure un indirizzo IPv6
- **THEN** la rete non viene salvata e viene restituito un errore che indica il CIDR non valido

#### Scenario: Nome mancante

- **WHEN** l'amministratore aggiunge una rete senza nome
- **THEN** la rete non viene salvata e viene restituito un errore che indica il nome obbligatorio

### Requirement: Dimensione massima della rete

Il sistema MUST rifiutare le reti con più di 4.094 indirizzi host, cioè con prefisso più corto di /20.

#### Scenario: Rete troppo grande

- **WHEN** l'amministratore aggiunge una rete con CIDR `10.0.0.0/16`
- **THEN** la rete non viene salvata e l'errore indica il limite di /20

#### Scenario: Rete al limite

- **WHEN** l'amministratore aggiunge una rete con CIDR `10.0.0.0/20`
- **THEN** la rete viene salvata

### Requirement: Reti non sovrapposte

Il sistema MUST rifiutare una rete i cui indirizzi si sovrappongono anche in parte a quelli di un'altra rete già definita, attiva o disattivata.

#### Scenario: Rete contenuta in un'altra

- **GIVEN** esiste la rete `10.100.0.0/22`
- **WHEN** l'amministratore aggiunge la rete `10.100.2.0/24`
- **THEN** la rete non viene salvata e l'errore indica la rete con cui si sovrappone

#### Scenario: Reti adiacenti

- **GIVEN** esiste la rete `10.100.2.0/24`
- **WHEN** l'amministratore aggiunge la rete `10.100.3.0/24`
- **THEN** la rete viene salvata

### Requirement: Modifica di una rete

Il sistema SHALL permettere di modificare nome, descrizione e CIDR di una rete, con le stesse regole di validazione dell'aggiunta. Gli IP già raccolti che restano fuori dal nuovo CIDR MUST essere conservati con il loro storico, ma non vengono più scansionati.

#### Scenario: CIDR ristretto

- **GIVEN** la rete "Uffici" è `10.100.2.0/23` e ha IP raccolti in `10.100.3.0/24`
- **WHEN** l'amministratore cambia il CIDR in `10.100.2.0/24`
- **THEN** gli IP di `10.100.3.0/24` restano nel database con il loro storico e non vengono più scansionati

### Requirement: Attivazione e disattivazione

Il sistema SHALL permettere di attivare e disattivare una rete. Solo le reti attive vengono scansionate. Gli IP di una rete disattivata MUST essere conservati con tutto il loro storico.

#### Scenario: Rete disattivata

- **GIVEN** la rete "Ospiti" è attiva e ha IP raccolti
- **WHEN** l'amministratore la disattiva
- **THEN** i cicli successivi non la scansionano e i suoi IP restano consultabili con il loro storico

#### Scenario: Rete riattivata

- **GIVEN** la rete "Ospiti" è disattivata
- **WHEN** l'amministratore la riattiva
- **THEN** il ciclo successivo la scansiona di nuovo e aggiorna gli stessi IP, senza crearne dei duplicati

### Requirement: Rete collegata direttamente al server

Il sistema SHALL determinare a ogni ciclo se una rete è collegata direttamente al server. Una rete è collegata se il CIDR contiene l'indirizzo IPv4 di una delle interfacce di rete attive del server. Il valore MUST essere registrato sulla rete.

#### Scenario: Rete della scheda del server

- **GIVEN** il server ha un'interfaccia attiva con indirizzo `10.100.2.5/24`
- **WHEN** parte un ciclo di scansione
- **THEN** la rete `10.100.2.0/24` risulta collegata al server

#### Scenario: Rete instradata

- **GIVEN** nessuna interfaccia del server ha un indirizzo in `10.100.8.0/24`
- **WHEN** parte un ciclo di scansione
- **THEN** la rete `10.100.8.0/24` risulta non collegata al server
