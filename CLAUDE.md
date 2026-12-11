# Istruzioni per gli agenti

- Leggi CONTRIBUTING.md: valgono le stesse regole delle persone.
- Applicazione .NET 10 (SDK fissato in `global.json`). npm serve solo per gli strumenti di sviluppo.
- Versioni dei pacchetti NuGet solo in `Directory.Packages.props`. Non aggiungere dipendenze senza chiederlo.
- Struttura:
  - `src/IpMonitor.Core`: dominio, EF Core (SQLite), ciclo di scansione, sonde di rete dietro interfacce;
  - `src/IpMonitor.Service`: host ASP.NET Core che gira come servizio Windows;
  - `tests/IpMonitor.Core.Tests`: xUnit v3. Il tempo si controlla con `FakeTimeProvider`, la rete con sonde finte.
- Ogni modifica ha il suo test. Scrivi prima il test.
- Orari sempre in UTC; il giorno della presenza usa il fuso del server.
- Il servizio legge soltanto: mai scrivere su rete, DNS o DHCP.
- Schema del database: modifica le entità e crea una migrazione con
  `dotnet tool restore`, poi `dotnet ef migrations add <Nome> --project src/IpMonitor.Core --output-dir Data/Migrations`.
- Prima di un commit: `npm run lint`, `npm test` e `npm run spec`. Messaggi in formato Conventional Commits.
- Non saltare gli hook (`--no-verify`) e non fare push su `main`: tutto passa da una PR.

## OpenSpec

- Le modifiche non banali partono da una proposta: `/opsx:propose "<idea>"` crea
  `openspec/changes/<nome>/` con proposal, design, specs e tasks.
- `/opsx:apply` implementa i task, `/opsx:archive` aggiorna `openspec/specs/` e archivia il change.
- Le specifiche in `openspec/specs/` descrivono il comportamento attuale: tienile allineate al codice.
- Le regole per gli artefatti sono in `openspec/config.yaml`.
