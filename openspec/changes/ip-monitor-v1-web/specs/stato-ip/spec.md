# Spec Delta

## Purpose

Definisce lo stato manuale di ogni IP, con cui l'amministratore registra la decisione presa: da verificare, in uso, da eliminare o liberato. Ogni stato ha una nota libera e porta con sé chi l'ha modificato e quando.

## ADDED Requirements

### Requirement: Valori dello stato

Ogni IP SHALL avere uno stato manuale tra: nessuno stato, Da verificare, In uso, Da eliminare, Liberato. Un IP mai valutato MUST risultare con nessuno stato. Lo stato SHALL restare legato all'IP anche se la rete viene disattivata o se l'IP passa a un'altra rete.

#### Scenario: IP nuovo

- **GIVEN** un IP appena creato da una scansione
- **WHEN** l'utente apre il suo dettaglio
- **THEN** lo stato è "nessuno stato" e la nota è vuota

#### Scenario: Rete disattivata

- **GIVEN** un IP con stato "Liberato"
- **WHEN** la sua rete viene disattivata
- **THEN** l'IP resta con stato "Liberato"

### Requirement: Modifica dello stato e della nota

Dal dettaglio dell'IP l'amministratore SHALL poter cambiare lo stato e scrivere una nota libera di al massimo 1.000 caratteri. A ogni salvataggio che cambia stato o nota il sistema MUST registrare il nome dell'utente e la data e ora della modifica, e mostrarli insieme allo stato.

#### Scenario: Nuovo stato

- **GIVEN** l'amministratore "mrossi"
- **WHEN** imposta lo stato "Da eliminare" con la nota "PC dismesso a novembre"
- **THEN** il dettaglio mostra stato, nota e "modificato da mrossi" con data e ora

#### Scenario: Salvataggio senza modifiche

- **GIVEN** un IP con stato e nota già impostati da "lbianchi"
- **WHEN** l'amministratore "mrossi" salva senza cambiare nulla
- **THEN** autore e data restano quelli di "lbianchi"

#### Scenario: Nota troppo lunga

- **WHEN** l'amministratore salva una nota di 1.001 caratteri
- **THEN** il salvataggio viene rifiutato con un messaggio e lo stato resta quello di prima

### Requirement: Stato in sola lettura per i lettori

Un lettore SHALL vedere stato, nota, autore e data della modifica, ma MUST NOT poterli cambiare.

#### Scenario: Lettore sul dettaglio

- **GIVEN** un utente con ruolo lettore
- **WHEN** apre il dettaglio di un IP
- **THEN** vede stato e nota senza i comandi per modificarli
- **AND** se invia comunque una modifica riceve un accesso negato e nulla cambia

### Requirement: Nota mostrata come testo

La nota MUST essere sempre mostrata come testo semplice: eventuali tag HTML o script scritti nella nota non SHALL essere interpretati dal browser.

#### Scenario: Nota con un tag

- **GIVEN** la nota "<script>alert(1)</script>"
- **WHEN** un utente apre il dettaglio dell'IP
- **THEN** vede il testo della nota così com'è e nessuno script viene eseguito
