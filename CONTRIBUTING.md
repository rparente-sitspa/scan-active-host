# Come contribuire

## Preparazione

Servono il [.NET SDK 10](https://dotnet.microsoft.com/download/dotnet/10.0) (versione in `global.json`)
e Node (versione in `.nvmrc`), che serve solo per gli strumenti di sviluppo.

    nvm use
    npm install       # installa anche gli hook di Git
    dotnet restore
    dotnet tool restore   # dotnet-ef, per le migrazioni del database

In VS Code installa le estensioni consigliate (C# Dev Kit compreso).

## Flusso di lavoro

1. Ogni modifica parte da una issue.
2. Crea un branch breve da `main`: `feat/descrizione` o `fix/descrizione`.
3. Per funzionalità e modifiche non banali, descrivi prima il cambiamento con OpenSpec (vedi sotto).
4. Apri una pull request verso `main` e chiedi una review.
5. Il merge avviene solo con CI verde e almeno un'approvazione (squash merge).

## Specifiche con OpenSpec

Il comportamento atteso del progetto è descritto in `openspec/specs/`. Ogni modifica non banale
passa da un change in `openspec/changes/<nome>/` (proposta, design, specifiche, task), che viene
rivisto nella stessa PR del codice.

    /opsx:propose "<idea>"   # crea il change (in Claude Code)
    /opsx:apply              # implementa i task
    /opsx:archive            # aggiorna openspec/specs/ e archivia il change

La CLI è una dipendenza di sviluppo: `npx openspec list` mostra i change aperti e
`npm run spec` valida change e specifiche in modalità strict, come fa la CI.
Le regole per gli artefatti sono in `openspec/config.yaml`.

## Messaggi di commit e titoli delle PR

Seguiamo [Conventional Commits](https://www.conventionalcommits.org/it/).
Con lo squash merge, il titolo della PR diventa il commit su `main` e decide la versione:

| Tipo                              | Esempio                            | Effetto sulla versione |
| --------------------------------- | ---------------------------------- | ---------------------- |
| `fix:`                            | `fix: corregge il timeout`         | patch (1.0.0 → 1.0.1)  |
| `feat:`                           | `feat: aggiunge la scansione ICMP` | minor (1.0.0 → 1.1.0)  |
| `feat!:` o `BREAKING CHANGE:`     | `feat!: nuovo formato dell'output` | major (1.0.0 → 2.0.0)  |
| `docs:`, `chore:`, `ci:`, `test:` | `docs: aggiorna il README`         | nessuna release        |

## Prima di aprire una PR

    npm run lint
    npm test
    npm run spec
