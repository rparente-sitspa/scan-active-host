# ScanActiveHost

Individua gli host attivi in una sottorete IPv4 tentando una connessione TCP su una porta.
Un host è considerato attivo se accetta o rifiuta la connessione (in entrambi i casi ha risposto).

## Avvio

    nvm use
    npm install
    npm start -- 192.168.1.0/24 --port 443 --timeout 500

Opzioni: `--port` (predefinita 80), `--timeout` in ms (1000), `--concurrency` (64).
Le reti più grandi di una /16 vengono rifiutate.

Usa lo strumento solo su reti che amministri o per cui hai l'autorizzazione.

## Test

    npm test
