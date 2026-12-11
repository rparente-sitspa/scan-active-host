# stato-ip Specification

## Purpose

Definisce lo stato manuale di ogni IP, con cui l'amministratore registra la decisione presa: da verificare, in uso, da eliminare o liberato. Ogni stato ha una nota libera e porta con sé chi l'ha modificato e quando. L'amministratore può anche dare all'IP un nome proprio, che prevale sul nome DNS.

## Requirements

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

Dal dettaglio dell'IP l'amministratore SHALL poter cambiare lo stato e scrivere una nota libera di al massimo 1.000 caratteri. A ogni salvataggio che cambia stato, nome impostato o nota il sistema MUST registrare il nome dell'utente e la data e ora della modifica, e mostrarli insieme allo stato.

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

### Requirement: Nome impostato a mano

Dal dettaglio l'amministratore SHALL poter dare all'IP un nome di al massimo 255 caratteri, salvato solo in IP Monitor e mai nel DNS. Il nome impostato MUST prevalere sul nome DNS in elenco, dettaglio e CSV, anche quando il DNS cambia. Svuotato il campo, l'IP MUST tornare a mostrare il nome DNS corrente.

#### Scenario: Nome impostato

- **GIVEN** l'IP 10.100.2.15 ha il nome DNS "pc-015.sit.local"
- **WHEN** l'amministratore imposta il nome "PC Rossi contabilità" e salva
- **THEN** l'elenco mostra "PC Rossi contabilità" e il DNS non viene modificato

#### Scenario: Ritorno al nome DNS

- **GIVEN** l'IP ha il nome impostato "PC Rossi contabilità" e il nome DNS "pc-015.sit.local"
- **WHEN** l'amministratore svuota il nome e salva
- **THEN** l'elenco mostra di nuovo "pc-015.sit.local"

#### Scenario: Nome DNS cambiato

- **GIVEN** l'IP ha il nome impostato "PC Rossi contabilità"
- **WHEN** una scansione trova il nuovo nome DNS "pc-115.sit.local"
- **THEN** l'elenco continua a mostrare "PC Rossi contabilità" e lo storico dei nomi DNS registra "pc-115.sit.local"

#### Scenario: Nome troppo lungo

- **WHEN** l'amministratore salva un nome di 256 caratteri
- **THEN** il salvataggio viene rifiutato con un messaggio e nome, stato e nota restano quelli di prima

### Requirement: Stato in sola lettura per i lettori

Un lettore SHALL vedere stato, nome impostato, nota, autore e data della modifica, ma MUST NOT poterli cambiare.

#### Scenario: Lettore sul dettaglio

- **GIVEN** un utente con ruolo lettore
- **WHEN** apre il dettaglio di un IP
- **THEN** vede stato, nome e nota senza i comandi per modificarli
- **AND** se invia comunque una modifica riceve un accesso negato e nulla cambia

### Requirement: Nota mostrata come testo

La nota e il nome impostato MUST essere sempre mostrati come testo semplice: eventuali tag HTML o script scritti in essi non SHALL essere interpretati dal browser.

#### Scenario: Nota con un tag

- **GIVEN** la nota "<script>alert(1)</script>"
- **WHEN** un utente apre il dettaglio dell'IP
- **THEN** vede il testo della nota così com'è e nessuno script viene eseguito
