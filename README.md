# IP Monitor

Rileva quali indirizzi IP sono presenti sulla rete e da quanto tempo, per individuare le
prenotazioni DHCP e gli indirizzi statici che si possono recuperare.

Un unico servizio Windows fa la scansione oraria delle reti configurate (ping ICMP, DNS inverso,
cache ARP del server) e salva i risultati in un database SQLite. Lo stesso servizio pubblica un
sito web, con login, per consultare i dati, registrare le decisioni su ogni IP e gestire reti,
utenti e impostazioni. Il servizio legge soltanto: non modifica mai rete, DNS o DHCP.

Stato attuale: raccolta dei dati e interfaccia web. Lo script di installazione come servizio
Windows arriva con la prossima versione (vedi `openspec/changes/`).

## Requisiti

- [.NET SDK 10](https://dotnet.microsoft.com/download/dotnet/10.0) — la versione esatta è in `global.json`
- Node (versione in `.nvmrc`) per gli strumenti di sviluppo: hook di Git, Prettier, OpenSpec

## Avvio in sviluppo

    nvm use
    npm install
    dotnet run --project src/IpMonitor.Service

Il database viene creato in `src/IpMonitor.Service/data/ipmonitor.db` (percorso in `appsettings.json`,
relativo alla cartella dell'applicazione). Al primo avvio in sviluppo viene creata la rete di prova
`127.0.0.0/30`, definita in `src/IpMonitor.Service/appsettings.Development.json`; il primo ciclo parte
dopo circa 10 secondi.

Il sito è su http://localhost:5080. Ascolta solo sul computer locale: fino al change di
installazione non va esposto in rete.

## Primo accesso

Al primo avvio, se non esiste nessun utente, il servizio crea l'amministratore `admin` con una
password casuale di 16 caratteri. La password si trova in due posti:

- nel log di avvio, come avviso: `Creato l'utente admin: ... Password iniziale: ...`;
- nel file `admin-password-iniziale.txt`, nella cartella del database (`src/IpMonitor.Service/data/`
  in sviluppo).

Accedi su http://localhost:5080/accesso con `admin` e quella password. Il sito chiede subito di
sceglierne una nuova, di almeno 10 caratteri; il file con la password iniziale viene cancellato.

La sessione dura 8 ore dall'ultima attività. Dopo 5 password sbagliate di fila l'utente è bloccato
per 15 minuti.

## Ruoli

- **amministratore:** tutto, compresi stato e nota degli IP, reti, scansioni, utenti e impostazioni;
- **lettore:** consulta riepilogo, elenco e dettaglio degli IP ed esporta il CSV.

Gli utenti si creano dalla pagina Utenti, con una password iniziale che l'utente cambia al primo
accesso. Non si cancellano: si disattivano.

## Pagine

| Pagina          | Indirizzo       | Chi            | Cosa                                                                |
| --------------- | --------------- | -------------- | ------------------------------------------------------------------- |
| Riepilogo       | `/`             | tutti          | conteggi per rete, con link all'elenco filtrato, e ultima scansione |
| Elenco IP       | `/ip`           | tutti          | filtri e ordinamento nell'indirizzo, da salvare nei preferiti       |
| Esportazione    | `/ip/esporta`   | tutti          | la vista corrente dell'elenco in CSV per Excel                      |
| Dettaglio       | `/ip/{id}`      | tutti          | dati, calendario di presenza, nomi DNS, ultime risposte, stato      |
| Reti            | `/reti`         | amministratori | aggiunta, modifica, disattivazione                                  |
| Scansioni       | `/scansioni`    | amministratori | storico dei cicli e "Scansiona ora"                                 |
| Utenti          | `/utenti`       | amministratori | creazione, ruolo, disattivazione, reimpostazione della password     |
| Impostazioni    | `/impostazioni` | amministratori | intervallo, ping, DNS, conservazione, finestra delle metriche       |
| Cambio password | `/password`     | tutti          |                                                                     |
| Stato           | `/health`       | senza login    | risponde se il servizio è attivo                                    |

Date e orari sono nel fuso del server. Il sito non usa JavaScript.

## Test

    npm test          # dotnet test
    npm run lint      # dotnet format e Prettier
    npm run spec      # validazione delle specifiche OpenSpec
