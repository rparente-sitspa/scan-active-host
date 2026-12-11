# scansione Specification

## Purpose

Definisce il ciclo di raccolta di IP Monitor. Il ciclo ha quattro fasi:

- verifica con il ping quali IP delle reti attive rispondono;
- legge i MAC dalla cache ARP;
- risolve i nomi DNS;
- registra ogni ciclo, così un'assenza di dati non si confonde con un IP inattivo.

## Requirements

### Requirement: Scansione pianificata

Il sistema SHALL avviare un ciclo di scansione a intervalli regolari, 24 ore su 24 e 7 giorni su 7, finché il servizio è in esecuzione. L'intervallo predefinito è 60 minuti. Una modifica dell'intervallo MUST valere dal ciclo successivo, senza riavviare il servizio.

#### Scenario: Intervallo predefinito

- **GIVEN** l'intervallo non è mai stato modificato
- **WHEN** termina un ciclo iniziato alle 10:00
- **THEN** il ciclo successivo parte alle 11:00

#### Scenario: Intervallo modificato

- **GIVEN** l'intervallo è di 60 minuti
- **WHEN** l'amministratore lo porta a 30 minuti
- **THEN** il ciclo successivo parte 30 minuti dopo l'inizio dell'ultimo ciclo, senza riavvio del servizio

#### Scenario: Avvio del servizio

- **WHEN** il servizio si avvia
- **THEN** il primo ciclo parte entro un minuto dall'avvio

### Requirement: Indirizzi scansionati

In ogni ciclo il sistema SHALL scansionare tutti gli indirizzi host delle reti attive. Per le reti fino a /30 sono esclusi l'indirizzo di rete e quello di broadcast; per /31 e /32 si scansionano tutti gli indirizzi.

#### Scenario: Rete /24

- **GIVEN** la rete attiva `10.100.2.0/24`
- **WHEN** parte un ciclo
- **THEN** vengono scansionati 254 indirizzi, da `10.100.2.1` a `10.100.2.254`

#### Scenario: Reti disattivate escluse

- **GIVEN** la rete `10.100.9.0/24` è disattivata
- **WHEN** parte un ciclo
- **THEN** nessun indirizzo di `10.100.9.0/24` viene scansionato

### Requirement: Creazione degli IP alla prima scansione

Il sistema SHALL creare un record per ogni indirizzo host di una rete la prima volta che la scansiona, anche se l'indirizzo non risponde. Un IP che non ha mai risposto è "mai visto". I record MUST restare anche se la rete viene disattivata o il suo CIDR cambia.

#### Scenario: Prima scansione di una rete nuova

- **GIVEN** la rete `10.100.5.0/24` è stata appena aggiunta
- **WHEN** termina il primo ciclo e solo 12 indirizzi hanno risposto
- **THEN** esistono 254 record IP per la rete, 242 dei quali risultano mai visti

### Requirement: Ping con secondo tentativo

Il sistema SHALL verificare ogni indirizzo con un ping ICMP, con un timeout predefinito di 1.000 ms. Se un tentativo fallisce, il sistema MUST riprovare fino al numero di tentativi impostato, 2 per impostazione predefinita. Un indirizzo risponde se almeno un tentativo riesce, e il sistema MUST registrarne l'RTT.

#### Scenario: Risposta al primo tentativo

- **WHEN** l'indirizzo risponde al primo ping in 3 ms
- **THEN** viene registrato come riuscito con RTT di 3 ms, senza secondo tentativo

#### Scenario: Risposta al secondo tentativo

- **WHEN** il primo ping va in timeout e il secondo riesce
- **THEN** l'indirizzo viene registrato come riuscito

#### Scenario: Nessuna risposta

- **WHEN** entrambi i tentativi falliscono
- **THEN** l'indirizzo viene registrato come non riuscito

#### Scenario: Risposta di errore dal router

- **WHEN** al ping arriva una risposta ICMP diversa da echo reply, per esempio "destinazione non raggiungibile" inviata da un router
- **THEN** il tentativo conta come fallito

### Requirement: Ping in parallelo

Il sistema SHALL inviare i ping a più indirizzi contemporaneamente, senza superare il parallelismo impostato (predefinito 64). Con circa 1.000 indirizzi e i valori predefiniti, un ciclo MUST terminare entro 5 minuti.

#### Scenario: Limite di parallelismo

- **GIVEN** il parallelismo è 64
- **WHEN** parte un ciclo su 1.000 indirizzi
- **THEN** in nessun momento ci sono più di 64 ping in corso

### Requirement: MAC dalla cache ARP

Per ogni indirizzo che ha risposto, in una rete collegata direttamente al server, il sistema SHALL leggere il MAC dalla cache ARP del server. Se il MAC viene trovato, il sistema MUST aggiornare il MAC dell'IP e la data in cui è stato visto. Per le reti instradate non viene letto alcun MAC.

#### Scenario: MAC trovato

- **GIVEN** la rete `10.100.2.0/24` è collegata al server
- **WHEN** `10.100.2.20` risponde e la cache ARP contiene il MAC `00-11-22-33-44-55`
- **THEN** l'IP registra quel MAC con la data e l'ora del ciclo

#### Scenario: MAC non trovato

- **GIVEN** l'IP `10.100.2.20` ha già un MAC registrato
- **WHEN** risponde, ma la cache ARP non contiene una voce valida per lui
- **THEN** il MAC registrato in precedenza resta invariato

#### Scenario: Rete instradata

- **GIVEN** la rete `10.100.8.0/24` non è collegata al server
- **WHEN** `10.100.8.10` risponde
- **THEN** non viene letto né modificato alcun MAC

### Requirement: Ricerca DNS inversa

In ogni ciclo il sistema SHALL eseguire una ricerca DNS inversa (PTR) per tutti gli indirizzi scansionati, anche per quelli che non hanno risposto. La ricerca usa il server DNS impostato, oppure quello di sistema se non ne è impostato uno.

#### Scenario: Nome trovato per un IP che non risponde

- **WHEN** `10.100.2.30` non risponde al ping ma ha un record PTR `stampante-02.sit.local`
- **THEN** il nome `stampante-02.sit.local` viene registrato per l'IP

#### Scenario: Server DNS impostato

- **GIVEN** il server DNS impostato è `10.100.1.10`
- **WHEN** parte un ciclo
- **THEN** le ricerche PTR vengono inviate a `10.100.1.10`

### Requirement: Registro dei cicli

Il sistema SHALL registrare ogni ciclo con data e ora di inizio e fine, esito (ok, errore, interrotto), numero di IP controllati e numero di IP che hanno risposto. Un ciclo rimasto senza fine dopo un arresto del servizio MUST essere segnato come interrotto al riavvio.

#### Scenario: Ciclo completato

- **WHEN** un ciclo controlla 1.000 IP e 312 rispondono
- **THEN** il registro contiene inizio, fine, esito "ok", 1.000 IP controllati e 312 attivi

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

### Requirement: Nessun ciclo sovrapposto

Il sistema MUST eseguire un solo ciclo alla volta. Se è l'ora di un ciclo pianificato mentre il precedente è ancora in corso, quel ciclo non parte.

#### Scenario: Ciclo lungo

- **GIVEN** un ciclo è ancora in corso quando scade l'intervallo
- **WHEN** arriva l'ora del ciclo successivo
- **THEN** non parte un secondo ciclo in parallelo

### Requirement: Scansione immediata

Il sistema SHALL accettare una richiesta di scansione immediata, che avvia subito un ciclo completo e non sposta la pianificazione. Se un ciclo è già in corso, la richiesta MUST essere respinta con un esito che lo indica.

#### Scenario: Richiesta con il servizio inattivo

- **GIVEN** nessun ciclo è in corso
- **WHEN** arriva una richiesta di scansione immediata
- **THEN** un ciclo parte entro pochi secondi

#### Scenario: Richiesta durante un ciclo

- **GIVEN** un ciclo è in corso
- **WHEN** arriva una richiesta di scansione immediata
- **THEN** la richiesta viene respinta con l'indicazione "ciclo già in corso" e non parte un secondo ciclo

### Requirement: Parametri della scansione modificabili

Il sistema SHALL leggere i parametri della scansione dalle impostazioni salvate nel database. Ogni parametro ha un valore predefinito e un intervallo ammesso:

- intervallo: 60 minuti (5–1.440);
- parallelismo: 64 (1–256);
- timeout: 1.000 ms (100–10.000);
- tentativi: 2 (1–5);
- server DNS: quello di sistema.

Un valore fuori intervallo MUST essere rifiutato.

#### Scenario: Primo avvio

- **WHEN** il servizio si avvia con un database nuovo
- **THEN** le impostazioni contengono i valori predefiniti

#### Scenario: Valore fuori intervallo

- **WHEN** si imposta un parallelismo di 1.000
- **THEN** il valore viene rifiutato e resta quello precedente

### Requirement: Sola lettura verso rete e servizi

Il sistema MUST limitarsi a inviare ping ICMP e query DNS e a leggere la cache ARP locale. Il sistema MUST NOT modificare la configurazione di rete, il DNS o il DHCP, né collegarsi al server DHCP.

#### Scenario: Ciclo completo

- **WHEN** viene eseguito un ciclo di scansione
- **THEN** l'unico traffico di rete generato sono echo request ICMP e query DNS, e non viene fatta alcuna modifica sulla rete, sul DNS o sul DHCP
