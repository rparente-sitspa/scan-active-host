# elenco-ip Specification

## Purpose

Definisce l'elenco degli IP, la pagina che sostituisce il foglio Excel: una riga per IP con presenza, nome e stato, filtri combinabili da salvare nei preferiti, ordinamento ed esportazione CSV della vista filtrata.

## Requirements

### Requirement: Colonne dell'elenco

L'elenco SHALL mostrare una riga per ogni IP raccolto, anche di reti disattivate, con: indirizzo, rete, nome, MAC, ultimo collegamento, giorni fa, giorni di presenza su giorni scansionati, tasso di risposta e stato manuale. I valori mancanti MUST comparire come "mai visto" o "n.d.", mai come zero. Il nome è quello impostato a mano, se c'è, altrimenti il nome DNS corrente; filtri e ordinamento per nome usano questo nome.

#### Scenario: IP attivo

- **GIVEN** l'IP 10.100.2.15 della rete "Uffici", nome "pc-015.sit.local", MAC 00-11-22-33-44-55, visto ieri alle 17:30, presente 18 giorni su 30, tasso 41%, stato "In uso"
- **WHEN** si apre l'elenco
- **THEN** la sua riga mostra esattamente questi valori, con "1" nei giorni fa

#### Scenario: IP mai visto

- **GIVEN** un IP che non ha mai risposto
- **WHEN** si apre l'elenco
- **THEN** l'ultimo collegamento è "mai visto", i giorni fa sono vuoti e il tasso di risposta è "n.d." se l'IP non è mai stato scansionato nella finestra

#### Scenario: Link al dettaglio

- **WHEN** l'utente clicca su un indirizzo
- **THEN** si apre il dettaglio di quell'IP

### Requirement: Filtro per rete

L'elenco SHALL permettere di filtrare per una o più reti: sono mostrati gli IP che appartengono ad almeno una delle reti scelte.

#### Scenario: Due reti

- **WHEN** l'utente sceglie le reti "Uffici" e "Produzione"
- **THEN** l'elenco mostra solo gli IP di queste due reti

### Requirement: Filtro per ultimo collegamento

L'elenco SHALL permettere di filtrare gli IP visti negli ultimi N giorni, quelli non visti da più di N giorni oppure quelli mai visti. I giorni MUST essere contati come i "giorni fa" dell'elenco. Gli IP mai visti MUST comparire solo con il filtro "mai visto".

#### Scenario: Non visti da più di 90 giorni

- **GIVEN** IP visti 10, 90 e 120 giorni fa e un IP mai visto
- **WHEN** l'utente filtra gli IP non visti da più di 90 giorni
- **THEN** l'elenco mostra solo l'IP visto 120 giorni fa

#### Scenario: Visti negli ultimi 7 giorni

- **GIVEN** IP visti 0, 7 e 8 giorni fa
- **WHEN** l'utente filtra gli IP visti negli ultimi 7 giorni
- **THEN** l'elenco mostra gli IP visti 0 e 7 giorni fa

### Requirement: Filtro per giorni di presenza

L'elenco SHALL permettere di mostrare solo gli IP con giorni di presenza inferiori a N nella finestra delle metriche della rete dell'IP, 30 giorni per impostazione predefinita.

#### Scenario: Presenza bassa

- **GIVEN** IP presenti 0, 2 e 20 giorni sugli ultimi 30
- **WHEN** l'utente filtra gli IP con meno di 3 giorni di presenza
- **THEN** l'elenco mostra gli IP presenti 0 e 2 giorni

### Requirement: Ricerca libera

L'elenco SHALL permettere una ricerca di testo che trova gli IP il cui indirizzo, nome impostato a mano, nome DNS corrente o MAC contiene il testo, senza distinguere maiuscole e minuscole. Nel MAC la ricerca MUST ignorare i separatori, così "001122" e "00:11:22" trovano lo stesso MAC.

#### Scenario: Parte del nome

- **WHEN** l'utente cerca "STAMP"
- **THEN** l'elenco mostra gli IP con un nome come "stampante-2p.sit.local"

#### Scenario: Nome DNS nascosto dal nome impostato

- **GIVEN** l'IP ha il nome impostato "PC Rossi" e il nome DNS "pc-015.sit.local"
- **WHEN** l'utente cerca "pc-015"
- **THEN** l'IP compare nell'elenco con il nome "PC Rossi"

#### Scenario: MAC con separatori diversi

- **GIVEN** un IP con MAC 00-11-22-33-44-55
- **WHEN** l'utente cerca "00:11:22"
- **THEN** l'IP compare nell'elenco

### Requirement: Filtri sui nomi DNS

L'elenco SHALL permettere di mostrare solo gli IP senza nome, oppure solo gli IP il cui nome compare su più di un IP, dove il nome è quello mostrato nell'elenco. Il confronto tra nomi MUST ignorare maiuscole e minuscole.

#### Scenario: Nome duplicato

- **GIVEN** "pc-vecchio.sit.local" è il nome corrente di 10.100.2.20 e di 10.100.3.40
- **WHEN** l'utente filtra i nomi presenti su più IP
- **THEN** l'elenco mostra entrambi gli IP

#### Scenario: Senza nome

- **WHEN** l'utente filtra gli IP senza nome
- **THEN** l'elenco mostra solo gli IP senza nome DNS corrente e senza nome impostato a mano

### Requirement: Filtro per stato manuale

L'elenco SHALL permettere di filtrare per uno o più stati manuali, compreso "nessuno stato" per gli IP mai valutati.

#### Scenario: IP da eliminare

- **WHEN** l'utente filtra lo stato "Da eliminare"
- **THEN** l'elenco mostra solo gli IP con quello stato

### Requirement: Filtri combinati nell'indirizzo

I filtri MUST potersi combinare: una riga compare solo se soddisfa tutti i filtri attivi. Filtri e ordinamento SHALL essere salvati nell'indirizzo della pagina, così che aprire lo stesso indirizzo, anche da un preferito, mostri la stessa vista. L'elenco SHALL indicare quante righe mostra.

#### Scenario: Preferito

- **GIVEN** l'utente ha filtrato la rete "Uffici" e gli IP non visti da più di 30 giorni, ordinati per giorni fa
- **WHEN** salva l'indirizzo nei preferiti e lo riapre il giorno dopo
- **THEN** vede la stessa vista, con i dati aggiornati

#### Scenario: Valore non valido nell'indirizzo

- **WHEN** l'indirizzo contiene un filtro con un valore non valido, ad esempio giorni negativi
- **THEN** quel filtro viene ignorato e la pagina si apre senza errori

### Requirement: Ordinamento

L'elenco SHALL potersi ordinare, in modo crescente o decrescente, per ciascuna colonna. Gli indirizzi MUST essere ordinati come numeri e non come testo. L'ordinamento predefinito è per indirizzo crescente.

#### Scenario: Indirizzi in ordine numerico

- **WHEN** l'elenco è ordinato per indirizzo crescente
- **THEN** 10.100.2.9 viene prima di 10.100.2.10

#### Scenario: IP mai visti nell'ordinamento per giorni fa

- **WHEN** l'utente ordina per giorni fa in modo decrescente
- **THEN** gli IP mai visti compaiono per primi

### Requirement: Esportazione CSV

L'elenco SHALL esportare in CSV esattamente le righe, le colonne e l'ordine della vista corrente, più la colonna "Nome DNS". Il file MUST aprirsi correttamente in Excel in italiano: UTF-8 con BOM, separatore punto e virgola, date come nelle pagine. La colonna "Nome DNS", subito dopo il nome, MUST contenere il nome DNS corrente. Un valore che inizia con `=`, `+`, `-` o `@` MUST essere preceduto da un apostrofo.

#### Scenario: Vista filtrata

- **GIVEN** l'elenco filtrato mostra 37 righe
- **WHEN** l'utente esporta in CSV
- **THEN** il file contiene l'intestazione e 37 righe, con le stesse colonne più "Nome DNS" e lo stesso ordine

#### Scenario: Nome DNS che sembra una formula

- **GIVEN** un IP con nome DNS "=cmd.sit.local"
- **WHEN** l'utente esporta in CSV
- **THEN** la cella contiene "'=cmd.sit.local" ed Excel non la interpreta come formula

### Requirement: Tempo di risposta

Con 1.000 IP e 180 giorni di storico, l'elenco con qualsiasi combinazione di filtri e la relativa esportazione MUST rispondere in meno di 2 secondi sul server.

#### Scenario: Elenco completo

- **GIVEN** 1.000 IP con 180 giorni di presenza giornaliera
- **WHEN** l'utente apre l'elenco senza filtri
- **THEN** la pagina arriva in meno di 2 secondi
