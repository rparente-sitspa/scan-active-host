# IP Monitor

Rileva quali indirizzi IP sono presenti sulla rete e da quanto tempo, per individuare le
prenotazioni DHCP e gli indirizzi statici che si possono recuperare.

Un unico servizio Windows scansiona periodicamente le reti configurate (ping ICMP, DNS inverso,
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

- **amministratore:** tutto, compresi stato, nome e nota degli IP, reti, scansioni, utenti e impostazioni;
- **lettore:** consulta la home, l'elenco e il dettaglio degli IP ed esporta il CSV.

Ogni utente sceglie quali reti vedere nella propria home, fino a 9.

Gli utenti si creano dalla pagina Utenti, con una password iniziale che l'utente cambia al primo
accesso. Non si cancellano: si disattivano.

## Pagine

| Pagina              | Indirizzo                  | Chi            | Cosa                                                                            |
| ------------------- | -------------------------- | -------------- | ------------------------------------------------------------------------------- |
| Home                | `/`                        | tutti          | un riquadro per rete con IP usati e liberi; il clic apre l'elenco IP della rete |
| Reti della home     | `/home/reti`               | tutti          | scelta delle reti da vedere nella home, al massimo 9                            |
| Elenco IP           | `/ip`                      | tutti          | filtri e ordinamento nell'indirizzo, da salvare nei preferiti                   |
| Esportazione        | `/ip/esporta`              | tutti          | la vista corrente dell'elenco in CSV per Excel                                  |
| Dettaglio IP        | `/ip/{id}`                 | tutti          | dati, calendario di presenza, nomi DNS, ultime risposte, stato, nome e nota     |
| Scansioni           | `/scansioni`               | amministratori | storico dei cicli e "Scansiona ora" su tutte le reti attive o su alcune         |
| Dettaglio scansione | `/scansioni/{id}`          | amministratori | reti del ciclo, esito e tempo di risposta di ogni IP                            |
| Eliminazione        | `/scansioni/{id}/elimina`  | amministratori | conferma ed eliminazione di un ciclo, con il ricalcolo dei dati degli IP        |
| Utenti              | `/utenti`                  | amministratori | creazione, ruolo, disattivazione, reimpostazione della password                 |
| Impostazioni        | `/impostazioni`            | amministratori | reti con attivazione e disattivazione, e valori predefiniti                     |
| Nuova rete          | `/impostazioni/reti/nuova` | amministratori | nome, CIDR, descrizione e parametri propri                                      |
| Modifica rete       | `/impostazioni/reti/{id}`  | amministratori | nome, CIDR, descrizione e parametri propri                                      |
| Cambio password     | `/password`                | tutti          |                                                                                 |
| Stato               | `/health`                  | senza login    | risponde se il servizio è attivo                                                |

I parametri della scansione sono sette: intervallo, ping contemporanei, timeout, tentativi, server
DNS, giorni di conservazione dei campioni e finestra delle metriche. In Impostazioni si fissano i
valori predefiniti; ogni rete può averne di propri, e un campo vuoto usa il predefinito anche quando
cambia. Le reti si scansionano una alla volta, ognuna quando arriva il suo intervallo; una rete
nuova entro un minuto.

Dal dettaglio di un IP l'amministratore può dargli un **nome** suo, che resta solo nel database di
IP Monitor: il DNS non viene toccato. Il nome impostato prevale sul nome DNS in elenco, filtri e
ordinamento; la ricerca trova entrambi, il dettaglio mostra il nome DNS tra parentesi e il CSV ha
anche la colonna "Nome DNS". Svuotato il campo, torna il nome DNS.

Un IP è **usato** se ha risposto negli ultimi 180 giorni, oppure se il suo stato è "In uso"; lo
stato "Liberato" lo conta sempre tra i liberi.

Eliminare una scansione toglie il ciclo, i suoi risultati e la sua parte di presenza giornaliera, e
ricalcola primo e ultimo collegamento degli IP che avevano risposto. Non si può annullare: serve la
copia del database. Non si possono eliminare un ciclo in corso né i cicli più vecchi del periodo di
conservazione dei campioni: con più reti vale la conservazione più breve tra le reti del ciclo.

Date e orari sono nel fuso del server. Il sito non usa JavaScript.

## Test

    npm test          # dotnet test
    npm run lint      # dotnet format e Prettier
    npm run spec      # validazione delle specifiche OpenSpec
