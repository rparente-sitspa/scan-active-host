# Spec Delta

## MODIFIED Requirements

### Requirement: Indirizzi scansionati

In ogni ciclo pianificato il sistema SHALL scansionare tutti gli indirizzi host delle reti attive. Un ciclo avviato con una scansione immediata SHALL scansionare gli indirizzi host delle sole reti scelte che sono ancora attive. Per le reti fino a /30 sono esclusi l'indirizzo di rete e quello di broadcast; per /31 e /32 si scansionano tutti gli indirizzi.

#### Scenario: Rete /24

- **GIVEN** la rete attiva `10.100.2.0/24`
- **WHEN** parte un ciclo
- **THEN** vengono scansionati 254 indirizzi, da `10.100.2.1` a `10.100.2.254`

#### Scenario: Reti disattivate escluse

- **GIVEN** la rete `10.100.9.0/24` è disattivata
- **WHEN** parte un ciclo
- **THEN** nessun indirizzo di `10.100.9.0/24` viene scansionato

#### Scenario: Ciclo su reti scelte

- **GIVEN** le reti attive `10.100.2.0/24` e `10.100.3.0/24`
- **WHEN** parte un ciclo immediato con la sola rete `10.100.3.0/24`
- **THEN** vengono scansionati solo i 254 indirizzi di `10.100.3.0/24`

#### Scenario: Rete scelta disattivata prima dell'avvio

- **GIVEN** è stata chiesta una scansione immediata delle reti "Uffici" e "Magazzino"
- **WHEN** "Magazzino" viene disattivata prima che il ciclo parta
- **THEN** il ciclo scansiona solo "Uffici"

### Requirement: Registro dei cicli

Il sistema SHALL registrare ogni ciclo con data e ora di inizio e fine, esito (ok, errore, interrotto), reti scansionate, numero di IP controllati e numero di IP che hanno risposto. Un ciclo rimasto senza fine dopo un arresto del servizio MUST essere segnato come interrotto al riavvio.

#### Scenario: Ciclo completato

- **WHEN** un ciclo controlla 1.000 IP e 312 rispondono
- **THEN** il registro contiene inizio, fine, esito "ok", le reti scansionate, 1.000 IP controllati e 312 attivi

#### Scenario: Errore durante il ciclo

- **WHEN** durante un ciclo si verifica un errore che impedisce di completarlo, per esempio il database non scrivibile
- **THEN** il ciclo viene registrato con esito "errore" e il servizio continua con il ciclo successivo

#### Scenario: Servizio arrestato durante un ciclo

- **GIVEN** il servizio si è fermato mentre un ciclo era in corso
- **WHEN** il servizio si riavvia
- **THEN** quel ciclo risulta con esito "interrotto"

#### Scenario: Servizio fermo per ore

- **GIVEN** il servizio è rimasto fermo dalle 18:00 alle 08:00
- **WHEN** si consulta il registro dei cicli
- **THEN** in quell'intervallo non risulta alcun ciclo, e il vuoto è visibile confrontando gli orari dei cicli

### Requirement: Scansione immediata

Il sistema SHALL accettare una richiesta di scansione immediata, con l'elenco delle reti da scansionare oppure per tutte le reti attive. La richiesta avvia subito un ciclo e non sposta la pianificazione. Se un ciclo è già in corso, la richiesta MUST essere respinta con un esito che lo indica.

#### Scenario: Richiesta con il servizio inattivo

- **GIVEN** nessun ciclo è in corso
- **WHEN** arriva una richiesta di scansione immediata
- **THEN** un ciclo parte entro pochi secondi

#### Scenario: Richiesta per una rete

- **GIVEN** nessun ciclo è in corso e le reti attive sono "Uffici" e "Server"
- **WHEN** arriva una richiesta di scansione immediata per "Server"
- **THEN** parte un ciclo che scansiona solo "Server", e il ciclo pianificato successivo scansiona di nuovo tutte le reti attive

#### Scenario: Richiesta durante un ciclo

- **GIVEN** un ciclo è in corso
- **WHEN** arriva una richiesta di scansione immediata
- **THEN** la richiesta viene respinta con l'indicazione "ciclo già in corso" e non parte un secondo ciclo
