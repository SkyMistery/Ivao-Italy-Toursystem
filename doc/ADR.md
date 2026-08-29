# Registro delle decisioni (ADR)

> IVAO Italy Tour System · aggiornato al 28 agosto 2026
> Una scheda per decisione: **perché** si è scelto così, e **cosa la
> rimetterebbe in discussione**. Il progetto tecnico sta in
> [`ARCHITETTURA.md`](./ARCHITETTURA.md); qui c'è solo il ragionamento, perché
> quello è ciò che si dimentica.
>
> Le decisioni nascono da diciannove revisioni del documento di architettura,
> da una revisione critica indipendente ([`REVISIONE.md`](./REVISIONE.md)) e da
> sei verifiche sul campo ([`VERIFICHE.md`](./VERIFICHE.md)). Dove una verifica
> ha smentito una scelta, la scheda lo dice.

## Indice

| # | Decisione | Stato |
|---|---|---|
| 001 | Sistema divisionale, non sostituto di HQ | accettata |
| 002 | Distribuzione per fork, niente multi-tenancy | accettata |
| 003 | .NET 10 + MariaDB sul Plesk della divisione | accettata, verificata |
| 004 | Si resta su Blazor | accettata, rovescia la 1.0 |
| 005 | Di Atmosphere si usano solo i token | accettata |
| 006 | Ruoli derivati dalle cariche IVAO | accettata |
| 007 | Nessuna deroga individuale | accettata |
| 008 | Reason code obbligatori **più** nota libera | accettata |
| 009 | Al pilota si dice *cosa*, mai *quanto* | accettata |
| 010 | Le soglie suggeriscono, non decidono | accettata |
| 011 | Tre livelli di validazione (A, B, C) | accettata |
| 012 | Il livello A si riscrive in C# | accettata, forzata da E3 |
| 013 | Il PIREP è un modulo strutturato | accettata |
| 014 | Le esenzioni hanno un perimetro dichiarato | accettata |
| 015 | Il ruleset è versionato, il PIREP congela la versione | accettata |
| 016 | Lo schema è un file SQL eseguibile | accettata, forzata da E5 |
| 017 | La sessione del tracker si occupa e si rilascia | accettata |
| 018 | Online Day automatico, ma con l'ultima parola all'uomo | accettata |
| 019 | Il territorio si ricava dalle shape dei settori ATC | accettata |
| 020 | Gli award si propongono, non si assegnano | accettata, imposta da IVAO |
| 021 | Si riparte dai tour, si migrano i punti | accettata |
| 022 | L'identità di una sessione ATC è l'id del whazzup | accettata 27/08/2026 |
| 023 | Limiti giornalieri misti, con avviso preventivo | accettata |
| 024 | Le regole di leg congelano le coordinate all'authoring | accettata |
| 025 | Le performance degli aeromobili sono una tabella nostra | accettata, obbligata |
| 026 | L'XLSX è il formato di scambio per l'authoring | accettata |
| 027 | I numeri del regolamento sono parametri, non costanti | accettata 27/08/2026 |
| 028 | In F1 si importa, la griglia non si costruisce | accettata 28/08/2026 |
| 029 | L'archivio ATC diventa un servizio di `atc.it.ivao.aero` | accettata 28/08/2026, rivista in giornata |
| 030 | Il costo di esercizio è ~150 ore l'anno, e va su un ruolo | accettata 28/08/2026 |
| 031 | I dati mancanti si estraggono dal pannello HQ | accettata 28/08/2026 |
| 032 | Un subtour è un tour con un padre | accettata 28/08/2026, provata su MariaDB |
| 033 | **Chi ha una parte in gioco non decide** — PIREP e tour | accettata 28/08/2026; PIREP imposto dal DB, tour dall'applicazione |
| 034 | Il ricorso passa dalla mail, la revisione resta nel sistema | accettata 28/08/2026 |
| 035 | La macchina propone; rigetta solo dove la regola è meccanica | accettata 28/08/2026 |
| 036 | La stagione di rodaggio misura lo scarto macchina-umano | accettata 28/08/2026 |
| 037 | I piloti possono segnalare un problema su una leg | accettata 28/08/2026 |
| 038 | Si conserva il periodo corrente e il precedente | accettata 28/08/2026 |
| 039 | I tour possono attraversare due stagioni | accettata 28/08/2026 |
| 040 | Discord: solo in uscita, e a sito finito | accettata 28/08/2026 |
| 041 | Ritenzione per tour; il fascicolo non si pota | accettata 28/08/2026, estende la 038 |
| 042 | Una leg può essere volata in più tratte (diversion) | accettata 28/08/2026, provata su MariaDB |
| 043 | Pilot Life: pool di leg e rotazioni generate | **accettata e rinviata a F8**; il pool si autoriza già |
| 044 | I regolamenti pubblicati sono oggetti, non pagine | accettata 28/08/2026, provata su MariaDB |
| 045 | Lo stack EF resta su EF Core 9 finché Pomelo non sale | accettata 28/08/2026 · **scade con**: Pomelo su EF Core 10 |
| 046 | Il nonce OIDC si spegne, PKCE resta | accettata 28/08/2026, imposta dall'issuer |
| 047 | L'audit registra i cambiamenti, non gli accessi | accettata 28/08/2026 |
| 048 | Il primo amministratore arriva dalla configurazione | accettata 28/08/2026 · **scade con**: la schermata di gestione dei ruoli |
| 049 | IVAO è la fonte degli aeroporti, OurAirports il paracadute | accettata 28/08/2026, rovescia §8; rettificata in giornata |
| 050 | Il modello XLSX parla la lingua dello schema | accettata 28/08/2026 |
| 051 | L'importazione ha due modalità, e non cancella mai da sola | accettata 28/08/2026, completa la 028 |
| ~~052~~ | Chi scrive un tour non lo approva → **unita alla 033**, stesso principio | ritirata 28/08/2026 |
| 053 | «Da correggere» è un rifiuto dei **dati**, non del volo | accettata 29/08/2026, chiude B1 · **scade con**: una stagione sotto l'1% |

---

## ADR-001 — Sistema divisionale, non sostituto di HQ

**Contesto.** Rifare la validazione dei tour poteva significare due cose molto
diverse: proporre un sistema a IVAO HQ, oppure costruirne uno per la divisione.

**Decisione.** Si costruisce lo strumento **della divisione** per i **tour
divisionali**. `tours.th.ivao.aero` resta il sistema dei tour HQ.

**Perché.** I tour divisionali sono gestiti separatamente: è la struttura
organizzativa di IVAO, ed è stato verificato, non assunto. Questo rende il
progetto realizzabile senza dipendere dal Tours Department centrale — cioè
senza dipendere da una decisione che non possiamo prendere noi.

**Conseguenze.** Finché i due sistemi coesistono serve una sola direzione di
verità per i tour divisionali: questo. Gli award continuano a passare da IVAO.

**Si rimette in discussione se** HQ decidesse di rifare il proprio sistema e di
coinvolgere le divisioni.

## ADR-002 — Distribuzione per fork, niente multi-tenancy

**Contesto.** Un'altra divisione potrebbe volere lo stesso strumento. Le strade
erano due: un'istanza condivisa multi-divisione, oppure un fork per ciascuno.

**Decisione.** Ogni divisione **forka il repository** e installa la propria
istanza sulla propria VM, al proprio dominio. Tutto ciò che è divisionale è
configurazione, non codice.

**Perché.** Con un'istanza sola, ogni query dimenticata senza `WHERE
division_id` è una fuga di dati fra divisioni. Con il fork quel bug **non
esiste**, perché non esiste la colonna da dimenticare.

**Conseguenze.** Nessun aggiornamento centralizzato: chi forka si tiene il
proprio. È un costo certo pagato contro una domanda che nessuno ha ancora
espresso — la revisione lo ha contestato, e la risposta è che il costo è basso
*solo* se la configurabilità si costruisce da subito.

**Si rimette in discussione se** più divisioni chiedessero lo strumento e
volessero un aggiornamento gestito da qualcun altro.

## ADR-003 — .NET 10 + MariaDB sul Plesk della divisione

**Contesto.** L'hosting è un Plesk Linux dell'infrastruttura IVAO.

**Decisione.** ASP.NET Core su **.NET 10**, dati su **MariaDB 11.4**.

**Perché.** Verificati entrambi sul Plesk vero, non dedotti: .NET 10 ci gira già
per un altro sito della divisione. MariaDB 11.4 dà `SKIP LOCKED` (la coda di
validazione), le colonne generate (le unicità parziali) e `json_valid`.

**Conseguenze.** Ripiego pronto su .NET 8 o su un deploy self-contained.

**Si rimette in discussione se** l'infrastruttura cambiasse gestione.

## ADR-004 — Si resta su Blazor

**Contesto.** La revisione 1.0 raccomandava una SPA separata, per allinearsi
allo stack front-end di IVAO.

**Decisione.** **Blazor**, rovesciando quella raccomandazione.

**Perché.** `atc.it.ivao.aero` gira già così sullo stesso Plesk: la
compatibilità col proxy non è un'ipotesi da verificare, è un fatto osservato. E
una persona sola che mantiene due stack ne mantiene male almeno uno.

**Conseguenze.** ~~Il rischio si sposta tutto sulla **griglia** dell'editor
leg.~~ **Aggiornato il 28/08/2026 da ADR-028**: la griglia non si costruisce, e
con essa sparisce il rischio maggiore che questa decisione portava con sé. Il
banco di prova diventa il **form di modifica della singola leg** — meno
esigente, ma una schermata che serve comunque, invece di una da quattro
settimane costruita in parte *per sapere* se la scelta reggeva.

**Si rimette in discussione se** i form e le schermate di coda non reggessero la
prova di F1.

## ADR-005 — Di Atmosphere si usano solo i token

**Contesto.** Atmosphere è il design system ufficiale di IVAO, in licenza
LGPL-3.0, pensato per un altro stack front-end.

**Decisione.** Si usano i **token di marca**; i componenti sono nostri,
costruiti sopra quei token.

**Perché.** I token sono l'ottanta per cento dell'identità visiva e non
vincolano lo stack. Adottare i componenti vincolerebbe.

**Conseguenze.** Coerenza a livello di colore e tipografia, non di componente.
Avviso di licenza in pagina crediti.

## ADR-006 — Ruoli derivati dalle cariche IVAO

**Contesto.** Serve sapere chi è direttore, chi sta nel FOD, chi può validare.
L'alternativa era una tabella di permessi mantenuta a mano.

**Decisione.** I ruoli si **derivano dalle cariche IVAO** esposte dall'API
(`IT-DIR`, `IT-ADIR`, `IT-FOC`, `IT-FOAC` → amministratore; `IT-FOAx` → tour
manager), riaggiornate a ogni accesso e da un job periodico. I **validatori** si
nominano a mano, ma solo fra chi ha una carica `IT-`. Accesso via **OIDC IVAO**
con authorization code + PKCE.

**Perché.** Chi lascia una carica perde i permessi da solo. Una tabella a mano
si disallinea al primo cambio di staff, e nessuno se ne accorge.

**Conseguenze.** Dipendenza dai nomi esatti dei campi dell'API, ancora da
verificare. Nessun sample C# ufficiale: si usa `AddOpenIdConnect` sulla
discovery.

## ADR-007 — Nessuna deroga individuale

**Contesto.** In un sistema di regole, la richiesta di eccezione arriva sempre,
e arriva alla persona più esposta.

**Decisione.** **Il meccanismo della deroga individuale non esiste.** Non c'è
una schermata, un campo, un endpoint per fare un'eccezione a una persona.

**Perché.** «Nessuna deroga» retta dalla fermezza di chi risponde dura finché
dura quella persona. Retta dall'assenza del meccanismo, dura sempre — e
soprattutto **toglie a chi risponde il peso di dire di no**.

**Conseguenze.** Obbliga a parametri generosi, a `warn` prima di `block` e a una
revisione delle regole a fine stagione: se non si può fare un'eccezione, la
regola dev'essere giusta per tutti. La revisione ha trovato **tre residui** di
discrezionalità nel documento — la discrezionalità del validatore, l'override
dell'Online Day, l'assegnazione manuale — che sono cose diverse dalla deroga
(correggere un'evidenza non è piegare una regola) ma vanno tenute distinte con
disciplina, perché da fuori si assomigliano.

## ADR-008 — Reason code obbligatori **più** nota libera

**Contesto.** Il campo `User-Info` di oggi è testo libero puro, e da lì discende
l'impossibilità di contare qualsiasi cosa.

**Decisione.** Ogni decisione porta almeno un **reason code** da un elenco
configurabile. Accanto resta **sempre** una nota libera.

**Perché.** I casi fuori schema esistono, e schiacciarli in un codice sarebbe
peggio del testo libero. La differenza col sistema attuale non è «niente
testo»: è che il testo **non è più l'unico posto dove sta l'informazione**.

**Conseguenze.** Serve un catalogo iniziale di reason code — da definire con lo
staff. I 96 record esaminati ne suggeriscono sedici, con le frequenze reali.

## ADR-009 — Al pilota si dice *cosa*, mai *quanto*

**Contesto.** Il sistema conta i warning e la recidiva. La domanda è chi vede
quel conteggio.

**Decisione.** I contatori disciplinari **non escono mai dallo staff**: né nel
feedback, né nel portale, né in un'API. Al pilota si dice quale regola non è
stata rispettata, non a che punto è della scala.

**Perché.** Un contatore visibile diventa un budget da spendere.

**Conseguenze.** Anche le classifiche restano a uso staff. I warning si azzerano
a fine stagione (configurabile).

## ADR-010 — Le soglie suggeriscono, non decidono

**Contesto.** Il sistema può calcolare l'escalation: secondo warning → last
warning, terzo → reject.

**Decisione.** Il validatore **può non escalare**, motivando. La deviazione si
registra.

**Perché.** Nei 96 record reali la severità non è una proprietà del motivo ma
della **recidiva**: lo stesso pilota, per lo stesso motivo, ha preso warning,
poi last warning, poi reject nell'arco di sei settimane. Una macchina che
decidesse da sola sbaglierebbe proprio i casi che contano.

**Conseguenze.** Serve la registrazione della deviazione, altrimenti la
discrezionalità torna a essere invisibile come oggi.

## ADR-011 — Tre livelli di validazione (A, B, C)

**Contesto.** Alcuni controlli hanno bisogno solo della traccia, altri dei dati
di navigazione a pagamento, altri di un browser che parla con Eurocontrol.

**Decisione.** **A** = calcolabile dal server con i soli dati IVAO. **B** =
serve la navdata → lo fa l'agent locale. **C** = serve un browser → agent.

**Perché.** Una divisione che forka senza Navigraph ottiene comunque dieci
controlli automatici senza installare niente.

**Conseguenze.** L'agent dichiara le proprie capacità; un controllo non
eseguibile è `unavailable`, mai `fail`.

## ADR-012 — Il livello A si riscrive in C#

**Contesto.** Il validatore esistente è in Python e fa tutti i controlli. La
strada corta era farlo girare sul server come agent.

**Decisione.** I controlli di livello A si **riscrivono in C#**. La logica è
duplicata in due linguaggi, e la duplicazione **è reale e non eliminabile**.

**Perché.** Perché è stato verificato che **l'infrastruttura non ospita
Python** (E3). Il documento diceva «nessuna duplicazione di logica»: era falso,
ed è stato corretto.

**Conseguenze.** ~2.800-3.000 righe da portare, di cui 1.900 sono meteo,
profilo verticale e copertura ATC. Tre contromisure: il **server è
autoritativo** (in rete l'agent chiede gli esiti invece di calcolarli); un
**corpus di conformità in CI** costruito sui 39 log reali del validatore, da
accendere **prima** del primo controllo in C#; riscrittura **per frequenza**,
prima i sei leggeri. La capacità `A` resta nel contratto dell'agent perché una
divisione che forka su una VM con shell può usare la strada corta.

**Si rimette in discussione se** l'infrastruttura permettesse un servizio
Python: varrebbe 3-4 settimane.

## ADR-013 — Il PIREP è un modulo strutturato

**Contesto.** Oggi il pilota scrive in un campo note e il validatore rilegge.

**Decisione.** Il modulo è **generato dal ruleset del tour** e precompilato dal
tracker: SID, STAR, avvicinamento, ATC contattati, disconnessioni, esenzioni.

**Perché.** Ciò che è dichiarato in un campo si verifica; ciò che è scritto in
una nota si rilegge a mano. Sparisce il motivo di reject «procedure non
dichiarate», che nei dati reali compare sei volte in tre mesi.

**Conseguenze.** Il modulo chiede **più** di quello di oggi: è la ragione per
cui si propone una stagione di rodaggio in informativa.

## ADR-014 — Le esenzioni hanno un perimetro dichiarato

**Contesto.** Un pilota può avere l'autorizzazione dell'ATC a superare un
limite. Oggi lo scrive in una nota.

**Decisione.** L'esenzione si dichiara, e dichiara **quali controlli può
declassare**. Nessuna esenzione generica.

**Perché.** «Autorizzato dall'ATC» senza perimetro copre tutto, e quindi non
verifica niente.

## ADR-015 — Il ruleset è versionato, il PIREP congela la versione

**Contesto.** Le regole cambiano durante una stagione. Un pilota che ricorre
deve poter sapere quali regole gli sono state applicate.

**Decisione.** Il ruleset è diviso in identità e **versioni**, con una sola
corrente garantita dal database. Il PIREP **congela** la versione al momento
della presa in carico.

**Perché.** È ciò che rende vera la frase «le regole si cambiano in avanti».
Senza, cambiare una soglia riscrive il passato.

**Conseguenze.** Un tour, alla pubblicazione, **congela la versione** del
regolamento (deciso il 27/08/2026): cambiare una soglia nel ruleset di divisione
non tocca i tour già pubblicati, e per applicarla serve un atto esplicito su quel
tour. È la risposta alla domanda *con quali regole mi avete valutato*.

Il prezzo è che **una correzione non si propaga da sola**: una regola scritta
male va ripubblicata su ogni tour attivo, e l'interfaccia deve rendere quel gesto
visibile e facile — altrimenti i dodici tour di una stagione divergono lentamente
senza che nessuno se ne accorga.

## ADR-016 — Lo schema è un file SQL eseguibile

**Contesto.** Lo schema viveva come elenco di tabelle nel documento di
architettura, §6.2.

**Decisione.** Lo schema è **`db/schema.sql`**, eseguibile e verificato, con
**`db/invarianti.test.sql`** a provarne le regole. Il documento non elenca più
le tabelle. Quando i due divergono, **vince il file**.

**Perché.** L'elenco a prosa è sopravvissuto a sedici revisioni e tre riletture
attente contenendo un `UNIQUE` su una colonna inesistente che **impediva al
database di essere creato** — ed era il vincolo citato tre volte come garanzia
anti-duplicato del progetto. Il file è l'unico dei due che il server sa
rifiutare.

**Conseguenze.** I numeri — tabelle, chiavi, indici, CHECK, invarianti provati —
**non stanno qui**: si contano sul database, ed è il senso stesso di questa
decisione. Chi li vuole li trova in `CLAUDE.md`, che è il posto da cui si parte, e
li verifica `db/prova-invarianti.sh`, che è il posto che li impone.

## ADR-017 — La sessione del tracker si occupa e si rilascia

**Contesto.** Un volo del tracker non deve poter essere riportato su due leg.
La soluzione ovvia era un vincolo di unicità sul collegamento.

**Decisione.** Una tabella `session_claim`: l'occupazione è **revocabile**.

**Perché.** Con l'unicità secca, un volo riportato sulla leg sbagliata resta
bloccato lì per sempre. Con l'occupazione revocabile si corregge, e il controllo
anti-duplicato torna raggiungibile.

## ADR-018 — Online Day automatico, ma con l'ultima parola all'uomo

**Contesto.** L'Online Day è l'unico flusso interamente automatizzabile: si
guardano i minuti online in una finestra e si assegna un punto.

**Decisione.** Calcolo automatico, ma **fallback manuale obbligatorio su
entrambi i lati** — report manuale in ingresso, riverifica e override motivato
in uscita — più un flusso di **contestazione** con coda staff. Il ricalcolo di
un esito contestato produce **solo una nuova evidenza**: l'esito lo decide un
validatore. Ciclo biennale, si riparte da zero.

**Perché.** La macchina calcola, ma i dati su cui calcola possono mancare. Un
sistema senza via di uscita manuale trasforma un dato mancante in un torto.

## ADR-019 — Il territorio si ricava dalle shape dei settori ATC

**Contesto.** Serve sapere se un punto è "in Italia". L'alternativa era caricare
a mano i confini FIR.

**Decisione.** Il poligono si deriva dalle **shape dei settori ATC** pubblicate
da IVAO, dagli stessi endpoint che il validatore già usa.

**Perché.** Funziona per **ogni** divisione che forka: basta che dichiari i
callsign dei propri settori d'area. Nessun dato geografico da procurarsi e
mantenere.

**Conseguenze.** Trappola documentata: si usa `regionMap` (lat, lng) e **non**
`regionMapPolygon`, che ha le coordinate invertite. Le shape sono FIR/UIR e
quindi si estendono sul mare: accettabile, perché la via dei poligoni è solo la
riserva — il caso normale lo risolve il prefisso ICAO.

## ADR-020 — Gli award si propongono, non si assegnano

**Contesto.** L'automazione naturale sarebbe assegnare l'award al superamento
della soglia.

**Decisione.** Il sistema si ferma alla **proposta** e alla **mail al solo
assegnatario**. Il catalogo degli award si prende dall'API IVAO; la divisione
fa solo il collegamento award ↔ tour o award ↔ soglia.

**Perché.** La policy IVAO non consente l'assegnazione automatica. Non è una
scelta nostra, ed è meglio dirlo che farlo sembrare un limite tecnico.

## ADR-021 — Si riparte dai tour, si migrano i punti

**Contesto.** Il sistema attuale contiene anni di storia in un campo di testo.

**Decisione.** I **tour** ripartono puliti dalla stagione nuova. **Online Day e
award eventi si migrano**: chi ha accumulato punti non riparte da zero.

**Perché.** Migrare i tour significherebbe importare il campo `User-Info`, cioè
portarsi dentro il problema che il progetto vuole risolvere. I punti no: quelli
sono un diritto acquisito.

**Conseguenze.** Import verso un registro punti con una riga **datata e
motivata** per membro, non un saldo opaco; deduplica su `(vid, sorgente,
ciclo)`; motore di eleggibilità acceso **solo dopo** la verifica, altrimenti
parte una raffica di proposte per award già assegnati.

## ADR-022 — L'identità di una sessione ATC è l'id del whazzup

**Contesto.** L'archivio delle sessioni ATC è l'unica fonte del sistema che non
si può ricostruire a posteriori. Il microservizio che lo alimenta identificava
una sessione dal **solo callsign**, e cancellava tutto oltre i 90 giorni.

**Decisione.** L'identità è l'**`id` che IVAO assegna alla connessione**;
`started_at` è il `createdAt` del whazzup, non l'ora del polling; la
**ritenzione è spenta**.

**Perché.** Col solo callsign, una posizione che passa di mano diventa una
sessione sola e i minuti del secondo controllore finiscono sul primo — un errore
invisibile, che si vedrebbe solo come un punto Online Day dato alla persona
sbagliata. L'`id` distingue anche la riconnessione dello stesso controllore.

**Conseguenze.** Le righe di giugno-agosto 2026 restano senza id e con l'ora del
polling: se una posizione è passata di mano in quel periodo, quelle sessioni
sono fuse e non si separano più. Dettagli in
[`ARCHIVIO_ATC.md`](./ARCHIVIO_ATC.md).

**Aggiornamento 28/08/2026.** Dove *vive* l'archivio non è più una domanda
aperta: vedi ADR-029. E la conseguenza qui sopra decade insieme al dato: le righe
di giugno-agosto 2026 **non si importano affatto** — la prima stagione che usa
l'archivio è quella di gennaio 2027, e niente del 2026 le serve. Il difetto
resta scritto perché spiega perché l'identità è l'`id`, non perché ci sia ancora
qualcosa da salvare.

## ADR-023 — Limiti giornalieri misti, con avviso preventivo

**Contesto.** Serve un tetto alle leg volate in un giorno, per tour e
complessivo di divisione.

**Decisione.** Tetto **misto**, con **avviso preventivo** invece di blocco a
sorpresa, ed estensione per la rotazione aperta in giornata.

**Perché.** Un limite che si scopre a volo concluso è una punizione
retroattiva. L'estensione è formulata come via di fuga, non come vincolo.

## ADR-024 — Le regole di leg congelano le coordinate all'authoring

**Contesto.** Regole come «apri l'IFR entro X NM da una radioassistenza»
sembravano richiedere i dati di navigazione, quindi il livello B.

**Decisione.** Si **congelano le coordinate del punto di riferimento** nel
momento in cui la regola viene scritta nell'editor.

**Perché.** Al momento della validazione la regola diventa pura geometria:
niente navdata, quindi **livello A**, quindi eseguibile dal server per tutti.

**Conseguenze.** Un catalogo di template parametrici invece di regole scritte in
prosa. Se il punto di riferimento si sposta in un ciclo AIRAC successivo, la
regola resta ancorata a dov'era quando è stata scritta: è il comportamento
voluto, ma va detto a chi scrive i tour.

## ADR-025 — Le performance degli aeromobili sono una tabella nostra

**Contesto.** Serve stimare la durata di una leg: taxi, salita, crociera,
discesa.

**Decisione.** Una tabella interna curata, editabile dall'interfaccia, con i
~150 tipi effettivamente usati e possibilità di override per tour e per leg.

**Perché.** **Non esiste** un'API gratuita e anonima con le velocità degli
aeromobili: il DOC 8643 non le contiene, i servizi che le hanno vogliono una
chiave e vietano la redistribuzione, OpenAP è LGPL. È una constatazione, non una
preferenza.

## ADR-026 — L'XLSX è il formato di scambio per l'authoring

**Contesto.** Trenta leg si scrivono in trenta form, oppure si importano.

**Decisione.** Un **modello Excel** con esempi, elenchi a discesa e validazione
riga per riga è il formato di scambio fra chi scrive i tour e il sistema.

**Perché.** Chi scrive i tour lavora già in un foglio di calcolo: non è una scelta
tecnica, è l'unica che non chiede a nessuno di cambiare mestiere.

**Il seguito sta in tre schede, e qui non si ripete**: la griglia di editing non
si costruisce (ADR-028), il modello parla la lingua dello schema (ADR-050),
l'importazione ha due modalità e non cancella mai da sola (ADR-051).

## ADR-027 — I numeri del regolamento sono parametri, non costanti

**Contesto.** Le quindici decisioni sul regolamento (27/08/2026) chiedevano di
scegliere fra valori: ±15 o ±30 minuti di tolleranza sugli orari, 260 o 265 kt
sotto FL100, e così via.

**Decisione.** Quasi nessuno di quei numeri è una costante: sono **parametri**,
con un **default di divisione** — allineato a HQ dove HQ è più stretto, perché è
ciò che i piloti hanno sperimentato per anni — **sovrascrivibile dal tour**.

**Perché.** Un numero inciso nel codice si cambia con un rilascio; un numero
configurato si cambia con una decisione, che è quello che è: una decisione di
regolamento, non una modifica tecnica.

**Conseguenze, e la condizione che le tiene.** Un tour che sovrascrive un valore
**deve pubblicarlo nel proprio regolamento**. Un parametro più permissivo che
vive solo nella configurazione è indistinguibile da una deroga individuale
(ADR-007), ed è esattamente la situazione trovata sul Cargo Tour (20 minuti di
disconnessione) e sul Ryanair (25) contro i 15 del regolamento generale: un
vantaggio reale, che nessuno dei piloti che ne beneficia sa di avere. La
pubblicazione non è una formalità, è ciò che distingue una regola da un favore.

L'estrazione del 28/08/2026 ha trovato la divergenza anche **nel verso opposto**:
*SO EDUCATIONAL* pubblica «massimo 2 tratte al giorno» mentre il pannello è
impostato su `unlimited`. Un regolamento più severo di ciò che il sistema applica
è meno grave, ma è lo stesso difetto: la verità sta in due posti.

**Non parametrico, per contro:** la regola dei 3 minuti si misura in minuti
perché GR5 dice minuti, e la regola HQ dei «300 kt sotto 6.000 ft» non si adotta
perché è un rattoppo all'implementazione di HQ, non un requisito di volo.

---

## ADR-028 — In F1 si importa, la griglia non si costruisce

**Contesto.** ADR-026 lasciava aperto se la griglia di editing delle leg servisse
ancora, una volta che l'import XLSX esiste. Il piano la metteva **per prima** in
F1, con una motivazione tecnica: è la schermata che mette alla prova la scelta
Blazor (§9.7.2).

**Decisione.** F1 contiene **import XLSX con anteprima delle differenze, form di
modifica della singola leg, clonazione della stagione**. La griglia **non si
costruisce**. Se dopo una stagione di uso reale qualcuno la chiede, si valuta in
F6.

**Perché.** Costa 4-5 settimane contro 1-2 dell'import, per un risultato che chi
scrive i tour ottiene già meglio nello strumento che usa davvero — il foglio di
calcolo, che il modello della stagione 2027 rende già compilabile. E la ragione
che la teneva per prima, mettere alla prova Blazor, è un'esigenza nostra, non
della divisione: il form di modifica della singola leg mette alla prova le stesse
cose (binding, validazione lato client, salvataggio, concorrenza) su una
schermata che serve comunque.

**Conseguenze, e la condizione che le tiene.** La correzione di massa dopo un
import passa dal **re-import**, non da un editor. L'import deve quindi essere
**idempotente e riconciliante**: chiave `(tour, numero di leg)`, anteprima riga
per riga di *cosa cambia*, e rifiuto in blocco se il cambiamento tocca una leg
già volata. Senza questo la decisione non regge, perché la seconda passata di
correzioni diventa impossibile ed è esattamente ciò per cui la griglia era stata
pensata. F1 scende da 4-5 settimane a **2-3**.

**Cosa la rimetterebbe in discussione.** Un tour manager che, dopo una stagione,
passa più tempo a rifare l'XLSX di quanto ne passasse nei form di HQ.

## ADR-029 — L'archivio ATC diventa un servizio di `atc.it.ivao.aero`

**Contesto.** L'archivio sta su un Worker Cloudflare con D1 su un **account
personale** (ADR-022): l'unico componente con dati non rigenerabili, sull'unica
credenziale che il progetto non controlla. Alla richiesta §6.2 della proposta la
direzione ha risposto che le credenziali sono già dell'organizzazione **tranne
l'archivio ATC**, che come servizio della divisione non esiste.

**Decisione.** Il polling del whazzup diventa un servizio di **`atc.it.ivao.aero`**
— il sito ATC divisionale, sullo stesso Plesk, .NET, con deploy già in mano al
FOD. Espone una **API di lettura autenticata** (`GET /sessions?from=&to=`, la
stessa forma del Worker di oggi). Il tour system la **ingerisce nella propria
copia** `atc_session_archive` in F0, come già progettato.

**Perché lì e non dentro il tour system.** La prima stesura di questa scheda
metteva il poller dentro `tours.it.ivao.aero`. È peggio, per una ragione precisa:
l'archivio è l'**unico componente i cui dati non si ricostruiscono**, e legarlo al
ciclo di vita dell'applicazione più grande significa fermarlo ogni volta che
quella si rilascia, si migra o si rompe. Su `atc.it.ivao.aero` il dato è
divisionale, sta su un dominio divisionale, in un database divisionale, e
sopravvive a qualunque cosa succeda al tour system. In più il contratto di
ingestione di F0 **non cambia di una riga**: cambia la base URL, non la forma.

**Conseguenze, dette per intero.**

1. ~~Va verificato che il Plesk raggiunga `api.ivao.aero`~~ → **E7 chiusa il
   28/08/2026: ci arriva**, attraverso le API **v2** documentate su
   `api.ivao.aero/docs`. La decisione regge: il poller può stare su
   `atc.it.ivao.aero`. (Né il container né il PC di sviluppo ci arrivano: è una
   limitazione loro, non dell'infrastruttura.)
2. **Stesso Plesk vuol dire stesso modo di rompersi, e ora è l'unica copia.** Il
   cron di Cloudflare non conosce gli application pool che riciclano; un
   `BackgroundService` su Plesk sì. Il cron Plesk su `/internal/tick` (§13) qui
   **non è una mitigazione fra le altre**: è ciò che tiene continuo il solo dato
   che non si recupera. E vanno aggiunti un **battito** (ultimo poll riuscito, in
   tabella) e un **rapporto dei buchi**, perché l'unico guasto che conta davvero è
   quello silenzioso: un archivio fermo per tre settimane si scopre a gennaio, e
   allora non c'è più niente da fare.
3. **Due applicazioni invece di una.** Pesa su ADR-030, ma poco e in parte al
   contrario: sono ~200 righe e un cron, e in cambio spariscono Cloudflare, D1 e
   `wrangler` dalle tecnologie da conoscere per mantenere il sistema.
4. **L'API fra i due siti non è anonima** (§11), a differenza di quella del Worker
   di oggi: token di servizio. Il principio si applica anche fra due nostre cose.
5. **Il problema delle credenziali si riduce, non sparisce.** Il dato ora è
   recuperabile da chiunque abbia il Plesk della divisione, ed è questo che conta.
   Ma se il rilascio su `atc.it.ivao.aero` è in mano a una persona sola, il
   secondo nome chiesto in ADR-030 **copre due applicazioni**, non una.

**Il 2026 non si migra.** La prima stagione che usa l'archivio è **gennaio 2027**;
del 2026 non serve niente, né per l'Online Day né per il check 12. Quindi: nessun
travaso, e nessuna urgenza sulla patch del Worker — la potatura a 90 giorni non
toglie nulla di utile, e il validatore standalone, che guarda solo voli recenti,
continua a funzionare. Il Worker si spegne quando il nuovo archivio è in servizio
e il validatore punta lì.

**La scadenza però non sparisce, si sposta — ed è più severa.** La continuità non
si recupera a posteriori: se il nuovo poller parte a gennaio 2027, a gennaio 2027
l'archivio è vuoto. Deve essere **in produzione e osservato entro novembre 2026**,
per avere un paio di mesi di continuità dimostrata prima che serva. La cosa utile
è che **non dipende dal tour system**: può salire su `atc.it.ivao.aero` prima che
di F0 esista una riga. È quindi la prima cosa da fare dopo E7, e toglie rischio
al calendario invece di aggiungerne.

## ADR-030 — L'esercizio si dichiara, e va su un ruolo

**Contesto.** La proposta quantificava la costruzione (~1.000 ore) e il risparmio
(500-1.200 ore l'anno) ma non l'esercizio. Un progetto giudicato solo sul costo di
costruzione è giudicato sulla metà più facile: la costruzione finisce, l'esercizio
no.

**Decisione.** L'esercizio si **dichiara** alla direzione insieme al resto:
150-170 ore l'anno, voce per voce. **La stima sta in
[`PROPOSTA.md`](./PROPOSTA.md) §4**, che è il posto dove la legge chi decide; qui
resta ciò che ne discende, che è la parte che si dimentica.

**Conseguenze.** Il rientro non è in discussione — 150 spese contro 500-1.200
risparmiate. Il problema non è il numero, è **chi le fa**: tre ore a settimana su
una persona sola sono un punto singolo di rottura più serio delle 1.000 ore di
costruzione, perché non finiscono mai e non hanno un traguardo che permetta di
passare la mano. Ne segue che **F6 non è consolidamento facoltativo** — la
documentazione di deployment è la condizione perché un secondo manutentore possa
esistere — e che alla direzione va chiesto **un secondo nome**, non solo un
secondo detentore delle credenziali.

**Cosa la rimetterebbe in discussione.** Un secondo manutentore che esista
davvero: da lì il rischio cambia natura, e la stima va rifatta su due persone.

## ADR-031 — I dati mancanti si estraggono dal pannello HQ, non si ricostruiscono

**Contesto.** Quattro cose mancavano per completare il regolamento e per chiudere
la §1 della proposta: i regolamenti individuali dei tour, i testi dei template di
validazione, il regolamento dell'**Online Day** e il **numero vero delle leg
italiane**. La direzione ha detto sì al dato di *Statistics* (§6.3) e ha accettato
le quindici scelte del ruleset **come dataset iniziale** (§6.4).

**Decisione.** Si estraggono dal pannello admin di HQ **prima di F1** e si
depositano nel repo come dati di partenza versionati (`data/hq/`), non come prosa
dentro un documento. «*Dataset iniziale*» si prende alla lettera: i valori entrano
nel sistema come **configurazione con un default**, e la prima stagione — quella
di rodaggio concessa con la §6.5 — li mette alla prova.

**Perché.** Sono l'unica parte del progetto che non si può dedurre da nient'altro:
sono le regole che i piloti italiani hanno vissuto finora. Ricostruirle a memoria
significa cambiarle senza dirlo — che è il difetto che stiamo cercando di
togliere, non uno da introdurre.

**Fatto il 28/08/2026**, ed è stato il modo più rapido per scoprire quanto la
memoria fosse sbagliata: i regolamenti attesi erano 11, i tour manager ne
ricordavano quattordici, **sono 18**. L'estrazione, e le cinque cose impreviste
che ha trovato, stanno in [`data/hq/README.md`](../data/hq/README.md) — accanto ai
dati che descrivono, non qui: questa scheda registra la decisione, non il suo
verbale.

**Conseguenze.** Era lavoro manuale di raccolta, non di progettazione: bloccava
**F1** (il seed dei tour e del ruleset), non F0. La §1 della proposta è stata
riscritta sui numeri misurati.

## ADR-032 — Un subtour è un tour con un padre

**Contesto.** Un tour può essere composto da **subtour**: il *Lowcost Tour* con
*Ryanair*, *EasyJet* e gli altri. Il pilota ne inizia quanti ne vuole, in modo
indipendente, e per l'award del tour ne deve completare **n**, non tutti.

**Decisione.** Nessuna entità nuova: `tour.kind` ∈ {`standalone`, `container`,
`subtour`} più `parent_tour_id` e `required_subtours`. Un subtour **è** un tour,
figlio di un contenitore, con profondità massima uno.

**Perché.** Un subtour ha bisogno esattamente di ciò che un tour ha già: leg
proprie, ordine, concatenamento, completamento `all`/`any_n`, rotazioni, hub,
ruleset, iscrizione, progresso, regolamento tradotto, statistiche. E «si iniziano
in modo indipendente» descrive alla lettera il comportamento che due tour hanno
già oggi. Una tabella `subtour` dedicata avrebbe ricopiato una ventina di colonne
di `tour` e obbligato a toccare `leg`, `rotation`, iscrizione, progresso, stato
delle leg, `award_link`, l'import e quasi tutte le query — per ottenere lo stesso
comportamento. Così `leg`, `pirep`, la validazione e l'import **non cambiano di
una riga**.

**Conseguenze.** Un tour contenitore è una riga di `tour` senza leg, ed è una
forma nuova che il database deve saper rifiutare quando è malfatta. Le regole
sono quindi vincoli, non convenzioni: profondità esattamente uno (FK composita
verso `tour(id, kind)` con `parent_kind` generata a `'container'`), nessuna leg su
un contenitore, award mai su un subtour, iscrizione mai al contenitore, `n`
sempre esplicito, e nessun tetto o hub sul contenitore. **Provate su MariaDB:
dodici violazioni, dodici rifiuti del server** (`db/invarianti.test.sql`, casi
13-25). Restano al workflow di pubblicazione le tre che una riga sola non può
vedere: almeno due figli, `required_subtours` non maggiore del numero dei figli,
date dei subtour dentro quelle del padre.

**Il prezzo, dichiarato.** Tre colonne ridondanti (`leg.tour_kind`,
`tour_enrolment.tour_kind`, `award_link.tour_kind`) esistono solo per dare un
bersaglio alle FK composite. È lo stesso mestiere che lo schema fa già con
`fk_leg_rotation (rotation_id, tour_id)`, e il costo è che l'importer deve
scriverle: sbagliarle però non produce dati storti, produce un errore del server.
La strada elegante — colonne generate del tipo `IF(kind='container', id, NULL)` —
**non è percorribile**: MariaDB rifiuta con `ERROR 1901` ogni colonna generata che
riferisca una `AUTO_INCREMENT`. Verificato, non supposto.

**I tetti giornalieri restano per tour, quindi per subtour** (scelta di Carmine).
La conseguenza è scritta in §5.2: il vincolo che conta diventa il tetto
complessivo di divisione, e la separazione dei tetti va **pubblicata nel
regolamento**, altrimenti è un vantaggio che conosce solo chi se ne accorge.

**Cosa la rimetterebbe in discussione.** Un tour che avesse bisogno di leg proprie
**e** di subtour: qui il contenitore è puro per scelta, e servirebbe rivedere il
completamento («n subtour *e* k leg») e tutte le schermate di progresso.

## ADR-033 — Chi ha una parte in gioco non decide

**Contesto.** Succede in due posti, ed è la stessa cosa due volte. I sette
validatori italiani **sono anche piloti**: niente impediva a uno di prendere in
carico e accettare il proprio PIREP. E i tour manager **scrivono i tour e li
pubblicano**: niente impediva a uno di approvare il proprio. Nel secondo caso era
peggio, perché `TourPublisher` la garanzia la **dichiarava in un commento** —
«il secondo staff che approva è una persona diversa da chi ha scritto il tour» —
mentre nessuna riga la imponeva, `reviewed_by` restava vuota e da `draft` si
andava a `published` in un gesto. La revisione l'aveva segnalato (B4 e B12);
fino al 28/08/2026 non esisteva una sola riga che lo impedisse.

**Decisione.** Un principio, applicato due volte con **due meccanismi diversi**.

| | Chi non decide | Come | Deroga |
|---|---|---|---|
| **PIREP** | chi ha volato | vincolo di riga: `assigned_to_vid <> pilot_vid`, `decided_by_vid <> pilot_vid`, e gli analoghi su `activity_participation` | **nessuna** |
| **Tour** | chi l'ha scritto | controllo applicativo: da `review`, e `created_by <> chi pubblica` | `Division:AllowSelfApproval` |

Sul tour, **pubblicare è approvare**: non c'è un passo di approvazione separato, e
chi pubblica finisce in `reviewed_by`/`reviewed_at`. Tornare in bozza azzera
l'approvazione, perché tenerla sarebbe la firma di qualcuno sotto un testo che poi
è cambiato.

**Perché il principio.** «Nessuna deroga individuale» (ADR-007) è la politica
dichiarata del progetto. Questa sarebbe stata la deroga più visibile di tutte — e
la prima che qualcuno avrebbe notato, probabilmente dopo averla usata.

**Perché i due meccanismi non sono lo stesso.** È la parte che conta, e prima di
questa scheda non era scritta da nessuna parte.

- Sul **PIREP** non serve una via d'uscita: con sette validatori, un PIREP di un
  validatore ne ha sempre sei che possono lavorarlo, quindi nessun rischio di
  stallo. E la decisione su un PIREP **finisce in un fascicolo disciplinare**
  (ADR-041): è il posto dove l'imparzialità non si negozia. Quindi il divieto sta
  nel database, dove nessuno lo può spegnere.
- Sul **tour** una via d'uscita serve: il progetto si distribuisce per fork
  (ADR-002) e una divisione può avere **un solo tour manager**. Un vincolo di riga
  renderebbe il sistema inutilizzabile proprio per chi ha meno persone, cioè per
  chi ha più bisogno che funzioni. Quindi è un controllo applicativo con
  un'impostazione, e il default è la protezione: **chi non ci ha pensato la
  riceve**, chi la spegne fa una scelta.

**Perché la deroga non si nasconde.** Con l'autoapprovazione accesa `created_by` e
`reviewed_by` coincidono, e l'audit registra `self_approved`. Il giorno che si
chiede «chi ha approvato questo tour», la risposta non è mai «non si sa».

**Perché non si controlla quando l'autore è ignoto.** Se `created_by` è nullo non
si pretende un altro approvatore: bloccare renderebbe impubblicabile ogni tour
nato prima che la colonna venisse popolata, e la regola diventerebbe un ostacolo
invece di una garanzia. L'import e la clonazione la popolano sempre.

**Cosa la rimetterebbe in discussione.** Un flusso di revisione vero, con un passo
di approvazione distinto dalla pubblicazione: allora `reviewed_by` smetterebbe di
essere «chi ha pubblicato» e diventerebbe «chi ha detto di sì», che sono due cose
diverse. Quello che **non** deve rimetterla in discussione è una richiesta di
estendere `AllowSelfApproval` ai PIREP: la differenza fra un tour e un
provvedimento disciplinare è la ragione per cui i due meccanismi sono diversi.

**Conseguenze.** Il vincolo sul PIREP è provato: quattro violazioni, quattro
rifiuti del server (`invarianti.test.sql`, casi 26-28). Ne segue che la coda deve
**nascondere** al validatore i propri PIREP invece di mostrarglieli e farlo
sbattere contro un errore — e, allo stesso modo, la schermata di pubblicazione
nasconde il pulsante invece di lasciarlo premere. Con il default, un tour manager
solo **non può pubblicare**: è voluto, e la schermata glielo dice.
`Division:AllowSelfApproval` va deciso al primo deploy; per IVAO Italy resta
`false`, che è il motivo per cui il ruolo `tour_manager` esiste al plurale.

## ADR-034 — Il ricorso passa dalla mail, la revisione resta nel sistema

**Contesto.** Un pilota rigettato deve poter dire «non sono d'accordo». La prima
proposta era un flusso di contestazione dentro il portale, come quello disegnato
per l'Online Day in §7.5.5.

**Decisione.** No. **Il ricorso si fa per mail**, per i tour come per l'Online Day
e gli award. Il sistema non offre un modulo di contestazione: offre la
**revisione** — un validatore, anche diverso da quello che ha deciso, riapre
l'esito e lo cambia, con motivo obbligatorio. Il flusso OD diventa: PIREP
automatico o manuale → validazione → contestazione **via mail** → revisione.

**Perché** (Carmine). È il canale che la divisione già usa e che i membri già
conoscono; un modulo in più è una superficie in più da mantenere per ottenere
quello che una mail ottiene già.

**Conseguenze, e la cosa da non perdere.** La richiesta vive in una casella di
posta, quindi **fuori** dal sistema: un ricorso mai lavorato non lascia traccia
da nessuna parte, e nessuno può dire quanti ce ne siano stati. Per non perdere il
numero, la transizione che riapre un esito porta il **canale**
(`pirep_transition.channel` ∈ `portal` · `email` · `system`) e il motivo cita la
data della mail. Costa una colonna e rende contabile una cosa che altrimenti
sarebbe aneddotica: quante decisioni vengono ribaltate, e su quali motivi.
Provato (casi 29-30).

**Il termine c'è** (28/08/2026): un esito è contestabile **finché il tour è
pubblico** — per un tour normale fino alla fine della sua stagione, per un tour
multistagionale (ADR-039) fino alla sua chiusura. È un termine che il pilota vede
senza doverlo cercare, perché coincide con una cosa che ha già davanti: il tour è
ancora lì, o non c'è più. E sta comodamente dentro la ritenzione di ADR-038, che
tiene anche il periodo *precedente*: quando il ricorso scade, i dati per
istruirlo ci sono ancora per un anno.

## ADR-035 — La macchina propone; rigetta solo dove la regola è meccanica

**Contesto.** Il sistema produce verdetti automatici con severità `fail`. Non era
scritto da nessuna parte che cosa `fail` autorizzi.

**Decisione** (Carmine). **La macchina non rigetta mai un volo di tour.** Il
livello A produce un rapporto; a decidere è sempre una persona. L'unico esito
negativo automatico è quello dell'**Online Day** — e in futuro degli eventi —
dove la regola è meccanica e integralmente pubblicata.

**La regola dell'Online Day, per esteso** (chiusa il 28/08/2026): **decollo
*oppure* atterraggio in territorio italiano, dentro la finestra**; airborne time
di almeno **un'ora**, che si **somma fra i voli ammissibili** — due voli da mezz'ora
danno il punto; volo portato a termine. **Il puro sorvolo non vale**: un
Parigi-Atene che attraversa l'Italia non aggancia l'OD. È la differenza fra
guardare due ICAO e intersecare la traccia con le shape dei settori — cioè fra
un check di livello A e uno che dipende dall'archivio ATC, e la scelta è la
prima. §7.5.1 lo diceva già (`anchor: takeoff_or_landing`,
`anchor_in_territory: true`): ora è anche deciso, non solo implementato.

**Perché.** La differenza fra proporre e rigettare non è di fiducia
nell'algoritmo, è di natura della regola. Il requisito dell'Online Day si misura:
un'ora di volo, un capo in territorio, dentro la finestra. «La rotta non è conforme» no: dipende dal NOTAM
del giorno, dal livello concesso, da cosa ha detto il controllore. `fail` vuol
dire quindi «presentato al validatore come non conforme», non «respinto».

**Conseguenze.** Il risparmio promesso alla direzione — da 5 a 2 minuti a leg —
non viene dall'eliminare il validatore ma dal metterlo davanti a un rapporto già
fatto. Va detto così anche nella proposta, perché è una promessa diversa e più
onesta. E l'esito automatico dell'Online Day resta soggetto a ADR-034: si
contesta per mail, e un validatore lo rivede.

## ADR-036 — La stagione di rodaggio misura lo scarto macchina-umano

**Contesto.** La direzione ha concesso che i controlli nuovi partano in
*informativa* (§6.5). A fine stagione qualcuno dovrà decidere quali promuovere.

**Decisione.** Per tutta la stagione, accanto a ogni decisione umana si conserva
il verdetto della macchina **per singolo check**, e a fine stagione si guarda una
sola tabella: per ciascun check, quante volte ha segnalato e quante volte il
validatore gli ha dato ragione.

**Perché.** Altrimenti la promozione da `info` a `fail` è una sensazione. Con la
misura è un numero — e diventa anche la sola difesa seria il giorno in cui un
pilota sostiene che il sistema sbaglia: si può rispondere con quanto sbaglia,
davvero, su quel check.

**Conseguenze.** Nessuna tabella nuova: i verdetti stanno in
`validation_finding`, le decisioni in `pirep`. Serve la query e la disciplina di
guardarla. Un check che a fine stagione ha un tasso di falsi positivi alto **non
si promuove**, si corregge o si spegne — ed è una decisione che a quel punto si
prende sui dati, non in una discussione.

## ADR-037 — I piloti possono segnalare un problema su una leg

**Contesto.** Rotta prescritta non più valida, aeroporto chiuso, un ICAO
sbagliato. Oggi lo scopre un pilota, lo scrive su Discord, e si perde.

**Decisione.** Un modulo di tre righe attaccato alla leg (`leg_issue`: tipo,
testo, stato) che apre una voce nella coda del tour manager, e che può concludersi
in un *amendment* — nel qual caso i due restano collegati.

**Perché.** È l'unica via di ritorno da duecento piloti alle poche persone che
scrivono i tour, e il costo è una tabella e una schermata. Senza, l'errore in un
tour pubblicato si scopre dai reject.

**Conseguenze.** Una coda in più da presidiare (pesa su ADR-030). E una tentazione
da evitare: non deve diventare il canale del «non sono d'accordo con il reject» —
quello è il ricorso di ADR-034, e va tenuto separato, altrimenti la coda dei tour
manager si riempie di contestazioni che non le competono.

## ADR-038 — Si conserva il periodo corrente e quello precedente

**Contesto.** Il sistema accumula tracce, payload di validazione, findings e
commenti su ogni volo di ogni pilota, a tempo indeterminato. Il documento diceva
allo stesso tempo «nessuna cancellazione fisica» (§3) e «cancellazione su
richiesta» (§11.2), senza accorgersi che le due frasi si contraddicono.

**Decisione** (Carmine). **Per ogni elemento si conserva il periodo corrente e
quello precedente, secondo il periodo di quell'elemento**: per i tour la stagione
precedente, per l'Online Day il ciclo biennale precedente. Oltre, si pota.

**Cosa resta e cosa sparisce.**

| Resta | Sparisce |
|---|---|
| Punti e award | Tracce dei voli |
| Leg completate per pilota e per tour | Payload di validazione |
| **Accettati e rigettati per utente** | I singoli *findings* |
| **Conteggio dei motivi di rigetto** | I commenti di decisione e le note |

I due conteggi in grassetto **non** si congelano in una tabella a parte, come
prevedeva la prima stesura: **ADR-041** rende permanente il fascicolo
disciplinare, e da lì si ricavano per query. Una tabella in meno.

**Perché.** Tiene insieme tre cose che tiravano in direzioni diverse: il
dossier resta utile (un anno intero di storico non sparisce mai da sotto i piedi
di un validatore), il diritto alla cancellazione smette di essere una promessa
impossibile perché i dati scadono da soli, e il database non cresce senza limite.

**Aggiornata da ADR-041**: la finestra non è più solo di divisione — ogni tour
può avere la sua.

**Conseguenze.** La potatura è distruttiva e va trattata come tale:
`retention_run` registra scope, data di taglio e **quante righe per tabella** ha
cancellato, e va prevista una passata `dry_run` da guardare prima. Non si pota
mai un periodo con ricorsi ancora possibili (ADR-034), il che è garantito per
costruzione: il ricorso muore alla chiusura del tour, la potatura arriva un
periodo dopo. Resta fuori da questa decisione la **richiesta individuale di
cancellazione** che arriva prima della scadenza naturale: quella si soddisfa
pseudonimizzando il VID, non cancellando le righe, altrimenti il ledger dei punti
e l'audit si spezzano.

## ADR-039 — I tour possono attraversare due stagioni

**Contesto.** *ITA Long Haul 2026/2027* è un tour solo che vive in due stagioni.
Il modello aveva un `season_id` unico e nessun modo di dirlo.

**Decisione.** `tour.end_season_id`, nullo per i tour di una stagione sola, e
diverso da `season_id` quando c'è. La stagione di inizio resta quella che
possiede il tour — per la clonazione e per l'unicità dello slug; `end_season_id`
dice fin dove il tour compare nei cataloghi.

**Perché.** Il tour aveva già `starts_on`/`ends_on`: la sua vita è definita dalle
proprie date, non da quelle della stagione. Mancava solo il modo di dire in quali
stagioni si mostra. Una tabella di collegamento tour↔stagione sarebbe stata più
generale e avrebbe risolto un problema che nessuno ha: i tour attraversano due
stagioni, non cinque.

**Conseguenze.** Tre cose devono guardare `ends_on` e non la stagione: la
**potatura** (ADR-038), il **termine del ricorso** (ADR-034) e la **chiusura
della stagione** — che non può archiviarsi finché un tour multistagionale nato
lì è ancora in corso. Le prime due sono automatiche perché sono già scritte in
termini di date; la terza è una validazione del workflow, ed è il posto dove
questa decisione può fare danni se ci si dimentica.

## ADR-040 — Discord: solo in uscita, e a sito finito

**Contesto.** La divisione vive su Discord, e la tentazione è di farci validare
lo staff.

**Decisione.** **Solo in uscita, e non prima che il sito sia finito.** Un
webhook: i tour pubblicati su un canale pubblico, lo stato della coda su un
canale staff, e un link che apre il sistema. Nessun bot, nessun comando, nessuna
identità Discord.

**Perché no il bidirezionale.** Tre ragioni, in ordine di peso. **L'identità**:
agire su un PIREP da Discord significa che un account Discord esercita un ruolo,
cioè una seconda porta di autenticazione accanto all'unica scelta (ADR-006) — e
un account che passa di mano quando qualcuno lascia lo staff diventa un
validatore. **L'audit e i dati personali**: una decisione presa in chat lascia il
verbale in Discord e non in `audit_log`, e il dossier del pilota finirebbe in un
canale dove chiunque fa uno screenshot — il progetto sta togliendo i giudizi sulle
persone da un campo di testo libero, rimetterli in una chat sarebbe lo stesso
errore con un'interfaccia migliore. **Il costo che non finisce**: un bot è un
secondo servizio sempre acceso, con il suo token e il suo hosting, e un quinto
contratto esterno da inseguire (ADR-030).

**Conseguenze.** Sta **dopo F6**, in coda a tutto: è l'unica voce di questo
registro che si può non fare senza che nulla si rompa. Se un giorno lo staff
chiedesse di validare dalla chat, la domanda giusta non sarà «facciamo il bot» ma
«perché aprire il sito è troppo?» — e quasi sempre la risposta è una notifica che
manca, non un'interfaccia che manca.

## ADR-041 — Ritenzione per tour; il fascicolo non si pota

**Contesto.** ADR-038 fissava una finestra sola per tutta la divisione. Due
osservazioni l'hanno smontata: un tour di tre settimane si porta dietro tracce e
commenti per due anni, che è più del necessario; e i **conteggi dei warning per
motivo devono restare per sempre** — «tre anni fa, quante volte questo pilota ha
preso un warning per quella categoria?» è una domanda che il validatore deve
poter fare.

**Decisione.** Due cose distinte, che prima erano confuse in una.

1. **La finestra è del tour.** `tour.retention_months`, nulla per default (vale la
   regola di divisione di ADR-038), e il tour manager la muove **in entrambe le
   direzioni**.
2. **Il fascicolo disciplinare non si pota mai.** `pilot_record` +
   `pilot_record_reason` sopravvivono alla potatura del PIREP che li ha generati:
   restano data, tour, leg, gravità e motivi. Spariscono solo **il testo libero**
   (nota e motivazione della deviazione) e il legame col PIREP, che non esiste
   più.

**Perché il fascicolo separato dal PIREP.** Il conteggio dei warning per categoria
è una cosa diversa dall'evidenza di un singolo volo: serve per anni, non pesa
niente (una riga per provvedimento, non per volo), e non contiene niente di
soggettivo una volta tolto il testo. Il PIREP con la sua traccia, il payload di
validazione e i commenti è l'evidenza: serve finché serve, poi va via. Tenere la
prima e buttare la seconda è esattamente la differenza fra un fascicolo e
`User-Info`.

**Conseguenze, e quella scomoda.** Le FK verso `pirep` erano `RESTRICT`: la
potatura sarebbe **fallita con `ERROR 1451`** al primo PIREP con un fascicolo
attaccato. Ora `pilot_record.pirep_id` e `event_participation.pirep_id` sono
`ON DELETE SET NULL`, le transizioni sono `CASCADE`. Provato: cancellato il
PIREP, il fascicolo resta e il puntatore diventa nullo (`invarianti.test.sql`,
casi 38-39, con un'asserzione che fa fallire il test se l'invariante si rompe).
`pilot_record.pruned_at` dice che il testo è stato tolto, così «nessuna nota» non
si confonde con «nota cancellata».

**La cosa scomoda**, che va detta e non aggirata: fra tre anni si vedrà *che* un
pilota ha preso cinque warning per livelli semicircolari, ma non si potrà più
mostrargli i cinque voli. Un contatore senza evidenza è il difetto di `User-Info`
in forma ordinata. Tre cose lo tengono onesto: il fascicolo conserva **data, tour
e leg**, quindi il fatto è circostanziato anche senza la traccia; i contatori
restano **allo staff** e non escono mai verso il pilota (ADR-009); e una
decisione si motiva sui provvedimenti **della stagione corrente**, che hanno
ancora l'evidenza sotto — lo storico serve a capire una tendenza, non a fondare
un reject.

**E una che pesa su chi la usa.** Una finestra per tour, muovibile in entrambe le
direzioni, significa che la risposta a «per quanto tenete i miei dati?» non è più
una sola. Va quindi **pubblicata nel regolamento del tour** come qualunque altro
parametro che se ne discosta (ADR-027), e ogni modifica va a `audit_log` con
autore e momento: la ritenzione dei dati di altre persone è l'ultimo posto dove
lasciare una manopola senza traccia.

## ADR-042 — Una leg può essere volata in più tratte (diversion)

**Contesto.** Un pilota parte da A verso B, trova maltempo, dirotta su C, e poi
vola C→B. Ha fatto la cosa giusta — la cosa che il regolamento reale prescrive —
e col modello «una leg = un volo» si vede rifiutare la leg e deve rivolarla
tutta. È un incentivo esattamente rovesciato: conviene tirare dritto su un
aeroporto chiuso piuttosto che dirottare.

**Decisione.** Una leg si vola in **una o più tratte**. Il PIREP resta uno; sotto
ha una riga di `pirep_flight` per tratta, ciascuna con partenza, arrivo reale,
orari, piano di volo e sessioni del tracker sue. La leg è completa quando la
**prima tratta parte da A**, l'**ultima arriva a B**, e le tratte si
**concatenano** — l'arrivo di ciascuna è la partenza della successiva.

**Perché era già mezzo fatto.** `pirep_session` era già molti-a-uno con un `seq`,
perché una disconnessione spezza un volo in più sessioni del tracker. La
diversion è lo stesso problema con un atterraggio in mezzo invece di una caduta
di linea. L'unica tabella che non reggeva era `pirep_flight`, che aveva
`pirep_id` come chiave primaria: un solo piano di volo per PIREP, mentre una
diversion ne ha due (A→B dirottato, e poi C→B, che è un volo nuovo con un FPL
nuovo).

**Il concatenamento è un vincolo del server, non un controllo.** Ogni tratta
dichiara da quale riparte (`prev_seq`), e una FK composita
`(pirep_id, prev_seq, dep_icao) → pirep_flight (pirep_id, seq, arr_icao)`
pretende che la sua partenza sia **l'arrivo di quella**. Non si può dichiarare di
essere ripartiti da un aeroporto dove non si è atterrati: è la proprietà che
rende la diversion una continuazione e non due voli scollegati. Provato:
`invarianti.test.sql`, casi 40-45 — sei violazioni, sei rifiuti, ognuna respinta
dal vincolo giusto.

Più: una diversion **ha sempre un motivo** (`weather` · `technical` · `atc` ·
`airport_closed` · `other`), e un motivo senza diversion non passa — i due si
implicano a vicenda in un CHECK di riga.

**Le conseguenze sulla validazione stanno in §7.4bis**, che è il posto giusto per
un elenco che si consulta. Una però è una scelta e non un dettaglio: il check
dell'**alternato dichiarato** — la diversion è avvenuta dove il pilota aveva
scritto che sarebbe andato? — costa zero, perché il campo e il controllo esistono
già, ed è la prova più diretta che stava seguendo la procedura. È esattamente il
comportamento che questa decisione vuole premiare.

**Il rischio, detto per intero.** La diversion diventa un modo legittimo di
spezzare qualunque leg in due voli più corti, e nessuno può provare che il
maltempo non ci fosse — il meteo storico si può controllare, ma non è una prova
di cosa il pilota vedeva nel suo simulatore. La difesa non è un controllo, sono
tre cose: il motivo è obbligatorio e strutturato, il PIREP arriva al validatore
**marcato come dirottato** (`pirep.is_diverted`), e il numero di diversion per
pilota nella stagione è visibile nel dossier. Non per punire chi dirotta — per
accorgersi di chi dirotta sempre.

**E una cosa che vale la pena notare**: questa è la forma giusta di ciò che
ADR-007 vieta. Non è una deroga concessa caso per caso a chi scrive al
validatore: è una **regola pubblicata, uguale per tutti**, che il sistema applica
da solo. La differenza fra le due è tutto il progetto.

**I parametri stanno in §7.4bis**, con le tre modalità di `leg_rule.on_diversion`
e la regola per regola. Qui resta il *perché* del numero che sorprende: i **sette
giorni** per ripartire da C non sono generosità, sono come si vola davvero. Chi
vola il mercoledì sera e dirotta riprende il venerdì sera, e un tetto di
ventiquattr'ore avrebbe punito proprio il pilota che questa decisione vuole
premiare. Il default `soften` si incastra poi con ADR-035: visto che la macchina
non rigetta comunque, in pratica vuol dire «mostralo al validatore col contesto
attaccato».

**Perché per regola e non per PIREP.** La versione grossolana — «PIREP dirottato,
tutte le regole si ammorbidiscono» — ha un difetto serio: dichiarare una diversion
diventerebbe il modo di sfuggire a qualunque regola scomoda, al prezzo di venti
minuti di volo in più. E sarebbe anche falsa: la maggior parte delle regole di leg
la diversion non le tocca affatto. Il principio, in una riga: **la diversion scusa
ciò che ha causato, non ciò da cui fa comodo essere scusati.**

## ADR-043 — Pilot Life: un pool di leg e le rotazioni le propone il sistema

**Contesto.** Invece di scrivere le rotazioni a mano, si inserisce il **network
di una compagnia** — le leg che quella compagnia vola davvero, senza ordine — e
il sistema propone al pilota una **giornata**: una rotazione da un hub e ritorno
a un hub.

**Decisione: accettata nel principio, rinviata dopo F6 (fase F8).** Ciò che serve
per **autorare** un pool si fa subito, perché la stagione 2027 si prepara adesso e
il network dev'essere inseribile ora anche se il generatore arriverà dopo. Il
generatore no.

**Fatto adesso** (F1): `tour.generation_mode` ∈ `authored` · `pilot_life`, con un
CHECK che impedisce a un pool di avere le leg in ordine sequenziale;
`completion_mode = 'distance'` con `required_nm`; le due colonne nel foglio *Tour*
del modello XLSX. Chi prepara il 2027 può già caricare un network e dire
«cinquantamila miglia».

**Il traguardo è in miglia, e sono le GCD** (decisione di Carmine), non le miglia
effettivamente volate. Regge da sola — non premia chi vola storto — e si incastra
con ADR-042 senza bisogno di raccordi: un volo dirottato conta comunque la sua
A→B pianificata, quindi dirottare non fa guadagnare né perdere miglia. Ed è
l'unica misura equa quando due piloti volano giornate diverse: una giornata di
corto raggio e una di lungo valgono per quello che sono.

**Il generatore, quando si farà.** È una passeggiata vincolata su un grafo — nodi
gli aeroporti, archi le leg non ancora volate dal pilota: parti da un hub, torni a
un hub, resta sotto le ore di servizio, rispetta turnaround e autonomia. Con
qualche centinaio di leg e rotazioni da 2-6 voli, una ricerca in profondità con
potatura risponde subito. **Il vincolo dell'hub non è estetico**: è ciò che
impedisce al generatore di mettere il pilota in un angolo, perché ogni giornata
riparte da una base invece di dipendere da dove è finita quella prima.

**Le regole, già decise:**

| Cosa | Regola |
|---|---|
| Completamento | **miglia GCD** accumulate (`required_nm`) |
| Rigenerazione | **due proposte al giorno**: si genera la prima, se non piace la seconda, e si sceglie fra le due |
| Difficoltà | il pilota può attivare **hard mode**: nessuna rigenerazione |
| Aeromobile | **lo sceglie il pilota** fra quelli ammessi dal tour, e **tutta la rotazione si vola con quello** |

Sull'aeromobile c'è una conseguenza che va vista subito: se lo sceglie il pilota
*prima*, allora è un **ingresso del generatore**, non un dettaglio successivo —
con un turboelica non si può proporre una giornata da tremila miglia. Serve
quindi l'**autonomia** in `aircraft_performance`, che oggi ha le velocità ma non
il raggio. È una colonna, e la nota è già nel file.

Le due proposte al giorno sono anche il pezzo più elegante del disegno: danno
scelta senza dare il *reroll* infinito, e l'hard mode fa sì che chi vuole la
sfida se la prenda invece di subirla.

**Che cosa cambia nel modello, il giorno che si fa.** Una sola cosa, e vale la
pena averla scritta ora: oggi il legame è `leg.rotation_id`, cioè una leg
appartiene a **una** rotazione decisa all'authoring. In un pool una leg sta in
**molte** rotazioni — una per pilota — quindi il legame diventa una tabella
`rotation_leg (rotation_id, seq, leg_id)`, e `rotation` prende un `pilot_vid`
nullabile: NULL = scritta, valorizzato = generata per quel pilota. È la stessa
mossa di ADR-032: nessuna entità nuova, una colonna che dice a chi appartiene. Il
limite delle due proposte si impone con `UNIQUE (pilot_vid, tour_id, proposed_on,
proposal_no)` e `proposal_no IN (1,2)` — di nuovo un vincolo, non un controllo.

**Non si costruisce niente di tutto questo adesso.** Una tabella vuota in attesa
di una funzione rinviata è il modo in cui i documenti crescono senza mai togliere,
ed è il difetto che la revisione ci ha già contestato una volta.

**Perché rinviata.** È la prima funzione **nuova con un motore nuovo** del
progetto — due o tre settimane fra generatore, schema e schermate — e ADR-030 dice
che il rischio non è tecnico ma di tenuta: mille ore su una persona sola si
arenano se si allargano mentre si scavano. Va fatta quando il sistema fa già il
lavoro per cui è stato approvato.

**Cosa la rimetterebbe in discussione, in meglio**: che il pool si riempia da solo
da una fonte di orari invece che a mano. Con l'inserimento manuale il network di
una compagnia è un lavoro serio, e va contato in chi prepara la stagione.

## ADR-044 — I regolamenti pubblicati sono oggetti, non pagine

**Contesto.** Scritto il regolamento dell'Online Day, la domanda successiva è dove
vive. E la risposta, guardando lo schema, era **da nessuna parte**: solo i tour
hanno un testo di regole (`tour_translation.rules_html`). Il regolamento generale
dei tour, quello dell'Online Day e quello degli award non avevano un posto — pur
essendo ciò su cui poggiano ADR-007, ADR-008 e ADR-027. *«Ogni reject agganciato a
un requisito pubblicato»* non è applicabile se il requisito pubblicato non è un
oggetto del sistema.

**Decisione.** Tre tabelle, sul modello già usato per il ruleset:
**`division_document`** (identità: divisione, codice, **visibilità**),
**`division_document_version`** (versione, `effective_from`, una sola corrente
garantita da colonna generata) e **`division_document_text`** (una riga per
lingua). Li modificano i **division admin**. `recurring_activity` prende
`is_visible` e `document_id`: **non tutte le divisioni hanno un Online Day**, e chi
ce l'ha può tenerlo configurato ma nascosto.

**Perché versionati e datati.** Perché OD12 lo promette: *un'occorrenza si giudica
con il regolamento in vigore nel giorno in cui si è tenuta*. Con `effective_from`
la versione applicabile **si ricava dalla data** — non serve congelarla sulla
partecipazione, a differenza del ruleset che si congela alla presa in carico
(§11.4). Una promessa di non retroattività senza le versioni sarebbe una frase.

**Perché la visibilità sta in due punti.** Su `recurring_activity` per spegnere
l'Online Day in una divisione che non ce l'ha; su `division_document` per tenere un
regolamento in lavorazione senza mostrarlo. Il documento appartiene alla divisione,
e una FK composita `(document_id, division_id)` impedisce a un'attività di puntare
al regolamento di un'altra divisione — provato, caso 57.

**Conseguenze, e la trappola.** Nascondere il regolamento **mentre l'attività gira**
ricrea esattamente il problema che questa decisione chiude: si rigetterebbe
qualcuno sulla base di un testo che non può leggere. Il database non può vederlo
(sono due righe diverse), quindi è una **validazione del workflow di
pubblicazione**: un'attività visibile pretende un regolamento visibile e una
versione in vigore. È la terza regola che finisce lì insieme a quelle di ADR-032 e
ADR-039 — l'elenco comincia a essere lungo abbastanza da meritare un posto solo nel
codice.

**Le soglie degli award le decide il division admin.** Rettifica una decisione
precedente, che le assegnava ai Tour Manager: una soglia è ciò che separa chi
prende un award da chi non lo prende, e sta al livello che risponde della politica
della divisione, non a chi scrive i tour.

## ADR-045 — Lo stack EF resta su EF Core 9 finché Pomelo non sale

**Contesto.** ARCHITETTURA §9.1 dava per scontato «EF Core 10 +
`Pomelo.EntityFrameworkCore.MySql`». Al primo giorno di codifica il pacchetto
non esiste: l'ultima versione di Pomelo è **9.0.0**, per EF Core 9, mentre EF
Core è a 10.0.11. Un provider EF deve seguire la major del runtime EF: Pomelo 9
su EF Core 10 non si carica. Le alternative erano il provider di Oracle
(`MySql.EntityFrameworkCore` 10.0.9, allineato a EF Core 10) e il rinunciare a
EF Core.

**Decisione.** L'applicazione resta su **.NET 10**; lo **stack EF si pinna a
9.0.x** con **Pomelo 9.0.0**. Le versioni stanno in un unico posto,
`Directory.Packages.props`, con il commento che dice perché. Si sale a EF Core 10
quando Pomelo pubblica la major corrispondente — è un cambio di tre numeri.

**Perché.** Il provider di Oracle non dichiara MariaDB fra i database
supportati, e questo schema poggia su tre cose che MariaDB fa a modo suo:
colonne generate STORED usate per le unicità parziali, `CHECK (json_valid(...))`
al posto del tipo JSON nativo, e `SKIP LOCKED` per la coda. Scambiare il
provider che conosce MariaDB con uno che conosce MySQL, per allinearsi a un
numero di versione, è pagare in rischio ciò che si guadagna in estetica. EF Core
9 gira sul runtime .NET 10 senza accorgimenti — **provato, non supposto**: i due
test di `SchemaContractTests` girano su MariaDB 11.4 vera.

**Cosa la rimetterebbe in discussione.** L'uscita di Pomelo 10 (si sale), o una
feature di EF Core 10 che serva davvero prima di allora — oggi non se ne vede
nessuna, perché non usiamo migrazioni (ADR-016) e il modello è mappato a mano.

**Conseguenze.** Nessuna sull'architettura. Va tenuta d'occhio la data di fine
supporto di EF Core 9 (maggio 2026 per .NET 9 STS): se Pomelo 10 tardasse oltre,
la scelta diventa fra restare su un EF fuori supporto e cambiare provider — e a
quel punto la si riapre con i numeri in mano.

## ADR-046 — Il nonce OIDC si spegne, PKCE resta

**Contesto.** Al primo login vero contro `sso.ivao.aero` la validazione fallisce
con `IDX21323`: il nonce che l'id_token riporta non è quello che abbiamo mandato.
Il motivo si legge nel codice di autorizzazione, che IVAO emette come **JWT
autoconsistente**: porta `sub`, `aud`, `type`, `scope`, `redirectUrl`, `pkce` e
`jti` — e **nessun nonce**. Il valore non sopravvive al passaggio, quindi nessun
cookie potrà mai combaciare.

**Decisione.** `RequireNonce = false` **e** un validatore di protocollo che il
nonce non lo guarda (`NonceAgnosticProtocolValidator`). Il flag da solo non
basta: il validatore standard solleva `IDX21323` anche a nonce spento, quando
l'id_token ne porta uno e il client non ne ha uno atteso — e l'id_token di IVAO
**porta sempre un nonce, anche quando la richiesta di autorizzazione non ne
contiene alcuno**. Verificato: dopo aver smesso di inviarlo, il claim tornava
comunque. Tutto il resto della validazione di protocollo — `c_hash`, `at_hash`,
coerenza della risposta — resta quella standard. **PKCE con S256 resta
obbligatorio**, e con lui il parametro `state` correlato al cookie. La scelta è
una voce di configurazione, `Ivao:RequireNonce`, non una costante nel codice: il
giorno in cui IVAO trasportasse il nonce, si riaccende senza ricompilare.

**Perché.** Il nonce difende da una cosa precisa: che un id_token ottenuto
altrove venga riusato su una sessione diversa. Nel flusso *authorization code*
con PKCE quella difesa è ridondante, perché l'id_token non passa mai dal
browser: lo riceviamo noi dal token endpoint, in una risposta legata al
`code_verifier` che solo questo server conosce. Il codice, per giunta, è
monouso, dura cinque minuti, è vincolato al `redirect_uri` e ha un `jti`. La
scelta è fra spegnere una difesa ridondante o non avere il login: la seconda non
è un'opzione, e fingere che il nonce funzioni sarebbe peggio di entrambe.

**Cosa la rimetterebbe in discussione.** Che IVAO trasporti il nonce nel codice
(si riaccende), o che il flusso cambi in uno dove l'id_token attraversa il
browser — implicit o hybrid. In quel caso il nonce torna obbligatorio, ma quel
flusso non lo useremo.

**Conseguenze.** Nessuna sull'architettura. La `response_mode` è dichiarata
`query`, perché è ciò che l'issuer fa comunque a prescindere da cosa gli si
chieda: chiedere `form_post` e riceversi una query è una bugia in più nel
codice. In compenso lo stesso login ha chiuso una domanda aperta di F0: le
cariche IVAO arrivano **dentro l'id_token** come claim
`ivao.aero/staff_positions`, insieme a `ivao.aero/permissions` e
`ivao.aero/division`. La derivazione dei ruoli di ADR-006 non ha bisogno di una
chiamata separata all'API. Va detto nella documentazione di deployment che il login IVAO non usa
il nonce e perché — chi eredita il sistema, o chi lo forka, non deve dedurlo da
una riga di configurazione.

## ADR-047 — L'audit registra i cambiamenti, non gli accessi

**Contesto.** `audit_log` nasce dal principio 13 di §3, «tutto è audit». Scritto
così, si presta a due letture: registrare ogni *azione* — login compresi — o
registrare ogni *modifica dei dati*.

**Decisione.** Ci va **ciò che cambia lo stato**: chi ha concesso o revocato un
ruolo, chi ha pubblicato un tour, chi ha deciso un PIREP. **Il login non ci va**:
resta in `app_user.last_login_at`, e il fatto che qualcuno sia entrato non è un
cambiamento di cui rendere conto. Le righe si scrivono nella **stessa
transazione** della modifica che descrivono. Quando ad agire è il sistema —
la derivazione dei ruoli dalle cariche non ha un autore umano — `actor_vid`
resta **NULL**, e la colonna è nullable proprio per questo.

**Perché.** Un audit che registra anche gli accessi diventa illeggibile nel giro
di una stagione: a ~20.000 validazioni l'anno, cercare *chi ha tolto quel ruolo*
in mezzo alle righe di login è la ragione per cui gli audit non si guardano. E
un audit che si possa salvare separatamente dalla modifica prima o poi racconta
una cosa mai avvenuta: o si salvano insieme, o non serve a niente.

**Cosa la rimetterebbe in discussione.** Un obbligo di conformità che chieda la
tracciabilità degli accessi. In quel caso non si allarga `audit_log`: si aggiunge
un log separato, come già fa `dossier_access_log` per il fascicolo (§11.2).

**Conseguenze.** Nessuna riga di audit per un login che non cambia nulla — c'è
un test che lo pretende. `actor_vid` NULL va letto come «il sistema», e le
schermate che mostreranno l'audit devono dirlo a parole, non lasciare una cella
vuota.

## ADR-048 — Il primo amministratore arriva dalla configurazione

**Contesto.** I ruoli si derivano dalle cariche IVAO (ADR-006), e finché nessuno
ha una carica che ne produca uno, **il sistema non ha amministratori**. Succede
in due momenti reali: in sviluppo sempre — chi scrive il sistema ha cariche
`IT-AOA1` e `IT-T03`, che non mappano su nulla — e in produzione il primo
giorno, prima che un direttore abbia fatto accesso. Senza una via d'ingresso non
si possono costruire né provare le schermate di staff.

**Decisione.** Una lista di VID in configurazione, `Division:BootstrapAdmins`,
riconciliata a ogni avvio. Non è un meccanismo nuovo: produce **righe di
`user_role` con `source='manual'`**, motivo scritto e riga di audit — la strada
che §4.1 prevede già per «i casi che le cariche non coprono, come l'autore del
sistema». Il marcatore `source_ref='bootstrap'` distingue queste righe da quelle
che assegnerà un amministratore dall'interfaccia, così **togliere un VID dalla
lista revoca la sua e solo la sua**. Per la divisione italiana la lista sta
**solo in `appsettings.Development.json`**, che dal 28/08/2026 **non è nel
repository**: contiene VID di persone reali, e il repository è pubblico (ADR-002).
Accanto c'è `appsettings.Development.json.esempio`, che ne dichiara la forma con
la lista vuota.

**Perché.** L'alternativa — un `INSERT` a mano nel database ogni volta che serve
— non lascia traccia, non si revoca da sé e va rifatta a ogni ambiente. E un
meccanismo *parallelo* di permessi sarebbe stato peggio di entrambi: due strade
per avere lo stesso ruolo significa che la domanda «perché costui è
amministratore?» ha due posti dove cercare la risposta. Usando quella esistente,
la porta di servizio è visibile dove si guardano tutti gli altri permessi.

Non contraddice ADR-007: quella vieta il meccanismo della **deroga individuale a
una regola**, cioè piegare il regolamento per una persona. Assegnare un ruolo non
piega nulla — è un permesso, ed è previsto.

**Cosa la rimetterebbe in discussione.** La schermata di gestione dei ruoli. Da
quel momento la lista serve solo al primissimo avvio di un'istanza nuova, e per
la divisione italiana si può svuotare.

**Conseguenze.** Un **warning a ogni avvio** finché la lista non è vuota: una
porta di servizio silenziosa diventa permanente per distrazione, e questa deve
dare fastidio. Chi è in lista e non ha mai fatto accesso ottiene una riga
`app_user` minima, perché la chiave esterna la pretende; il primo login la
completa. Chi forka il progetto e non ha ancora cariche configurate parte da
qui, ed è anche il modo più breve per spiegargli come si entra la prima volta.

## ADR-049 — IVAO è la fonte degli aeroporti, OurAirports il paracadute

**Contesto.** L'architettura dava OurAirports come fonte della cache aeroporti e
dei dati pista (§8, §12). La verifica E8, fatta sul primo import vero, ha
misurato il limite: le coordinate delle soglie ci sono per il **37%** degli
aeroporti. Poi è arrivata la domanda che non mi ero fatto — *l'API di IVAO non
li ha?* — e la risposta è sì: `/v2/airports/all` e
`/v2/airports/{icao}/runways`.

**Decisione.** **L'API IVAO è la fonte primaria** di `airport_cache` e
`runway_cache`. Gli aeroporti arrivano **in una richiesta sola**; le piste, che
IVAO espone per aeroporto, si prendono **su richiesta** per gli aeroporti che i
tour citano davvero.

**OurAirports resta come complemento**, con una regola di precedenza che vale
sempre e che sta in un posto solo:

| | Chi vince |
|---|---|
| Coordinate, nome, variazione magnetica, FIR, quota di transizione | **IVAO**, sempre |
| Campi che IVAO non ha (IATA nullo o scartato, elevazione, nome vuoto) | OurAirports li riempie |
| Aeroporti che IVAO non conosce | OurAirports li aggiunge, marcati `source='ourairports'` |
| Piste | IVAO su richiesta; OurAirports come base finché nessuno le chiede |

Ogni riga porta scritto da dove viene, in `source`. Un aeroporto marcato
`ourairports` è un aeroporto che **la rete non ha in catalogo**: non è un
errore, ma l'authoring deve dirlo a chi lo mette in un tour.

**Perché.** È il catalogo **contro cui la rete valida i voli**: se un ICAO esiste
per IVAO, deve esistere per noi. Ed è più ricco su ciò che serve ai check:

| | OurAirports | IVAO |
|---|---|---|
| Aeroporti con ICAO | 19.778 | **22.641** |
| Italiani | 153 | **190** |
| Variazione magnetica | no | **su tutti** |
| Quota di transizione, FIR | no | 8.944 · 10.050 |
| Codici IATA | 8.118 | 7.368 |
| Piste | 37% degli aeroporti | su richiesta, copre 3 dei 4 buchi italiani |

E le due insieme battono ciascuna delle due da sola — misurato sul database
vero: **24.039 aeroporti**, **8.549 con IATA**, **21.550 con elevazione**,
**61 italiani con IATA** contro i 51 di ciascuna fonte separata.

La variazione magnetica in particolare è ciò che permette di confrontare la prua
dipinta sulla pista con una rotta vera **senza interrogare il modello
magnetico**, che §8 dava per necessario.

**Il prezzo, detto chiaro.** Chi forka il progetto deve **registrare
un'applicazione IVAO prima di avere un catalogo aeroporti**: è una dipendenza in
più rispetto a un CSV pubblico, e va scritta nella documentazione di deployment.
E i dati IVAO **non sono puliti**: quote di transizione a 130.000 piedi, codici
IATA di quattro caratteri (`FAMA`, `KJPX`, `SSJD`, `XMAS`), FIR sbagliati, piste
ferme al 2020. Si filtra all'ingresso, in un posto solo — ed è esattamente ciò
che rende utile il paracadute: un campo scartato perché sporco diventa un buco,
e un buco OurAirports lo riempie.

**La sorpresa che vale per tutte le API IVAO.** La stessa richiesta, ripetuta,
**non torna uguale**: in un'estrazione i campi mancanti sono `null`, in quella
successiva sono `""`. Due estrazioni a un'ora di distanza, verificato. Ogni
numero opzionale passa quindi da convertitori tolleranti, e un test lo pretende:
un deserializzatore rigido faceva fallire l'allineamento dell'intero catalogo per
un campo che non ci serviva.

**Cosa la rimetterebbe in discussione.** Che IVAO chiuda l'accesso macchina — a
quel punto il complemento diventerebbe la fonte, con i limiti misurati in E8 — o
che OurAirports smetta di essere aggiornato.

> **Rettifica del 28/08/2026, in giornata.** La prima stesura diceva «IVAO
> **unica** fonte», e OurAirports usciva del tutto. Le prime misure sul campo
> hanno mostrato quanto i dati IVAO siano sporchi, e la scelta è stata corretta
> lo stesso giorno: due fonti, ma **non alla pari** — una comanda, l'altra
> tappa i buchi. Il costo è una colonna `source` e un secondo passaggio all'avvio;
> il guadagno è un catalogo migliore di entrambe le fonti separate.

**Conseguenze.** La colonna delle piste si chiama ora `bearing_mag_deg` e non
più `heading_deg`: IVAO dà la prua **magnetica**, e confonderla con una vera è il
modo più facile di sbagliare il check 10. Le piste di OurAirports arrivano con la
prua **vera** e vengono convertite usando la variazione magnetica dell'aeroporto,
che è un dato di IVAO: le due fonti si aiutano a vicenda. Dove la variazione
manca, la prua resta nulla — meglio nessun numero che un numero che significa
un'altra cosa. Lo schema guadagna sei colonne su `airport_cache` e due su
`runway_cache`, con due script in `db/evoluzioni/`.

## ADR-050 — Il modello XLSX parla la lingua dello schema

**Contesto.** Il modello di authoring (`authoring/Stagione_2027_modello.xlsx`) è
stato scritto **prima** che lo schema si stabilizzasse. Mettendoli a confronto
riga per riga, prima di scrivere l'importatore, sono emerse sei divergenze di
vocabolario e quattro campi senza una casa. Un importatore che traduce fra due
vocabolari che nessuno ha conciliato è il posto perfetto in cui nascondere
errori: `count` che diventa `any_n` funziona finché qualcuno non legge il foglio
e crede che esista anche `points`.

**Decisione.** **Vince lo schema** (ADR-016), e il modello si rigenera per
parlare la sua lingua. Le quattro questioni aperte si chiudono così:

1. **Il completamento a punti non esiste.** Un tour si completa con tutte le leg
   (`all`), con un numero di leg (`any_n`) o a **miglia** (`distance`). Il foglio
   offriva anche `points`: era un'idea mai decisa, e resta fuori.
2. **L'alternato è una regola del tour, non un dato della leg.** La colonna
   `alternate_icao` sparisce dal foglio Leg; al suo posto c'è
   `required_alternate` sul tour, che accende il controllo **GR12** («almeno un
   alternato reale; `ZZZZ` non accettato»). Il regolamento e il check esistono
   già: non serviva una colonna.
3. **Distanza e durata non si scrivono: si calcolano.** Via `min_flight_time_min`
   e `max_flight_time_min` dal foglio Leg. La distanza è la GCD fra i due
   aeroporti, la durata è `taxi + salita/discesa + GCD/TAS + taxi` per ogni
   aeromobile ammesso (§7.1.2): chiederle a chi compila è chiedergli di
   sbagliare, e sono già dichiarate come calcolate per `distance_nm`.
4. **Il foglio Manovre è una tabella di traduzione**, non un vocabolario
   parallelo: `code` è il nome breve che il tour manager scrive nelle leg,
   `type` è **uno dei sei** che il database ammette. Sparisce `detection`, che
   nello schema non ha mai avuto un posto.

Escono dal foglio Stagione anche i parametri che non sono della stagione: il
tetto giornaliero di divisione e il confine del giorno sono **configurazione di
divisione**; scadenza del report e tolleranza dopo un reject sono **colonne del
tour**, ed è lì che si scrivono.

**Una convenzione del formato:** una riga il cui primo campo comincia con `#` è
un commento. Marca la riga di esempio e le note in fondo ai fogli, che prima
l'importatore avrebbe letto come tour da creare — verificato: senza il
marcatore, il modello vuoto produceva ventiquattro tour fatti di note.

**Perché.** Il vocabolario dello schema non è più bello: è **l'unico che il
server sa far rispettare**. Ogni valore che il foglio ammette e il database no è
un errore che si scopre in fondo all'importazione, quando il tour manager ha già
compilato trecento righe.

**Cosa la rimetterebbe in discussione.** Un vincolo di durata *voluto* — «questa
leg non può durare meno di quaranta minuti» — che oggi non esiste: diventerebbe
una `leg_rule` con il suo template, non una colonna. Va detto che si
sovrapporrebbe al controllo sul sim rate, che quel problema lo prende più
direttamente (VERIFICHE E6).

**Conseguenze.** Il modello 2027 è rigenerato. Chi avesse già compilato la
versione precedente trova quattro colonne rinominate (`leg_chaining: free` →
`unlinked`, `completion_mode: count` → `any_n`, `rotation_mode`/`rotation_partial`
→ `rotation_order`/`rotation_atomicity`) e tre sparite. Nessuno l'ha ancora
compilata: è il momento giusto per farlo.

## ADR-051 — L'importazione ha due modalità, e non cancella mai da sola

**Contesto.** ADR-028 aveva deciso il grosso: chiave `(tour, numero di leg)`,
anteprima riga per riga, **rifiuto in blocco se il cambiamento tocca una leg già
volata**. Restava aperta la domanda più scomoda: che cosa fare di quello che sta
nel database e **non** nel file.

**Decisione.** Due modalità, scelte da chi importa, con il default sulla più
timida.

| | Cosa fa con quello che il file non contiene |
|---|---|
| **Integra** *(default)* | niente. Lo mostra nell'anteprima e lo lascia stare |
| **Sostituisci** | il file è la stagione intera, e quello che manca va gestito |

In **Sostituisci**, per una leg che il file non contiene più:

1. se ha dei **PIREP** → l'intera importazione **si rifiuta** (è ADR-028, e vale
   sopra tutto il resto);
2. se il tour è in **bozza** → si **cancella**: nessuno ha mai potuto volarla, e
   il file è la verità;
3. se il tour è **pubblicato** → si **ritira** (`is_active = 0`), con una riga in
   `leg_amendment` che ne registra il prima, il dopo e il motivo.

**Un tour intero che sparisce dal file non si tocca mai**, in nessuna delle due
modalità: si segnala e basta.

**Perché due modalità.** Perché un file parziale è normale — si corregge un tour
per volta — e senza la distinzione, importare un file con **un** tour
cancellerebbe il resto della stagione. È un errore che si fa davvero: un foglio
filtrato, un file vecchio, una copia salvata a metà. Un'importazione che può
distruggere una stagione per distrazione non verrebbe usata, e il piano di F1
poggia sul fatto che la si usi (ADR-028: la correzione di massa passa dal
re-import).

**Perché ritirare e non cancellare.** Lo dice §5.2: dopo la pubblicazione le leg
sono immutabili, e si modificano solo con un amendment motivato. Ma la ragione
vera è che una leg ritirata **resta visibile a un tour manager**, che può
rimetterla o toglierla per davvero; una leg cancellata è una decisione presa da
un file al posto di una persona.

**Perché mai un tour intero.** Un tour che sparisce da un file è quasi sempre un
file sbagliato, non una decisione. E la differenza fra le due cose non si può
leggere da un foglio di calcolo.

**Cosa la rimetterebbe in discussione.** Un uso reale in cui la modalità
Sostituisci risulti sempre quella scelta: vorrebbe dire che il default è
sbagliato, e che i tour manager lavorano a stagione intera e non a tour.

**Conseguenze.** Ogni importazione pretende un **motivo**, perché
`leg_amendment.reason` è `NOT NULL` e non per caso: finisce nella storia della
leg. Il ritiro è **reversibile** — se un import successivo rimette la leg,
`is_active` torna vero — altrimenti sarebbe una porta a senso unico, e
l'idempotenza vale nei due versi o non vale. Serve una schermata che mostri le
righe `Missing` a chi pubblica: senza, il segnale c'è ma non lo vede nessuno.

## ADR-053 — «Da correggere» è un rifiuto dei **dati**, non del volo

**Contesto.** `to_modify` è il terzo esito della validazione, ed era l'unico dei
tre mai progettato: il rilievo B1 chiedeva che cosa il pilota possa modificare,
se il PIREP torni in coda da solo, se abbia una scadenza e chi lo riveda. Sui
dati veri del pannello HQ vale **2 casi su 6.975**. È morto, e si capisce perché:
premerlo apriva un lavoro senza via di ritorno, mentre rigettare chiudeva la
pratica. Il template 124 di HQ dice che cosa serviva davvero — «rimanda il pirep
con i dati corretti (verifica callsign, orari, data)».

**Decisione.** `to_modify` è un **rifiuto dei dati, non del volo**: separa «hai
volato male» da «hai scritto male». Tutto il resto discende da questa frase.

1. **Non tocca il fascicolo disciplinare.** La riga che scrive ha severità
   `info`, che per definizione non conta verso nessuna soglia e non pesa sulla
   recidiva. Serve a rendere contabile *quante volte chiediamo di correggere, e
   per cosa* — che è un difetto del **modulo**, non del pilota. Se invece pesasse,
   il validatore tornerebbe a rigettare, che è esattamente come è morto.
2. **Non consuma il termine dei sette giorni.** Il termine della correzione parte
   dalla richiesta, non dal volo — e non poteva essere altrimenti: la latenza di
   validazione **misurata** è di cinque giorni in media, fino a 13,6
   (`data/hq/statistiche_tour.md`). Legare la correzione al termine di riporto
   l'avrebbe resa impossibile prima ancora di cominciare.
3. **Si corregge lo stesso PIREP, non se ne apre un altro** — e non è una scelta
   di comodo: `open_key` include `to_modify`, quindi il server rifiuta un secondo
   PIREP aperto sulla stessa `(pilota, leg)`. Lo schema aveva già deciso.
4. **La correzione rientra dalla cima**, `to_modify → submitted`, e da lì
   ripercorre la pipeline: nuova validazione automatica, poi la coda. Nessuna
   scorciatoia dedicata da mantenere.
5. **Torna nella coda comune**, non a chi l'aveva rimandato. Riservarla al
   validatore originale ricrea sette code personali che si fermano quando uno è
   in ferie; il contesto viaggia già con `pirep_transition`, che nessuno
   sovrascrive.
6. **La leg sbagliata non si corregge così**: si ritira il PIREP e si riporta
   sulla leg giusta. `withdrawn` libera la sessione del tracker, ed è il caso per
   cui `claim_key` era stato scritto in quel modo.
7. **Ha una scadenza**: `modify_deadline_days`, default **7**, parametro di
   divisione sovrascrivibile dal tour (ADR-027). Sette perché è il numero che il
   pilota ha già in testa: non se ne introduce un secondo.

**Alla scadenza il PIREP si chiude come `withdrawn`** (Carmine, 29/08/2026). Non
è la macchina che rigetta un volo — ADR-035 lo vieta, e giustamente: è la
macchina che chiude una richiesta rimasta senza risposta. La differenza non è
sofistica, si vede nel fascicolo: `withdrawn` non lascia niente, un rigetto sì.
Le alternative erano rimandarlo in coda perché lo rigetti una persona — cioè
spendere tempo di staff proprio sul caso in cui il pilota ha rinunciato — oppure
lasciarlo lì, che è il difetto che B1 denuncia.

**Quello che non serve, ed è la parte migliore.** Nessuna colonna nuova: la
scadenza è `decided_at + modify_deadline_days`, e `decided_at` la scrive già la
decisione. Niente evoluzione dello schema, niente invariante nuovo. Serve invece
**una cosa nuova di macchina** — un lavoro periodico che porta a `withdrawn` i
`to_modify` scaduti — e vale per lui la regola dell'archivio ATC: un lavoro
periodico di cui non si sa se gira è peggio di uno che non c'è.

**E la mail parte subito.** Vale qui la stessa accortezza di §7.2.2: un termine
ha senso solo se misura *quando il pilota poteva sapere*. Se la notifica arriva
tardi, il termine misura quando ce ne siamo ricordati.

**Cosa la rimetterebbe in discussione.** Se dopo una stagione i `to_modify`
restassero sotto l'**1% dei rigetti**, l'esito è ancora morto e va **tolto**
invece che mantenuto: il costo non è la colonna, è la terza scelta davanti al
validatore ventimila volte l'anno. Il numero si legge da `pirep_transition`
senza doverlo raccogliere apposta.

**Il rischio da sorvegliare.** Il ping-pong: rimandare due volte per due difetti
che si potevano dire insieme. Nessun tetto rigido — sarebbe una regola contro un
problema che non sappiamo ancora se esiste — ma il cockpit mostra quante volte
quel PIREP è già stato rimandato, e i giri sono contabili.

---

## Decisioni ancora aperte

Delle quattro aperte il 27/08/2026, **nessuna**: sono ADR-028, 029, 030 e 031.
Chiuse anche le tre verifiche che restavano:

- ~~E7 — che il Plesk della divisione raggiunga `api.ivao.aero`~~ → **chiusa il
  28/08/2026: sì, via API v2** (`api.ivao.aero/docs`). ADR-029 regge.
- ~~Il numero vero delle leg italiane~~ → **estratto il 28/08/2026**: ~20.000
  validazioni l'anno, ~1.700 ore. La §1 della proposta ora poggia su misure
  (`data/hq/statistiche_tour.md`).
- ~~Se il puro sorvolo dell'Italia valga per l'Online Day~~ → **chiuso il
  28/08/2026: no.** Servono **partenza o arrivo in territorio**. Vedi ADR-035.

**Se n'è aperta una nuova il 29/08/2026**, e non è una decisione ma una cosa da
sapere: **come si chiedono all'API le sessioni del tracker di un pilota**
(verifica **E9** in [`VERIFICHE.md`](./VERIFICHE.md)). Tre forme provate contro
l'API vera, tre esiti e nessuno utile. Blocca l'**intake** di F2 — la proposta
automatica del volo di §7.2 — e nient'altro: la coda, la decisione e il feedback
non ci passano.
