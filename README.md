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

Il database viene creato in `data/ipmonitor.db`. In sviluppo le reti da scansionare si leggono da
`src/IpMonitor.Service/appsettings.Development.json`. Il servizio risponde su
http://localhost:5080/health.

## Test

    npm test          # dotnet test
    npm run lint      # dotnet format e Prettier
    npm run spec      # validazione delle specifiche OpenSpec
