# IP Monitor

Rileva quali indirizzi IP sono presenti sulla rete e da quanto tempo, per individuare le
prenotazioni DHCP e gli indirizzi statici che si possono recuperare.

Un unico servizio Windows fa la scansione oraria delle reti configurate (ping ICMP, DNS inverso,
cache ARP del server) e salva i risultati in un database SQLite. Il servizio legge soltanto:
non modifica mai rete, DNS o DHCP.

Stato attuale: raccolta dei dati. Interfaccia web e script di installazione arrivano nelle
prossime versioni (vedi `openspec/changes/`).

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
dopo circa 10 secondi. Il servizio ascolta solo su http://localhost:5080 (`/health`): finché non c'è
il login, non va esposto in rete.

## Test

    npm test          # dotnet test
    npm run lint      # dotnet format e Prettier
    npm run spec      # validazione delle specifiche OpenSpec
