# Istruzioni per gli agenti

- Leggi CONTRIBUTING.md: valgono le stesse regole delle persone.
- Node è fissato in `.nvmrc`; usa npm (niente yarn/pnpm). Non aggiungere dipendenze senza chiederlo.
- Codice in `src/` come ES module; logica in funzioni pure testabili, I/O di rete in `src/scan.js`.
- Test con il runner integrato (`node --test`), in `test/*.test.js`. Ogni modifica ha il suo test.
- Prima di un commit: `npm run lint`, `npm test` e `npm run spec`. Messaggi in formato Conventional Commits.
- Non saltare gli hook (`--no-verify`) e non fare push su `main`: tutto passa da una PR.

## OpenSpec

- Le modifiche non banali partono da una proposta: `/opsx:propose "<idea>"` crea
  `openspec/changes/<nome>/` con proposal, design, specs e tasks.
- `/opsx:apply` implementa i task, `/opsx:archive` aggiorna `openspec/specs/` e archivia il change.
- Le specifiche in `openspec/specs/` descrivono il comportamento attuale: tienile allineate al codice.
- Le regole per gli artefatti sono in `openspec/config.yaml`.
