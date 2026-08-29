# IVAO Division Tour System — Documento di Architettura

> Sistema **divisionale** di gestione tour per IVAO: authoring dei tour, gestione leg ed
> eventi, intake e validazione dei PIREP, dossier pilota strutturato, motore di eleggibilità
> award, integrazione nativa con il *Tours Validator Instrument*.
>
> Versione documento: **1.9 (design)** — 27/08/2026
> Stack target: **ASP.NET Core / .NET 10**, **MariaDB**, hosting **Plesk Linux**

> **Questo documento non si dà da leggere a nessuno.** È il progetto tecnico, e
> a 160 KB serve come riferimento, non come lettura. Chi arriva adesso parte da
> uno degli altri due:
> · [`PROPOSTA.md`](./PROPOSTA.md) — 5 pagine per la direzione: il problema in
>   numeri, cosa costa, cosa chiediamo.
> · [`ADR.md`](./ADR.md) — il registro delle decisioni: perché si è scelto così,
>   e cosa rimetterebbe in discussione ciascuna scelta.
> Lo schema dati non è qui ma in [`db/schema.sql`](../db/schema.sql), che è
> eseguibile; quando diverge da questo documento, **vince il file**.

> **Novità della 1.9** — corrette le **26 contraddizioni** della sezione A di
> [`REVISIONE.md`](./REVISIONE.md) (numerazione dei check, conteggi, modello award, stati, rimandi,
> terminologia) · **§6.2 non elenca più le tabelle**: lo schema è ora
> [`db/schema.sql`](../db/schema.sql), eseguibile e verificato su MariaDB, con
> [`db/invarianti.test.sql`](../db/invarianti.test.sql) a provarne le regole.
>
> *Novità della 1.8* — verificato che **l'infrastruttura non ospita Python**: §8.3 non dice più
> «nessuna duplicazione di logica» (era falso) ma descrive le tre contromisure — server
> autoritativo, corpus di conformità in CI sui 39 log reali, riscrittura per frequenza. F3a
> spezzata in gruppo leggero (2 sett) e gruppo pesante rinviabile.
>
> *Novità della 1.7* — §1.1 chiarito: l'autonomia dei tour divisionali da HQ è **verificata**,
> non assunta; il sistema gira su **VM dell'infrastruttura IVAO** al dominio
> `tours.it.ivao.aero`, quindi **il titolare del trattamento resta IVAO** (§11.2). Aggiunto il
> rischio «credenziali nominali invece che di ruolo».
>
> *Novità della 1.6* — §7.2.3 **il PIREP diventa un modulo strutturato** (campi SID/STAR/IAP,
> ATC contattati, disconnessioni, esenzioni), generato dal ruleset e precompilato dal tracker:
> `PROC_NOT_DECLARED` e `comment_field_for_procedures` spariscono · §7.2.4 le **esenzioni hanno
> un perimetro dichiarato** · §7.1.4 **manovre obbligatorie di leg** (touch-and-go, riattaccata,
> pista, circuiti) con l'ammissione esplicita che il *tipo* di avvicinamento non è verificabile.
>
> *Novità della 1.5* — la correzione di un esito Online Day contestato **non è mai
> automatica**: il ricalcolo produce solo una nuova evidenza, l'esito lo decide **un validatore
> a mano**, con lo stesso lease della coda di validazione (§7.5.5, §11.4). Aggiunto il documento
> [`RULESET_PROPOSTA_IT.md`](./RULESET_PROPOSTA_IT.md).
>
> *Novità della 1.4* — §11.4 **nessuna deroga individuale**, garantita dall'assenza del
> meccanismo e non dalla fermezza di chi risponde; distinzione fra *correggere un'evidenza* e
> *piegare una regola*; conseguenze: parametri generosi, `warn` prima di `block`, revisione a
> fine stagione. Ripulita la parola «deroga» dal resto del documento, dove indicava una
> specializzazione di configurazione.
>
> *Novità della 1.3* — §7.2.2 **politica sui reject**: nessuna cascata, le leg volate prima
> della decisione (più tolleranza) restano ammissibili; principio esplicito «la progressione si
> sblocca sul **riportato**, il completamento sull'**accettato**» · limite giornaliero **misto**,
> per tour *e* complessivo di divisione, con avviso preventivo invece di blocco a sorpresa.
>
> *Novità della 1.2* — **limiti giornalieri** (§5.2): il tetto di leg al giorno affiancato da
> un'estensione per la rotazione aperta in giornata, formulata come via di fuga e non come vincolo;
> nuovo **check 18**, livello A.
>
> *Novità della 1.1* — **rotazioni e hub** come secondo livello sopra ordine e concatenamento
> (§5.2): gruppi di leg con ordine, atomicità e ancoraggio a una base, verificati anche in
> authoring · **cambio di raccomandazione sullo stack**: si resta su **Blazor**, coerenti con
> `atc.it.ivao.aero` che gira già così su questo Plesk; di Atmosphere si usano i **soli token**
> (§9.7.2).
>
> *Novità della 1.0* — nuova **§9.7: Atmosphere**, il design system ufficiale IVAO: i token di
> marca (`@ivao/atmosphere-brand`) vestono tutto il sito. Licenza LGPL e identità divisionale
> come asset di configurazione. *(La conclusione della 1.0 sullo stack front-end è stata
> rivista nella 1.1.)*
>
> *Novità della 0.9* — **ordine** e **concatenamento** delle leg diventano due impostazioni
> indipendenti del tour (§5.2) · il ruleset guadagna una mappa **`checks`** per abilitare,
> disabilitare e ri-graduare ogni singolo check, perché non tutte le divisioni usano Eurocontrol
> · nuova **Appendice C**: le regole dei dodici tour italiani 2026 messe a confronto, come base
> per la discussione.
>
> *Novità della 0.8* — **correzione**: l'apertura del piano IFR avviene su un punto scritto
> nel campo rotta e **non è visibile dalla traccia**, quindi `rule_change_within` è livello **B**,
> non A; introdotta la variante `rule_change_at_point` (livello A, confronto di stringhe) e la
> regola generale che separa i livelli (§8.2). · §10 **nessuna API anonima**: il catalogo
> pubblico è HTML server-side, i ruleset passano da `/api/sync/*` con token personale
> revocabile, due proiezioni distinte del ruleset (pubblicabile vs con le tolleranze).
>
> *Novità della 0.7* — §3 principi rivisti (reason code **più** testo libero; al pilota si
> dice *cosa*, mai *quanto*; le soglie suggeriscono) · §4.1 ruoli derivati dalle **cariche IVAO**
> (`IT-DIR`/`IT-ADIR`/`IT-FOC`/`IT-FOAC` → admin, `IT-FOAx` → tour manager, validatori solo fra
> lo staff) · §7.1.1–7.1.3 ruleset ereditato, flotta di default con stima tempi, **regole
> personalizzate di leg** (incluso «apri l'IFR entro X NM da…») · §7.2.1 **prefill SimBrief** al
> posto del rimando a Eurocontrol · §7.3 eventi anche per ATC, con award separati · §7.4.1 award
> presi dall'**API IVAO**, soglie configurabili · §7.5.4 ciclo OD **biennale** · §7.5.5 fallback
> manuale e contestazioni · §7.7 **migrazione dei punti** OD ed eventi · §9.5 **si forka**, niente
> multi-tenancy · §9.6 lingue (EN sempre + quelle divisionali) · .NET 10 e MariaDB 11.4.10
> confermati · dominio `tours.it.ivao.aero`.
>
> *Novità della 0.6* — §7.5.6 il **territorio divisionale si deriva dalle shape dei settori
> ATC** di IVAO (`regionMap` da `/ATCPositions` e `/subcenters`), non da file geografici: una
> riga di configurazione per divisione, cache condivisa con il check 12.
>
> *Novità della 0.5* — §7.5.1 l'ammissibilità OD è per **evento di aggancio** (decollo *o*
> atterraggio dentro la finestra e in territorio), non per finestra allargata: i buffer
> diventano `spill_*` facoltativi e per l'Italia sono `null`. Aggiunto `require_completed_flight`
> e `min_ground_minutes` configurabile (IT 3, altre 5).
>
> *Novità della 0.4* — §7.5.1 regola OD **interamente parametrica** (schedule in ora locale
> + fuso con gestione dell'ora legale, politiche di ammissibilità alternative, vincolo
> territoriale per prefisso ICAO *oppure* presenza al suolo, guardia anti-incidente) ·
> definizione unica di **atterraggio valido**, riusata da `NO_LANDING`.
>
> *Novità della 0.3* — §8 riscritta: **livelli di validazione**, gran parte dei check gira
> sul server senza navdata, così una divisione che forka il progetto ha validazione automatica
> senza installare nulla · §8.4.1 **cache IFPS ridimensionata** (le restrizioni cambiano a
> ogni ciclo AIRAC e per giorno/ora: la chiave va estesa e il guadagno è modesto) · §7.5
> Online Day riscritto con le regole reali (finestra estesa, vincolo territoriale, posizioni
> ATC, un solo punto, preferenza permanente valida dall'occorrenza successiva) · §7.2 regola
> dei 7 giorni · §9.4 profili di deployment.
>
> *Novità della 0.2* — intake con proposta automatica del volo · lease e concorrenza in
> validazione · vincolo Eurocontrol · ruleset serviti dal sito · rimosso il pre-flight checker.

---

## Indice

1. [Obiettivo e perimetro](#1-obiettivo-e-perimetro)
2. [Analisi del sistema attuale (as-is)](#2-analisi-del-sistema-attuale-as-is)
3. [Principi di design](#3-principi-di-design)
4. [Attori, ruoli e permessi](#4-attori-ruoli-e-permessi)
5. [Modello di dominio](#5-modello-di-dominio)
6. [Schema dati (MariaDB)](#6-schema-dati-mariadb)
7. [Flussi funzionali](#7-flussi-funzionali)
8. [Il motore di validazione](#8-il-motore-di-validazione)
9. [Architettura tecnica](#9-architettura-tecnica)
10. [Contratto API](#10-contratto-api)
11. [Sicurezza, privacy e conformità](#11-sicurezza-privacy-e-conformità)
12. [Piano di realizzazione a fasi](#12-piano-di-realizzazione-a-fasi)
13. [Rischi e questioni aperte](#13-rischi-e-questioni-aperte)
14. [Appendici](#14-appendici)

---

## 1. Obiettivo e perimetro

### 1.1 Cosa costruiamo

Un'applicazione web **divisionale** — installabile da IVAO Italy e da qualunque altra
divisione — che copre l'intero ciclo di vita dei **tour divisionali**, dalla loro
progettazione alla consegna degli award, con un livello di automazione che oggi non esiste.

I tour divisionali su IVAO sono **separati e gestiti separatamente** rispetto ai tour HQ. Non è
un'ipotesi di lavoro: è la struttura organizzativa di IVAO, ed è verificata. Il sistema **non**
sostituisce `tours.th.ivao.aero` per i tour HQ, ma diventa lo strumento della divisione per i
propri — ed è questo che lo rende realizzabile senza dipendere dal Tours Department centrale.

**Dove gira, e di chi sono i dati.** Il sistema è ospitato su una **VM dell'infrastruttura
IVAO**, al dominio `tours.it.ivao.aero`. Ne discende un punto che va messo per iscritto perché
condiziona tutto il capitolo 11: **il titolare del trattamento dei dati personali resta IVAO**,
come oggi. Il progetto non sposta la responsabilità sui dati dei membri fuori
dall'organizzazione, né su una persona: cambia lo strumento con cui la divisione li tratta, non
chi ne risponde.

### 1.2 I requisiti guida

| # | Requisito | Traduzione progettuale |
|---|---|---|
| R1 | Creare i tour dell'anno successivo direttamente nel tool | Concetto di **stagione** clonabile, **import XLSX riconciliante** + form di modifica della singola leg (ADR-028), workflow bozza → revisione → pubblicazione programmata |
| R2 | Semplificare la gestione di leg, eventi e award | Modello dati esplicito per le tre entità, con relazioni e non con testo libero |
| R3 | Collegarsi al validatore automatico esistente | Il validatore diventa un **agent** del sistema: riceve job, restituisce report strutturati; le regole del tour vivono sul sito e da lì raggiungono il validatore (§8.6) |
| R4 | Il pilota non ricopia i dati del volo | Su tour ed eventi il sistema **propone** il volo che ritiene corrispondente, preso dal tracker IVAO (§7.2) |
| R5 | Online Day settimanale senza lavoro manuale | Ricorrenza + opt-in + verifica automatica dei minuti + **punto assegnato in automatico**, con notifica all'assegnatario al superamento delle soglie (§7.5) |
| R6 | Un solo validatore per volta su una leg | **Lease applicativo** con TTL, heartbeat e concorrenza ottimistica sulla decisione (§7.6) |
| R7 | Riusabile da altre divisioni | Si **forka**: istanza propria, VM propria, dominio proprio; tutto ciò che è divisionale è configurazione (§9.5) |
| R8 | Chi ha punti non riparte da zero | Migrazione di Online Day e award eventi verso un registro punti unico (§7.7) |

### 1.3 Fuori perimetro (per ora)

- Assegnazione automatica degli award: **non è possibile** per policy IVAO. Il sistema si
  ferma alla *proposta* e alla *notifica via mail* all'assegnatario.
- Sostituzione del tracker IVAO: i dati di volo restano quelli dell'API v2.
- **Validazione preventiva della rotta per il pilota**: è compito suo, e SimBrief e IFPUV
  offrono già gli strumenti. Il sito non li duplica né genera traffico verso Eurocontrol.
- Gestione dei tour HQ.

---

## 2. Analisi del sistema attuale (as-is)

Rilevata dal back-office `tours.th.ivao.aero/admin` (v1.0 BETA, PHP) e da una pagina di
validazione reale salvata in `Ui-test/`.

### 2.1 Funzioni presenti

```
Tour System            Tour-Administration        Award-Reporting            System-Administration
├─ Tour overview       ├─ Add tour                ├─ Add reporting for award ├─ Edit general tour rules
├─ Validation          ├─ Edit tour               └─ Edit reporting f. award ├─ Add/edit validation comments
├─ Statistics          └─ Add/modify legs                                    └─ Add/edit tour categories
├─ Search tour user
├─ Lookup PIREP
├─ Validator Statistics
└─ Tour-Expert Statistics
```

La pagina di validazione di un leg mostra: anagrafica pilota (VID, nome, **e-mail in chiaro**),
tour e numero leg, `User-Info (internal use only!)`, dati del report (data volo, callsign,
TOF/LDG dichiarati *vs* tracker, rotta, FPL grezzo), storico dei leg del tour, e infine una
`textarea` (`valicomment`) con tre pulsanti: **Accept leg / To be modified / Reject leg**.

### 2.2 I difetti strutturali

**a) Il campo `User-Info` è il peccato originale.**
È un **unico campo di testo libero append-only** in cui, anno dopo anno, i validatori
scrivono a mano righe come:

```
22/05 Semicircular levels + IFPS, Reject (ITY) - AP
15/09 Semicircular levels, last Warning (IFRprop) - AP
ALREADY AWARDED AS: BRONZE, SILVER, GOLD, PLATINUM (Awarded by AP 20/02/2024)
PILOT SUPPORT AWARD TOTAL: 0 + 78 + 0,0 = 78,0 points (Updated by AP 12/04/2024)
```

Su un singolo pilota può arrivare a **oltre 80 righe** su 4 anni. Da qui discende quasi tutto
il resto: niente conteggio automatico dei warning, niente "prossima infrazione = reject"
mostrato al validatore, niente statistiche per motivo, niente storico degli award se non
come frase scritta a mano, nessuna possibilità di ricerca o esportazione, e un problema di
tutela dei dati personali (giudizi soggettivi, anche coloriti, su persone identificabili,
conservati a tempo indeterminato).

**b) Creare i tour dell'anno dopo è lavoro manuale puro.** Nessuna clonazione, nessun import,
nessuna validazione in fase di scrittura: 30 leg = 30 form compilate a mano, con gli errori
di battitura che si scoprono quando un pilota ci sbatte contro.

**c) Gli eventi non esistono come entità.** Non c'è modo di dire "questa leg vale solo durante
l'evento X" o "in questo weekend i punti sono doppi".

**d) Gli award vivono nel testo libero.** Nessuna nozione di criterio, di eleggibilità, di
stato "proposto / assegnato".

**e) La validazione non ha coda gestita.** Nell'esempio reale un solo pilota ha **20 leg
`Pending`** accumulate: nessuna assegnazione a un validatore, nessuna priorità, nessun SLA.

**f) Il validatore automatico è agganciato con lo scotch.** L'app locale prende i dati con un
**bookmarklet** che fa scraping del DOM della pagina admin. Funziona, ma si rompe al primo
restyle e non può essere reso un flusso di squadra.

**g) Le cause di reject sono ripetitive e prevenibili.** Nel log reale dominano IFPS,
livelli semicircolari, max 250 kt, SID/STAR errate, regola dei 3 minuti: tutte cose
verificabili **prima** del volo, o **subito dopo** in automatico.

---

## 3. Principi di design

1. **Giudizi codificati, più testo libero per lo straordinario.** Ogni decisione porta almeno
   un **reason code** dall'elenco configurabile della divisione — è ciò che rende possibili
   statistiche, conteggi e recidività. Accanto resta sempre una **nota libera**, perché i casi
   fuori schema esistono e schiacciarli in un codice sarebbe peggio del testo libero di oggi.
   La differenza con il sistema attuale non è "niente testo", è che il testo **non è più
   l'unico posto dove sta l'informazione**.
2. **Al pilota si dice *cosa*, mai *quanto*.** Il feedback elenca gli errori commessi su quel
   volo. I contatori — quanti warning ha accumulato, quanto manca al reject — sono **dati di
   staff** e non compaiono mai né nel messaggio né nel portale pilota. È una regola di
   prodotto, non un dettaglio di UI: va rispettata dal generatore di feedback, dalle API
   pubbliche e dalle classifiche.
3. **Un solo ruleset, due consumatori.** Le regole di un tour sono definite una volta sola e
   servite sia alla UI sia al validatore, con **versionamento**: un report sa sempre con quale
   versione delle regole è stato prodotto ed è quindi riproducibile.
4. **Le regole cambiano meno dei tour.** I tour si rifanno ogni anno, ma le regole generali e
   buona parte di quelle specifiche restano identiche. Perciò clonando una stagione i tour
   **puntano** al ruleset esistente invece di copiarlo: si modifica la regola divisionale una
   volta e vale per tutti, e si specializza solo dove serve davvero.
5. **La macchina prima dell'uomo.** Quando un validatore apre un leg, i check sono già stati
   eseguiti, la mappa è già disegnata e la bozza di feedback è già scritta. Il compito umano è
   *decidere*, non *raccogliere dati*.
6. **Le soglie suggeriscono, non decidono.** Il sistema dice «questo sarebbe il terzo warning,
   la soglia è tre»; **non** trasforma automaticamente il warning in reject. Il validatore
   resta libero di non escalare, motivando — e la deviazione viene registrata.
7. **La latenza di validazione non ferma il pilota.** La progressione si sblocca sul PIREP
   **riportato**, non su quello accettato, e un reject apre un buco da colmare invece di far
   cadere le leg volate nel frattempo (§7.2.2). Il **completamento** del tour e gli award, quelli
   sì, richiedono l'accettazione: la coda di validazione non deve rallentare chi vola, ma
   nemmeno regalare riconoscimenti non guadagnati.
8. **Il pilota non ricopia dati che la macchina già conosce.** Chi invia un report dichiara
   *quale* leg ha volato; callsign, orari, rotta e piano di volo li recupera il sistema dal
   tracker e glieli propone.
9. **Automatizzare fino al muro normativo.** Gli award non si assegnano da soli: il sistema
   calcola l'eleggibilità, prepara le evidenze, manda la mail, traccia lo stato. L'ultimo
   clic resta umano.
10. **Un'istanza, una divisione.** Il progetto si **forka**: ogni divisione se lo mette sulla
   propria VM, al proprio indirizzo, con i propri dati. Niente multi-tenancy a runtime — e
   quindi niente filtri di sicurezza da sbagliare. L'identità della divisione è
   configurazione (vedi §9.5).
11. **Multilingue, con l'inglese come base.** L'**inglese è sempre presente** ed è il fallback
    di ogni contenuto; ogni divisione aggiunge le lingue che le servono — l'Italia italiano,
    la Svizzera francese e tedesco. Vale sia per l'interfaccia (risorse .NET) sia per i
    contenuti (tabelle di traduzione).
12. **Nessuna deroga individuale.** Le regole valgono per tutti, sempre. Il sistema non deve
    *avere* il meccanismo per applicare a una persona una regola diversa: correggere un dato
    sbagliato è legittimo e tracciato, piegare una regola per qualcuno non è previsto e non
    esiste come funzione (§11.4).
13. **Tutto è audit.** Nessuna cancellazione fisica, ogni cambio di stato ha autore e
    timestamp. È l'unico modo per gestire i ricorsi dei piloti.

---

## 4. Attori, ruoli e permessi

| Ruolo | Chi | Può |
|---|---|---|
| **Pilota** | Qualunque membro IVAO | Vedere i tour, inviare/consultare PIREP confermando il volo proposto dal sistema, partecipare a Online Day ed eventi, vedere il proprio storico (**senza contatori**) e i propri award |
| **Controllore** | Membro ATC | Partecipare all'Online Day e **agli eventi** nel ruolo ATC, e vederne gli esiti |
| **Validatore** | Membro dello **staff di divisione** (`IT-…`), designato | Prendere in carico i PIREP, vedere il report, decidere Accept / To modify / Reject, annotare il dossier |
| **Tour Manager** | Staff FOD di divisione | Tutto del validatore + creare, modificare e pubblicare tour, leg, eventi, ruleset, soglie award; gestire la coda |
| **Award Officer** | Chi cura le proposte award | Coda proposte, generazione e invio delle mail, marcatura «assegnato» |
| **Division Admin** | Direzione di divisione | Tutti i ruoli subordinati + ruoli, impostazioni, template mail, reason code, lingue, retention |
| **Agent** | Il validatore automatico | Solo API macchina: prendere job, restituire report |

### 4.1 I ruoli si derivano dalle cariche IVAO

L'API IVAO restituisce, fra i dati pubblici dell'utente, le sue **staff positions** oltre a
divisione, rating e ore. Il sistema le legge al login e le mappa sui ruoli tramite una tabella
di regole **configurabile per divisione** — così un'altra divisione cambia i codici e non tocca
il codice sorgente:

```jsonc
"role_mapping": [
  { "match": ["IT-DIR", "IT-ADIR", "IT-FOC", "IT-FOAC"], "role": "division_admin" },
  { "match_pattern": "IT-FOA\\d+",                        "role": "tour_manager" },
  { "eligible_for_manual_grant": "IT-.*",                 "role": "validator" }
]
```

Tre regole di comportamento:

- **Division Admin implica tutti i ruoli subordinati.** `IT-DIR`, `IT-ADIR`, `IT-FOC`,
  `IT-FOAC` hanno tutto.
- **Tour Manager per appartenenza al FOD**: chiunque abbia una carica `IT-FOAx` lo diventa
  automaticamente, senza che qualcuno debba assegnarglielo a mano.
- **Il validatore si sceglie, ma solo fra lo staff**: la nomina è manuale, e la lista dei
  candidati è ristretta a chi ha una carica `IT-…`. Un pilota qualsiasi non può essere
  designato validatore nemmeno per errore.

Le cariche si aggiornano a ogni login e con un job periodico: chi lascia lo staff perde il
ruolo da solo, senza revoche dimenticate. Restano possibili **assegnazioni manuali** — per i
casi che le cariche non coprono, come l'autore del sistema — con scadenza e motivo, tracciate
nell'audit log.

### 4.2 Autenticazione

**IVAO OAuth 2.0 / OpenID Connect**, authorization code + PKCE: nessuna password locale, il VID
è l'identità. Gli scope necessari sono `openid profile email`; per la parte tracker il sistema
usa in aggiunta un'applicazione `client_credentials` con `tracker` e `flight_plans:read`, come
già fa il validatore.

> Non esiste ancora un esempio ufficiale in C#: il repository
> [`ivaoaero/OAuth-samples`](https://github.com/ivaoaero/OAuth-samples) ha ReactJS, PHP,
> Laravel e Moodle. La configurazione OIDC si legge da
> `https://api.ivao.aero/.well-known/openid-configuration` e si dà in pasto al middleware
> `AddOpenIdConnect` di ASP.NET Core, che fa il resto da solo. Contribuire il sample C# a
> quel repo, una volta scritto, costa poco e fa guadagnare credito con web@ivao.aero.

---

## 5. Modello di dominio

### 5.1 Mappa delle entità

```
Division
 ├── Season (2026, 2027, …)          ← contenitore di pianificazione
 │    └── Tour  ──── TourCategory ──── TourHub
 │         ├── TourTranslation (it/en/…)
 │         ├── Rotation  ──► PilotRotationState
 │         ├── Leg (1..N)
 │         │    ├── LegAircraft · LegCallsignRule · LegRule · LegManoeuvre
 │         │    └── ▸ Event (opzionale)
 │         ├── TourDefaultFleet ──── AircraftPerformance
 │         └── Ruleset ──────────────► consumato dal Validator Agent
 │
 ├── Event (local | external) ──► EventParticipation (PILOT / ATC, separati)
 │
 ├── RecurringActivity (Online Day)
 │    ├── ActivityCycle (biennale)
 │    ├── ActivityOccurrence ──► ActivityParticipation
 │    └── MemberActivityPref (riporto automatico)
 │
 ├── Pirep
 │    ├── PirepSession (aggancio tracker) · PirepFlight (FPL e rotta)
 │    ├── PirepProcedure · PirepDisconnection · PirepAtcContact · PirepExemption
 │    ├──► ValidationJob ──► ValidationReport ──► ValidationFinding ──► ReasonCode
 │    └── decisione ──► PilotRecord (dossier strutturato)
 │
 ├── PilotTourProgress · PilotLegState        (proiezioni)
 │
 ├── AwardCatalog ──► AwardLink ──► AwardProposal ──► Outbox
 ├── PointsLedger (OD, eventi, tour, import legacy)
 │
 └── AuditLog · ValidatorAgent · IfpsCache · AtcSectorShape · AtcSessionArchive
     AirportCache · OutboxMessage
```

> La mappa è **generata dallo schema**, non mantenuta a mano: la fonte è
> [`db/schema.sql`](../db/schema.sql).

### 5.2 Le entità che cambiano tutto

#### Season (stagione)
Contenitore annuale. È **l'unità di clonazione**: "crea la stagione 2027 da 2026" produce
copie in bozza dei tour selezionati, con date traslate di un anno e allineate al giorno della
settimana. Stati: `planning → published → archived`.

**Un tour può però attraversarne due** (ADR-039): *ITA Long Haul 2026/2027* è un tour solo.
`tour.end_season_id` dice fin dove compare nei cataloghi; la stagione di inizio resta quella che
lo possiede. Ne segue che **la vita di un tour si legge dalle sue date, non dalla stagione** — e
che una stagione **non si archivia** finché un tour multistagionale nato lì è ancora in corso.
È l'unica cosa che il database non può imporre da solo, e va nel workflow di chiusura.

#### Tour
Identità, periodo, categoria, stato del ciclo editoriale
(`draft → review → scheduled → published → running → closed → archived`) e **tre impostazioni
indipendenti** che ne definiscono la forma:

| Impostazione | Valori | Che cosa governa |
|---|---|---|
| **Ordine** | `sequential` · `free` | Se le leg vanno volate **in ordine**. Sequenziale = la leg *n+1* si sblocca quando la *n* è stata **riportata** (non accettata, §3.7); libero = si vola quello che si vuole |
| **Concatenamento** | `linked` · `unlinked` | Se l'arrivo della leg *n* deve essere la partenza della leg *n+1*. È un vincolo **geografico**, non temporale |
| **Completamento** | `all` · `any_n` (+ `required_legs`) | Quante leg servono per considerare il tour finito |

**Sono assi ortogonali, e tutte le combinazioni hanno senso**: un giro classico è
`sequential + linked`; un tour tematico con ordine imposto ma tratte scollegate è
`sequential + unlinked`; una catena geografica che si può percorrere partendo da dove si vuole è
`free + linked`; una collezione di tratte indipendenti è `free + unlinked`.

A queste si aggiunge un **secondo livello** — le rotazioni e gli hub — descritto qui sotto, e un
livello **sopra**: i subtour.

#### Subtour (ADR-032)

Un tour può essere composto da **subtour**: il *Lowcost Tour* contiene *Ryanair*, *EasyJet* e
così via. Il pilota ne inizia quanti ne vuole, indipendentemente l'uno dall'altro, e per l'award
del tour ne deve completare **n**, non necessariamente tutti.

**Un subtour non è una nuova entità: è un tour con un padre.** `tour.kind` vale
`standalone` · `container` · `subtour`, e `parent_tour_id` punta al contenitore. Ne segue che un
subtour ha già, senza scrivere una riga, tutto ciò che ha un tour: leg proprie, ordine,
concatenamento, completamento `all`/`any_n`, rotazioni, hub, ruleset, iscrizione, progresso,
regolamento tradotto. E «si iniziano in modo indipendente» è esattamente il comportamento che
due tour hanno già oggi.

Le regole, tutte imposte dal database (`db/invarianti.test.sql`, casi 13-25):

| Regola | Come è imposta |
|---|---|
| La profondità è **esattamente uno**: niente subtour di subtour | FK composita `(parent_tour_id, parent_kind) → tour(id, kind)` con `parent_kind` generata a `'container'` |
| Un contenitore **non ha leg proprie** | `leg.tour_kind` ∈ {`standalone`,`subtour`} + FK composita verso `tour(id, kind)` |
| L'award sta sul contenitore o sul tour singolo, **mai sul subtour** | `award_link.tour_kind` ∈ {`standalone`,`container`} + FK composita |
| Ci si iscrive al subtour, **non al contenitore** | `tour_enrolment.tour_kind` ∈ {`standalone`,`subtour`} + FK composita |
| Un contenitore ha sempre un **n esplicito** (`required_subtours`), ed è sempre `any_n` | CHECK: `(kind='container') = (required_subtours IS NOT NULL)` |
| Un contenitore non ha tetti, hub o conteggi di leg propri | CHECK: per un contenitore `daily_limits_json`, `required_legs`, `rotation_order` sono NULL e gli hub spenti |

Ciò che il database **non** può imporre e resta al *workflow* di pubblicazione: che un
contenitore abbia almeno due figli, che `required_subtours` non superi il numero dei figli, e
che le date dei subtour stiano dentro quelle del padre.

**Statistiche e cataloghi** si aggregano al padre con `COALESCE(parent_tour_id, id)`: nel
catalogo il *Lowcost* è una scheda sola con i suoi subtour dentro, non cinque tour affiancati.
Il **ruleset** si risolve leg → subtour → contenitore → divisione.

Le due impostazioni agiscono in **momenti diversi**, ed è importante non confonderle:

- **`linked` è prima di tutto un vincolo di authoring**: nell'editor la validazione in scrittura
  pretende `arr[n] == dep[n+1]` e segnala la catena spezzata mentre si scrive, non sei mesi dopo
  quando un pilota ci sbatte contro. In validazione serve poi a segnalare il caso in cui un
  pilota è ripartito da un aeroporto diverso da quello dove era atterrato.
- **`sequential` è un vincolo di progressione**: governa quali leg il pilota vede sbloccate e se
  un PIREP fuori ordine è accettabile. Non dice nulla su dove si parte.

Dopo la pubblicazione le leg diventano **immutabili**: si modificano solo tramite *amendment*
registrato, con motivo, perché i piloti stanno già volando su quei dati.

#### Rotazioni: il secondo livello della struttura

Ordine e concatenamento descrivono una **sequenza piatta**. Ma un tour di linea non è una
sequenza piatta: è fatto di **rotazioni**, cioè gruppi di voli che un pilota compie in una
giornata, tipicamente partendo da una base e tornandoci. Modellarle non aggiunge altre
combinazioni alle quattro di prima — aggiunge un **livello sopra**, ed è per questo che il
modello resta gestibile.

```
Tour «Airline Tour — NEOS»          hub: LIMC, LIPZ
 ├── Rotazione 1   LIMC → LEPA → LIMC              (giornata tipo)
 ├── Rotazione 2   LIPZ → LGIR → LIPZ
 └── Rotazione 3   LIMC → HER  → LIMC
```

Ogni leg appartiene **a una rotazione o a nessuna** (le leg libere restano possibili, per i tour
che non usano questa struttura). Sulla struttura agiscono tre parametri:

| Parametro | Valori | Significato |
|---|---|---|
| **Ordine fra rotazioni** | `sequential` · `free` | Le rotazioni si affrontano in ordine, oppure si sceglie da quale partire |
| **Atomicità** | `exclusive` · `interleaved` | `exclusive`: una rotazione alla volta — si può cominciare dalla terza, ma va **conclusa** prima di aprire un'altra. `interleaved`: si mescola liberamente |
| **Ordine dentro la rotazione** | `sequential` · `free` | Di norma `sequential`, perché una rotazione è una catena: si parte dalla base e si torna |

La combinazione che avevi in mente — «si può volare prima la terza, poi la prima» — è
`free + exclusive`, con le leg interne in ordine. È anche la più realistica: il pilota sceglie
la giornata che gli va, ma quella giornata la porta a termine.

#### Hub: l'ancora che mancava a `free + linked`

`free + linked` da solo è ambiguo: se le leg sono concatenate ma l'ordine è libero, da dove si
comincia? Gli **hub** sono la risposta. Il tour dichiara uno o più aeroporti base, e da lì
discendono due vincoli separati:

| Vincolo | Effetto |
|---|---|
| `start_at_hub` | La prima leg del tour — o di ogni rotazione — deve partire da un hub |
| `return_to_hub` | L'ultima leg della rotazione deve **tornare** a un hub: la rotazione è chiusa |

Con `return_to_hub` attivo, una rotazione è per costruzione un giro che chiude, che è
esattamente come funzionano le rotazioni vere.

**E si verifica in fase di authoring, non solo in validazione.** Se il tour dichiara hub e
rotazioni chiuse, l'editor controlla mentre si scrive che ogni rotazione parta da un hub, che la
catena interna sia continua e che l'ultima leg ci torni — e segnala la rotazione rotta con la
riga evidenziata, sei mesi prima che un pilota se ne accorga. È lo stesso principio della
validazione in scrittura del §7.1, applicato al livello superiore.

**Effetti collaterali gradevoli.** Le rotazioni danno un'unità naturale al progresso mostrato al
pilota («Rotazione 2 di 5 — 3 leg su 4»), che è molto più leggibile di «leg 7 di 22»; e diventano
un aggancio pronto per soglie e award parziali.

**Tre cose da decidere insieme:**

1. **Rotazione abbandonata.** Con `exclusive`, un pilota che apre la rotazione 3 e si stufa
   resta bloccato. Serve un'azione esplicita di **abbandono** che azzeri il progresso di quella
   rotazione e liberi le altre. In alternativa l'atomicità si degrada a warning invece che a
   blocco — ma preferisco l'abbandono esplicito: è più chiaro per tutti.
2. **Durata della rotazione.** Se una rotazione è «una giornata», ha senso un
   `max_rotation_span_hours` (24? 72? una settimana?) oltre il quale la rotazione scade e va
   ricominciata. Rende la cosa realistica, ma è anche un modo per far arrabbiare la gente:
   direi facoltativo e disattivato di default.
3. **Rotazioni e leg libere insieme.** Un tour può avere sia rotazioni sia leg fuori rotazione?
   Tecnicamente sì; la domanda è se serva davvero o se complichi la spiegazione al pilota.

#### Limiti giornalieri: leg grezze e rotazioni

Oggi vale un tetto secco di **3–4 leg al giorno**. Con le rotazioni ha senso affiancargliene un
secondo, ma la formulazione va scelta con cura, perché la versione ingenua finisce col
*penalizzare* chi usa la struttura invece di premiarlo.

**La regola che propongo** — una leg è ammessa oggi se vale almeno una delle due:

```
(a)  leg del tour già volate oggi  <  max_legs_per_day
     …il tetto secco di sempre

(b)  la leg appartiene alla rotazione R,
     R è stata APERTA OGGI dalla sua prima leg,
     R non è ancora completa,
     e le rotazioni aperte oggi non superano max_rotations_started_per_day
     …l'estensione: la giornata di volo è la rotazione
```

`(b)` è una **via di fuga, non un vincolo**: copre solo le leg della rotazione aperta oggi e non
toglie mai nulla ad `(a)`. Un pilota con una rotazione da sei leg può completarla in giornata;
uno che ne apre una da due può comunque volare fino al tetto secco.

E degrada da sola nel modo che avevi in mente: chi **riprende** una rotazione cominciata ieri non
soddisfa `(b)` — R non è stata aperta oggi — e ricade sul limite grezzo. Che è esattamente
«se hai già volato n leg di una rotazione, vale il limite di leg».

Si compone anche con l'atomicità `exclusive` (§5.2): una rotazione più lunga del tetto
giornaliero richiede più giorni, e nei giorni successivi il pilota è in modalità «limite
grezzo». Le due regole non si pestano i piedi.

**Limite per tour e limite complessivo.** Il tetto è **per tour** — e siccome un subtour *è* un
tour (§5.2, ADR-032), **ogni subtour ha il proprio tetto**: è la scelta esplicita di Carmine del
28/08/2026. Chi apre tre subtour del Lowcost ha tre tetti da quattro, non uno.

> **Conseguenza da non nascondere.** Con i subtour il tetto per tour smette di essere il vincolo
> che conta: il limite vero diventa quello **complessivo di divisione**, ed è l'unico che
> impedisca a un contenitore con sei subtour di produrre ventiquattro PIREP in una giornata.
> Vanno perciò due cose: che il tetto complessivo sia scelto **guardando i subtour**, non i tour;
> e che il regolamento pubblicato dica a chiare lettere che i tetti dei subtour sono separati —
> una regola che avvantaggia chi se ne accorge e che nessun altro conosce è indistinguibile da
> una deroga (ADR-007, ADR-027).

Un pilota iscritto a sei tour può, in teoria, volarne quattro leg ciascuno nello stesso giorno. Ventiquattro PIREP da un solo
pilota in una giornata sono un problema per chi valida, quindi accanto al tetto per tour ne va
messo uno **complessivo di divisione**, e devono valere **entrambi**:

```jsonc
"daily_limits": {
  "per_tour":     { "max_legs_per_day": 4,
                    "rotation_allowance": { "enabled": true,
                                            "requires_start_at_first_leg": true,
                                            "max_rotations_started_per_day": 1 } },
  "per_division": { "max_legs_per_day": 10 },   // tetto su tutti i tour messi insieme
  "day_boundary": "utc",
  "day_anchor": "takeoff",
  "counts": "flown",
  "on_exceed": "warn"
}
```

**Il tetto complessivo è duro, anche per le rotazioni.** Esiste per proteggere i validatori: se
l'estensione di rotazione lo perforasse, non servirebbe a niente. Ne segue però un caso spiacevole —
un pilota che ha già volato otto leg oggi e apre una rotazione da sei si ferma a metà. La
contromisura è un **avviso preventivo**, non un blocco a sorpresa: quando apre la rotazione il
sistema gli dice «hai già volato 8 leg oggi, questa rotazione ne ha 6, oggi non la completi».
Sapere prima è tutto; scoprirlo al quinto volo è l'unico modo di far arrabbiare qualcuno con una
regola ragionevole.

Va detto che il tetto complessivo è solo **una** delle leve sul carico dei validatori, e neppure
la principale: la validazione automatica di livello A (§8.2) riduce il costo per PIREP molto più
di quanto lo faccia un tetto, e la coda con presa in carico (§7.6) distribuisce ciò che resta.
Il tetto conviene quindi tenerlo **generoso** — serve a evitare l'ondata da cinquanta PIREP, non
a razionare il volo. E poiché non sono previste eccezioni individuali (§11.4), un tetto tarato
troppo stretto non ha rimedio per chi ci finisce sotto: ragione in più per lasciare margine e
per farlo partire in modalità `warn`.

**Quattro dettagli che decidono se la regola funziona o genera liti.**

1. **Si contano le leg *volate*, non quelle *riportate*.** Se contassero i report, basterebbe
   volare sei leg oggi e riportarne tre domani. Il conteggio va ancorato alla **data del
   decollo**, indipendentemente da quando arriva il PIREP — cosa possibile proprio perché la
   regola dei 7 giorni (§7.2) ha già separato il volare dal riportare.
2. **Quale timestamp data il volo.** Un volo che decolla alle 23:40Z e atterra all'01:20Z sta su
   due giorni. Propongo il **decollo**: è deterministico e coincide con «quando hai volato».
   Va comunque scritto nella regola, perché è il tipico punto su cui poi si discute.
3. **Giorno UTC o giorno locale.** L'aviazione è in Zulu, ma i piloti ragionano in locale. È un
   parametro, e altre divisioni sceglieranno diversamente.
4. **Le leg rigettate contano** per il giorno in cui sono state volate, altrimenti rivolare
   diventa gratis e il tetto non tiene. Una leg rigettata e rivolata un altro giorno consuma la
   quota di *quel* giorno. Attenzione a non confondere questo con la politica sui reject
   (§7.2.2): lì si parla di **ammissibilità** delle leg successive, qui solo di **conteggio**.

**La verifica è di livello A** (§8.2): servono solo gli orari di decollo e l'appartenenza al
tour — niente navdata, nessun identificativo da risolvere. Diventa il **check 18**, e come per la
regola dei 7 giorni conviene avvisare **al momento dell'invio** («questa è la quinta leg volata
oggi, il limite è quattro») invece di far scoprire il problema in validazione.

#### Leg
Numero, partenza/arrivo, titolo, rotta prescritta opzionale, vincoli (tipi aeromobile,
pattern callsign, finestra temporale), punti, evento collegato, eventuale **specializzazione
di ruleset** rispetto al tour.

#### Ruleset — il ponte con il validatore
È **letteralmente** il modello `TourRules` già esistente nel validatore Python, promosso a
entità di prima classe:

- **gerarchia a tre livelli**: `Division default → Tour → Leg`, con merge per campo (un tour
  specifica solo ciò che cambia, esattamente come oggi nei JSON);
- **versionato e immutabile**: modificarlo crea la versione `n+1`; i report puntano alla
  versione usata;
- **serializzato come JSON** — stesso schema che il validatore già legge, quindi
  l'integrazione non richiede riscrivere il motore di validazione.

> **Che cosa NON sta nel ruleset.** L'ordine e il concatenamento delle leg, il termine di
> riporto, i limiti giornalieri, la finestra di tolleranza sul reject sono **forma del tour**, non
> tolleranze di validazione: stanno in colonne della tabella `tour`, si editano nell'editor e
> **non viaggiano verso il validatore**. La divisione ne fissa i valori di partenza nelle proprie
> impostazioni; il ruleset contiene solo `tolerances` e `checks`. Tenere le due cose separate
> evita la doppia sorgente di verità.

**Estensione necessaria: ogni check si può spegnere e la sua severità si può cambiare.** Oggi
`TourRules` ha solo tolleranze numeriche più un `equipment_check_enabled` isolato. Ma **non
tutte le divisioni lavorano come l'Italia**: alcune non richiedono la validazione Eurocontrol,
altre trattano i livelli semicircolari come un avviso e non come un motivo di reject, altre
ancora sui tour VFR non vogliono sentir parlare di tolleranze SID/STAR. Se queste scelte non
sono configurabili, un fork diventa un fork *del codice*, ed è esattamente ciò che vogliamo
evitare.

Si aggiunge quindi una mappa `checks`, additiva e retro-compatibile — un check assente vale
«abilitato con la severità di default», quindi i JSON esistenti continuano a funzionare:

```jsonc
{
  "tolerances": {
    "max_deviation_route_nm": 5.0,
    "max_single_disconnect_minutes": 15,   // per singolo evento
    "max_total_disconnect_minutes": 25,    // cumulato sul volo — nuovo, vedi App. C.2
    "…": "…"
  },

  "checks": {
    "CHK_06_EUROCONTROL":   { "enabled": false },               // divisione che non lo usa
    "CHK_08_FLIGHT_LEVELS": { "enabled": true, "on_fail": "warning" },
    "CHK_13_EQUIPMENT":     { "enabled": true, "on_fail": "fail",
                              "mandatory_equipment": ["S","G","Y","R","D"] }
  }
}
```

Tre proprietà per check: **`enabled`**, **`on_fail`** (`info` | `warning` | `fail`) e gli
eventuali parametri specifici. Vale ai tre livelli della gerarchia, quindi una divisione può
spegnere Eurocontrol ovunque, un singolo tour può riaccenderlo, e una leg può abbassarne la
severità.

Un check disabilitato **non sparisce dal report**: compare come `skipped` con l'indicazione di
chi l'ha spento e a quale livello. È una differenza che conta quando un pilota chiede perché il
suo piano non è stato contestato.

#### Event
Nome, finestra temporale, aeroporti coinvolti, tipo. Un evento può:
- **abilitare** una leg (valida solo durante l'evento);
- **bonificare** i punti (moltiplicatore o bonus fisso);
- **raggruppare** un mini-tour dedicato.
La finestra dell'evento alimenta direttamente il *check 1 (timing)* del validatore.
Porta `source` (`local | external`) ed `external_ref`: quando esisterà la sezione eventi del
sito, basterà un adattatore di sincronizzazione.

#### RecurringActivity / ActivityOccurrence / ActivityParticipation
Il modello dell'**Online Day** e di ogni attività a cadenza fissa. La *ricorrenza* descrive
quando e con quali regole (giorno della settimana, **ora locale più fuso** — mai UTC, §6.1 —,
durata, minuti minimi richiesti,
ruoli ammessi, posizioni ATC valide, punti). Le *occorrenze* sono le singole settimane,
materializzate in anticipo così che una possa essere modificata senza toccare la ricorrenza.
Le *partecipazioni* sono l'adesione del membro e il suo esito:
`enrolled → verifying → awarded | not_met | disputed`, con i minuti conteggiati come evidenza.
L'adesione nasce da una **preferenza permanente** («riporto automatico»), che vale però solo
dall'occorrenza successiva a quella in cui è stata attivata, oppure da un report manuale.
Vedi §7.5.

#### Pirep
Il report di volo del pilota su una leg. Stati:
`submitted → auto_checking → ready_for_review → in_review → accepted | to_modify | rejected`
(più `withdrawn`). Porta i dati dichiarati (callsign, TOF/LDG, commenti #1/#2), gli id delle
sessioni tracker IVAO agganciate e il puntatore al report di validazione.

#### ValidationReport / ValidationFinding
Il report è il verdetto complessivo (`pass | warn | fail`) più il payload completo prodotto
dal validatore (incluse le geometrie per mappa e profilo verticale). Le **finding** sono
righe indicizzate: `check_code` (es. `CHK_08_FLIGHT_LEVELS`), `severity`, `reason_code`,
dettaglio JSON. Sono queste righe a rendere possibili le statistiche che oggi non esistono.

#### ReasonCode — la tassonomia
Enum estendibile per divisione, con etichette IT/EN e severità di default. Deriva
dai check dell'Appendice A più i motivi "umani":

```
IFPS_INVALID · SEMICIRCULAR_LEVELS · SPEED_250_EXCEEDED · SID_WRONG · STAR_WRONG
APPROACH_WRONG · PROC_NOT_DECLARED · PARKING_TIME · DISCONNECTION · CALLSIGN_INVALID
ALTERNATE_MISSING · ALTERNATE_WRONG · ROUTE_DEVIATION · DESCENT_RATE · EQUIPMENT_PBN
AIRSPACE_INFRINGEMENT · VFR_LEVELS · VFR_ROUTE · WRONG_AIRCRAFT · WRONG_AIRPORT
ROUTE_COPY_PASTE · POOR_ROUTING · FPL_MALFORMED · NO_LANDING · DUPLICATE_REPORT
OUT_OF_WINDOW · DAILY_LIMIT_EXCEEDED · PIREP_FORM_INVALID · SESSION_SHARED
SIM_RATE_NOT_REAL · SIM_PAUSED · MANOEUVRE_MISSING · NO_TOUCH_AND_GO · WRONG_RUNWAY
TAXI_SPEED · EVENT_TITLE_MISSING · OD_OUT_OF_WINDOW · OD_MIN_FLIGHT_TIME · OTHER
```

> **L'elenco autoritativo è l'Appendice A**, che lega ogni codice al check che lo produce e al
> livello a cui gira. Questo qui è una vista di comodo e va rigenerato da quella, non mantenuto a
> mano: due elenchi divergenti su una chiave primaria spezzano le statistiche, che sono il motivo
> per cui la tassonomia esiste.

#### PilotRecord — il sostituto di `User-Info`
Un record per evento disciplinare o informativo:
`data · tour · leg · pirep · severità (info | warning | final_warning | rejection) ·
reason_code[] · nota · autore`.
Da qui il sistema **deriva automaticamente** ciò che oggi il validatore deve ricostruire
leggendo 80 righe di testo:

- warning attivi nel tour corrente,
- flag **"prossima infrazione = reject"**, mostrato in evidenza,
- recidività per motivo ("terza volta che sbaglia i livelli semicircolari"),
- storico completo filtrabile ed esportabile.

#### Award e AwardProposal
Gli award **non si definiscono qui**: esistono su IVAO e il loro catalogo si sincronizza dalla
sua API. Quello che il sistema modella è il **collegamento** fra un award del catalogo e una
condizione — il completamento di un tour, oppure una soglia di punti su un ciclo:

```jsonc
{ "award_ivao_id": 4217,
  "scope": "activity_threshold",
  "activity_id": 3, "cycle_id": 2, "threshold_points": 25 }
```

Ogni cambio di stato di un PIREP fa rivalutare l'eleggibilità del pilota. Quando scatta, nasce una
**AwardProposal**: `eligible → proposed → mail_sent → granted | declined`, con le evidenze allegate
(elenco leg, date, PIREP-ID). La mail va **al solo assegnatario**, che è un parametro di divisione
— per l'Italia `it-membership@ivao.aero` — ed è tracciata con *outbox pattern* e chiave di
deduplica, così la stessa proposta non parte due volte. Dettagli in §7.4.1.

---

## 6. Schema dati (MariaDB)

### 6.1 Note specifiche MariaDB

Tre vincoli reali che condizionano il disegno:

1. **`JSON` in MariaDB è un alias di `LONGTEXT`** con `CHECK (json_valid(...))`: non esistono
   gli indici funzionali su percorso JSON di MySQL 8. → Tutto ciò su cui si filtra o si
   ordina va in **colonne vere**; il JSON resta per payload opachi (report, criteri, geometrie).
   Dove serve, si usano **colonne generate** (`GENERATED ALWAYS AS (JSON_VALUE(...)) STORED`)
   con indice sopra.
2. **`SELECT … FOR UPDATE SKIP LOCKED`** è disponibile da MariaDB 10.6: è ciò che rende
   affidabile la coda dei job di validazione senza Redis. **Da verificare sul Plesk.**
3. Usare **`utf8mb4` / `utf8mb4_unicode_ci`** ovunque e `DATETIME(3)` in **UTC** (mai
   `TIMESTAMP` con conversioni implicite): l'aviazione è in Zulu, la UI converte.
   **Unica eccezione:** le ricorrenze (§7.5) conservano l'orario in **ora locale + fuso**,
   perché «il lunedì alle 21» resta le 21 anche quando cambia l'ora legale; è la singola
   *occorrenza* a memorizzare la finestra già risolta in UTC.

### 6.2 Lo schema vive in `db/schema.sql`

> **Questa sezione non contiene più l'elenco delle tabelle.** Lo schema è ora un file SQL
> **eseguibile e verificato**: [`db/schema.sql`](../db/schema.sql). Quando le due cose divergono,
> vince il file — è l'unico dei due che il server sa rifiutare.

Il motivo del cambiamento è che l'elenco a prosa, per quanto riletto, non poteva accorgersi di
sbagliare. Caricando lo schema su MariaDB sono emersi in pochi minuti: un `UNIQUE` su una colonna
inesistente che **impediva al database di essere creato** — ed era il vincolo citato tre volte
come garanzia anti-duplicato del progetto — cinque tabelle senza chiave primaria, una chiave
esterna non creabile, e quattro delle query di §10 in scansione completa. Vedi
[`VERIFICHE.md`](./VERIFICHE.md) §E5.

**Che cosa contiene oggi il file:** 72 tabelle, 102 chiavi esterne, 213 indici, 88 vincoli
`CHECK`, 8 colonne generate — contati sul database, che è l'unico posto in cui contarli. Accanto c'è [`db/invarianti.test.sql`](../db/invarianti.test.sql), che prova
le regole che lo schema deve far rispettare da solo: un solo PIREP aperto per pilota e leg, un
solo ruolo attivo, una sola versione corrente di ruleset, una sola occupazione per sessione
tracker, un solo tentativo aperto di rotazione, e l'impossibilità che una leg punti alla rotazione
di un altro tour. Ogni prova tenta prima la violazione — che deve fallire — e poi il caso
legittimo.

#### Le scelte che vale la pena conoscere senza aprire il file

**Le unicità parziali si fanno con colonne generate.** MariaDB non ha gli indici parziali di
PostgreSQL, ma ignora i `NULL` negli indici `UNIQUE`. Da qui il modo di dire «un solo PIREP
*aperto* per pilota e leg»:

```sql
open_key VARCHAR(48) GENERATED ALWAYS AS (
    IF(status IN ('submitted','auto_checking','ready_for_review','in_review','to_modify'),
       CONCAT(pilot_vid,'|',leg_id), NULL)) STORED,
UNIQUE KEY uq_pirep_open (open_key)
```

Un PIREP rigettato esce dal vincolo, quindi la leg si può rivolare; due invii contemporanei no.
Lo stesso schema regge i ruoli attivi, la versione corrente del ruleset e il tentativo di rotazione
aperto.

**L'occupazione di una sessione tracker è revocabile.** L'anti-duplicato non è più un `UNIQUE` sul
collegamento — che rendeva impossibile correggere un volo riportato sulla leg sbagliata, e rendeva
irraggiungibile il check 20 — ma una tabella `session_claim` con chiave `(divisione, sessione)`.
Occupata finché il PIREP vive, liberabile quando si ritira.

**Il ruleset è diviso in identità e versioni.** `ruleset` è l'oggetto stabile a cui i tour
puntano; `ruleset_version` sono le versioni immutabili, con `effective_from` e una sola corrente
garantita da colonna generata. Il PIREP congela `ruleset_version_id` alla presa in carico: è ciò
che rende vera la frase «le regole si cambiano in avanti» di §11.4, che prima era solo un'intenzione.

**Verdetto, payload e geometrie stanno in tre tabelle.** `validation_report` porta l'esito e si
interroga; `validation_payload` porta il JSON e la traccia compressa, che valgono gigabyte l'anno
e si archiviano o si potano senza toccare il resto.

**Le finding portano le dimensioni denormalizzate** (`tour_id`, `pilot_vid`, `occurred_on`): le
statistiche per motivo — che sono la ragione per cui esiste la tassonomia — non devono attraversare
tre join per rispondere.

**`audit_log` ha `at` dentro la chiave primaria**, così la tabella si può partizionare per data il
giorno in cui servirà, senza migrare nulla.

### 6.3 Perché `pilot_tour_progress` è una proiezione

Il progresso di un pilota su un tour (`4/30`, `20 pending`, `2 rejected`) è **derivabile** dai
PIREP, ma ricalcolarlo a ogni pagina è costoso e la logica di sblocco delle leg dipende dalla
`completion_mode`. Si mantiene quindi una tabella di proiezione aggiornata da un handler di
dominio a ogni transizione di stato di un PIREP, con un job notturno di riconciliazione che
ne verifica la coerenza. È lo stesso pattern che serve per far scattare gli award.

---

## 7. Flussi funzionali

### 7.1 Authoring: creare i tour dell'anno successivo (R1)

```
[Tour Manager]  "Nuova stagione 2027"
      │
      ├─ Wizard: quali tour del 2026 clonare?  [☑ Airline ☑ Cargo ☐ VFR …]
      │    └─ opzioni: trasla date (+1 anno, allinea al giorno della settimana),
      │               mantieni leg / svuota leg, ruleset ereditato (default) o scollegato
      │
      ▼
[Bozze 2027]  ── import XLSX + anteprima delle differenze (ADR-028) ───────────
      │   No │ DEP  │ ARR  │ Rotta            │ Aeromobili │ Finestra │ Pt │ ±
      │   1  │ LIRF │ LIML │ DCT ELB …        │ A32N,B738  │ —        │ 10 │ =
      │   2  │ LIML │ LIPZ │ …                │            │          │ 15 │ ~ Pt 10→15
      │   3  │ LIPZ │ LICJ │ …                │            │          │ 10 │ + nuova
      │   ▸ chiave (tour, numero di leg) · idempotente · si può rieseguire
      │   ▸ anteprima riga per riga di *cosa cambia*, prima di scrivere
      │   ▸ blocco se il cambiamento tocca una leg già volata
      │   ▸ modifica puntuale: form della singola leg (niente griglia editabile)"
      │
      ├─ VALIDAZIONE IN SCRITTURA (immediata, per riga)
      │    ✔ ICAO esiste (airport_cache)          ✔ finestra dentro il periodo del tour
      │    ✔ distanza great-circle calcolata      ✔ tipo aeromobile esistente
      │    ✔ catena arr[n] == dep[n+1]            ✔ nessun duplicato dep/arr
      │      (solo se il tour è `linked`)
      │    ✔ ogni rotazione parte da un hub       ✔ e ci torna, se `return_to_hub`
      │      (solo se il tour usa le rotazioni)
      │    ✔ rotta parsabile                      ⚠ leg > X NM con quel tipo?
      │
      ├─ Anteprima: mappa dell'intero tour, distanza totale, paesi toccati,
      │             durata stimata per ogni aeromobile di default (§7.1.2)
      │
      ▼
draft ──► review (secondo staff approva) ──► scheduled (publish_at) ──► published
                                                   │
                                                   └─ da qui le leg sono immutabili:
                                                      solo amendment con motivo + audit
```

**«Secondo staff» è una regola, non una figura retorica** (ADR-033). Chi pubblica approva, e
finisce in `reviewed_by`: con l'impostazione predefinita non può essere l'autore del tour, e
`draft → published` diretto è rifiutato. Una divisione con **un solo tour manager** accende
`Division:AllowSelfApproval` e le due condizioni cadono — ma l'audit registra `self_approved`,
e `created_by` e `reviewed_by` coincidono in chiaro. Tornare in bozza azzera l'approvazione.

Questo è il punto in cui si recupera più tempo in assoluto: oggi trenta leg significano
trenta form compilate a mano, senza rete di sicurezza.

#### 7.1.1 Il ruleset si eredita, non si copia

I tour cambiano ogni anno; **le regole no**. Le regole generali e buona parte di quelle
specifiche restano identiche di stagione in stagione, quindi la clonazione di default fa
**puntare** il tour 2027 allo stesso ruleset del 2026 invece di duplicarlo. Conseguenze
pratiche: si corregge una tolleranza divisionale una volta sola e vale ovunque; le
specializzazioni esistono solo dove qualcuno le ha volute davvero; e il diff fra due stagioni mostra ciò che è
cambiato per scelta, non il rumore di dodici copie identiche.

Chi vuole staccarsi lo fa esplicitamente («scollega e personalizza»), e da quel momento il tour
ha un ruleset proprio, versionato per conto suo.

#### 7.1.2 Aeromobili di default e stima dei tempi

Il tour dichiara una **flotta di default** (es. `A32N`, `B738`, `E195`); ogni leg può
restringerla o ampliarla. Da lì il sistema stima la durata di ogni leg:

```
durata ≈ taxi_out + salita/discesa (forfait) + GCD / TAS_crociera + taxi_in
```

e mostra nell'anteprima la durata per ciascun tipo ammesso, la durata totale del tour e i
tempi minimi/massimi.

**Sulle fonti dati, la risposta onesta è: un'API gratuita e anonima con le performance degli
aeromobili non esiste.** Il DOC 8643 dell'ICAO dà designatori, motori e categoria di turbolenza
ma **non le velocità**; i servizi che le hanno vogliono una chiave e vietano la
redistribuzione; OpenAP è ottimo ma è LGPL, e incorporare i suoi dati in un'applicazione
distribuita apre una questione di licenza che non vale la pena affrontare per una stima.

La soluzione proporzionata al problema è una **tabella curata interna**
(`aircraft_performance`): tipo ICAO, TAS di crociera tipica, livello tipico, forfait di
salita/discesa, forfait di rullaggio. Si semina con i ~150 tipi che compaiono davvero nei
vostri tour, è **editabile dalla UI** dal Tour Manager, importabile ed esportabile in CSV, e
ogni tour o leg può sovrascriverla con valori propri. È una stima per la pianificazione, non un
dato operativo: precisione al 10% è più che sufficiente, e un valore sbagliato si corregge in
dieci secondi invece di aspettare che un fornitore lo sistemi.

#### 7.1.3 Regole personalizzate di leg

Alcune regole non sono tolleranze numeriche ma **condizioni geometriche o procedurali legate a
una singola leg**: «apri il piano IFR entro 10 NM da OST», «sorvola obbligatoriamente ELB»,
«atterra sulla 34R», «resta a terra almeno 20 minuti allo scalo intermedio».

Sì, si possono valutare automaticamente, ma **non tutte allo stesso livello**, e la linea di
demarcazione è netta:

> **Se la verifica guarda la traccia, è livello A. Se deve risolvere un identificativo
> dichiarato dal pilota in coordinate, è livello B.**

Il motivo è che il punto di riferimento *della regola* si può congelare — il Tour Manager
sceglie `OST` nell'editor e le sue coordinate finiscono dentro la regola — ma **l'identificativo
che il pilota scrive nel piano di volo non è noto in anticipo**, e trasformarlo in un punto sulla
mappa richiede un database di navigazione.

Il meccanismo è un piccolo catalogo di **template parametrici**, non un linguaggio di
programmazione:

| Template | Parametri | Cosa verifica | Liv. |
|---|---|---|:--:|
| `rule_change_at_point` | elenco di identificativi ammessi, direzione (`to_ifr`/`to_vfr`) | Il punto di cambio regola **dichiarato nel campo 15** è uno di quelli previsti — confronto di stringhe | **A** |
| `rule_change_within` | punto, raggio NM, direzione | Il punto di cambio regola dichiarato cade entro il raggio — **serve risolverne le coordinate** | **B** |
| `overfly` | punto, raggio NM | La **traccia** passa entro il raggio dal punto congelato nella regola | **A** |
| `avoid` | punto+raggio o poligono, quote | La **traccia** non entra nella zona | **A** |
| `altitude_band` | quota min/max, tratto o area | La quota resta nella banda | **A** |
| `landing_runway` | pista/e ammesse | Posizione e prua al contatto vs soglie pista (dati piste da OurAirports) | **A** |
| `min_ground_time_at` | aeroporto, minuti | Sosta minima allo scalo intermedio | **A** |
| `full_stop_required` | — | Niente touch-and-go: atterraggio completo | **A** |
| *manovre obbligatorie* | vedi §7.1.4 | Touch-and-go, riattaccate, circuiti, pista, tipo di avvicinamento | **A** (tranne il tipo di avvicinamento) |
| `procedure_required` | SID/STAR/APP attesa | Procedura effettivamente volata | **B** |

Ogni regola porta la propria **severità** (`info` / `warning` / `fail`), il proprio
`reason_code` e il testo IT/EN da mostrare al pilota se scatta. Aggiungere un template è
scrivere un valutatore e una voce di catalogo; **non** richiede di toccare i tour esistenti.

> **Il caso «apri l'IFR entro X NM da OST» in dettaglio**, perché è quello che mi ha fatto
> sbagliare il livello la prima volta. L'apertura del piano IFR **non si vede dalla traccia**:
> avviene su un punto IFR specifico che il pilota scrive nel campo rotta del piano di volo. Dal
> tracker si vede solo che l'aereo passa di lì, non che lì è cambiata la regola di volo.
> Quindi:
>
> - se la leg prescrive **il punto** («l'IFR si apre a OST»), basta leggere il campo 15 e
>   confrontare l'identificativo → `rule_change_at_point`, **livello A**, nessuna navdata;
> - se la leg prescrive **un raggio** («entro 10 NM da OST»), bisogna sapere dove sta il punto
>   che *il pilota* ha dichiarato — che può essere qualsiasi cosa — e quindi serve la navdata →
>   `rule_change_within`, **livello B**.
>
> In pratica conviene scrivere le regole nella prima forma quando si può: è più stringente per
> il pilota, più semplice da verificare e funziona ovunque. In entrambi i casi il parsing del
> punto di cambio regola nei piani Y/Z esiste già nel validatore Python
> (`vfr_route_resolver.py`), quindi non si parte da zero.

#### 7.1.4 Manovre obbligatorie di leg

«Esegui un touch-and-go a Siena», «ILS 15L con riattaccata e poi atterraggio», «due circuiti di
traffico»: sono requisiti che oggi vivono nella prosa del regolamento individuale del tour e nel
`No T/G` che compare cinque volte come motivo di reject senza una regola scritta alle spalle
(vedi `RULESET_PROPOSTA_IT.md` §7.3).

Diventano una **lista ordinata di manovre richieste** sulla leg, presa da un catalogo:

```jsonc
"required_manoeuvres": [
  { "type": "approach",      "airport": "LIRQ", "runway": "15L", "kind": "ILS" },
  { "type": "go_around",     "airport": "LIRQ" },
  { "type": "touch_and_go",  "airport": "LIRQ", "count": 1 },
  { "type": "full_stop",     "airport": "LIRQ" }
]
```

**La stessa lista ha due facce**, ed è la proprietà che la rende utile: è ciò che il pilota
**legge** nel briefing della leg e conferma nel modulo di invio (§7.2.3), ed è ciò che il
sistema **verifica**. Oggi il campo *Leg-Information* dice «No description» e il requisito sta
nel regolamento: il pilota deve incrociarli da solo.

**Che cosa si riesce davvero a verificare** — e qui la sincerità conta più della completezza:

| Manovra | Verificabile? | Come | Liv. |
|---|---|---|:--:|
| `touch_and_go` | **Sì** | Il flag *onground* della traccia passa a vero e torna falso entro pochi secondi, in prossimità dell'aeroporto. Il tracker ha già la colonna «Onground?» | **A** |
| `full_stop` | **Sì** | È la definizione di atterraggio valido già introdotta per l'Online Day: contatto + permanenza al suolo ≥ N minuti (§7.5.1) | **A** |
| `go_around` / riattaccata | **Sì** | Discesa verso la pista fino sotto una quota di soglia, poi risalita **senza contatto**. Si legge dal profilo verticale | **A** |
| `landing_runway` / pista | **Sì** | Posizione e prua al contatto confrontate con le soglie pista. I dati pista sono in OurAirports, di pubblico dominio | **A** |
| `low_pass` | **Sì** | Passaggio basso sull'asse pista senza contatto | **A** |
| `circuit` (n. circuiti) | **Sì, con cautela** | Conteggio dei giri chiusi entro pochi NM dal campo. Su un circuito irregolare il conteggio può sbagliare: severità `warning`, mai `fail` da solo | **A** |
| **tipo di avvicinamento** (ILS *vs* RNAV *vs* VOR) | **NO** | Un ILS e un RNAV sulla stessa pista producono tracce quasi identiche. Non è distinguibile dai dati | — |

L'ultima riga è la più importante. **«ILS 15L» non si verifica: si dichiara.** Quello che il
sistema può fare è confrontare il **campo IAP del modulo** (§7.2.3) con quanto richiesto dalla
leg, e verificare separatamente ciò che *è* misurabile: la pista, la riattaccata, l'atterraggio
completo. Il tipo di avvicinamento resta una dichiarazione del pilota — e il validatore, se
vuole, guarda il profilo verticale per vedere se la discesa aveva il profilo di un ILS o l'aria
di un *dive and drive*.

Vale la pena scriverlo nel messaggio al pilota così com'è: *«il sistema verifica pista,
riattaccata e atterraggio; il tipo di avvicinamento è sulla tua parola»*. Un requisito che si
finge verificabile e non lo è produce, prima o poi, un reject che non si regge.

**L'ordine si verifica quasi gratis.** Contatti al suolo, riattaccate e atterraggi sono tutti
eventi con un orario: controllare che siano avvenuti nella sequenza prevista non costa nulla in
più rispetto a controllare che siano avvenuti.

**Ogni manovra porta la propria severità.** Una riattaccata mancata su una leg didattica è il
punto della leg e vale `fail`; un circuito in meno su una leg che ne chiedeva tre può valere
`warning`. Sta nella definizione della manovra, non in una regola globale.

> **E `No T/G` trova finalmente una casa.** Da regola non scritta applicata come se lo fosse
> diventa `{ "type": "touch_and_go", "airport": "…" }` sulla leg che la richiede: visibile al
> pilota nel briefing, confermata da lui nel modulo, verificata dal sistema, e con un
> `reason_code` che le corrisponde. Nel contesto della politica «nessuna deroga» (§11.4), avere
> ogni motivo di reject agganciato a un requisito pubblicato non è un dettaglio: è la
> precondizione perché quella politica sia difendibile.


### 7.2 Ciclo di vita del PIREP e **proposta automatica del volo**

Il pilota **non compila i dati del volo**: dichiara di aver volato una leg, e il sistema gli
propone il volo che ritiene corrispondente, già compilato. È il comportamento che oggi il
sistema HQ offre in forma rudimentale, portato al livello che serve.

```
 (1) IL PILOTA APRE «Submit report» SU UNA LEG
     └─ il sistema interroga l'API IVAO /tracker/sessions per il suo VID
        su una finestra temporale (periodo del tour ∩ ultimi N giorni)

 (2) MATCHING E PROPOSTA
     ├─ filtro rigido:   dep/arr == leg,  data dentro il periodo del tour,
     │                   sessione non già usata da un altro PIREP
     ├─ punteggio:       callsign vs pattern del tour · tipo aeromobile ammesso ·
     │                   durata plausibile · vicinanza alla rotta prescritta
     ├─ segmenti uniti:  più sessioni consecutive (disconnessione + riconnessione)
     │                   vengono proposte come un unico volo composito
     └─ UI:              1 candidato → precompilato e da confermare
                         N candidati → elenco con orari, callsign, durata, anteprima rotta
                         0 candidati → inserimento manuale, PIREP marcato «unmatched»
                                       e messo in cima alla coda di revisione

 (3) CONFERMA DEL PILOTA
     └─ aggiunge solo ciò che la macchina non può sapere: commenti #1/#2 (SID/STAR/APP)
        e note. Tutto il resto — callsign, TOF/LDG, FPL, rotta — arriva dal tracker

 (4) AUTO-VALIDAZIONE        status: submitted → auto_checking
     └─ job accodato → Validator Agent (§8)

 (5) REVISIONE UMANA         status: ready_for_review → in_review  (con lock, §7.6)
     └─ cockpit: i check a semaforo, mappa, profilo verticale, dossier pilota
        con «⚠ prossima infrazione = REJECT», bozza di feedback IT/EN

 (6) DECISIONE               Accept | To be modified | Reject
     ├─ obbligatorio almeno un reason_code se non è Accept
     ├─ genera PilotRecord · aggiorna pilot_tour_progress
     ├─ accoda la mail di feedback al pilota (outbox)
     └─ rivaluta gli award del pilota
```

**Finestra di ricerca e regola dei 7 giorni.** Il tracker IVAO conserva i voli per **12 mesi**,
ma la divisione richiede il report **entro 7 giorni** dal volo. Il limite è configurabile per
divisione e per tour (`report_deadline_days`) con due modalità:

- `warn` — oltre il termine il report si può comunque inviare, ma parte con l'avviso «questa
  leg è più vecchia di 7 giorni e potrebbe essere rigettata», visibile anche al validatore in
  cima al cockpit;
- `block` — oltre il termine l'invio è rifiutato.

La ricerca dei voli candidati usa quindi una finestra pari a `report_deadline_days + grazia`,
non i 12 mesi: meno chiamate all'API, meno candidati irrilevanti da scartare.

**Anti-duplicato strutturale.** Ogni sessione tracker può sostenere **un solo** PIREP
accettato: `UNIQUE(division_id, ivao_session_id)` su una tabella di aggancio
`pirep_session`. Questo elimina alla radice il caso — presente nei dati reali — del volo
riportato due volte per errore su leg diverse.

#### 7.2.1 «Pianifica su SimBrief» — precompilato dal sito

Verso Eurocontrol non possiamo mandare nessuno: l'IFPUV non ha API e va pilotato a browser.
Verso **SimBrief invece sì**, ed è meglio, perché è lo strumento che i piloti usano davvero.

SimBrief espone una *dispatch API* che accetta le opzioni di volo tramite un **form HTML**
(`id="sbapiform"`) inviato con `simbriefsubmit()`: si valorizzano `orig`, `dest`, `type`,
`route`, `altn`, `callsign`, `deph`/`depm` e l'utente atterra sulla pagina di dispatch già
compilata. Non serve autenticazione per mandarci il pilota — la chiave API serve solo a chi
vuole poi *rileggere* l'OFP generato, cosa che a noi non interessa.

Sulla pagina di ogni leg mettiamo quindi un pulsante **«Pianifica su SimBrief»** che porta con
sé tutto quello che il sistema già sa: partenza, arrivo, rotta prescritta se c'è, alternato se
obbligatorio, callsign coerente col pattern del tour, tipo di aeromobile fra quelli ammessi.
Il pilota arriva su SimBrief con il volo impostato e da lì fa la sua validazione come è abituato.

> Nota di implementazione: essendo un **form POST**, non un semplice link, va generato lato
> client con i campi nascosti; e i parametri vanno rigenerati se il Tour Manager modifica la
> leg. Da verificare in fase di sviluppo se i termini d'uso di SimBrief pongono condizioni al
> referral automatico da siti terzi.

**Cosa NON facciamo.** Niente validazione della rotta lato sito: resta responsabilità del
pilota. Al momento dell'invio del report facciamo solo i controlli che costano zero perché
sono locali — pattern del callsign, tipo di aeromobile ammesso, alternato richiesto. Nessun
traffico verso Eurocontrol generato dal sito.

#### 7.2.2 Un reject non fa cadere quello che c'era sopra

Quando la leg 5 viene rigettata, il pilota nel frattempo ha già volato la 6 e la 7 — magari
mentre il validatore stava scrivendo la decisione. La politica è netta: **quelle leg restano
ammissibili**. Il criterio è temporale e verificabile:

```
Una leg volata dopo una leg poi rigettata resta ammissibile se
    decollo  <  decided_at + grace

grace: tolleranza configurabile (`reject_grace_minutes`), pensata perché al momento
       della decisione il pilota può essere in volo — e su un lungo raggio lo è per ore
```

Un volo già in aria quando arriva la decisione è coperto per costruzione (il suo decollo è
*precedente* a `decided_at`). La tolleranza serve per quello che decolla poco dopo, prima che il
pilota abbia potuto leggere la mail. Oltre quella finestra il pilota sapeva, o poteva sapere, e
le leg volate dopo non sono più coperte.

**Il reject apre un buco, non riavvolge il nastro.** La leg 5 torna «da rivolare» e il tour non è
completo finché quel buco non è colmato, ma la 6 e la 7 restano accettate e il pilota non perde
giornate di volo per un ritardo di validazione che non dipende da lui.

**Corollario generale, e vale la pena scriverlo come principio:** la progressione si sblocca
sul **riportato**, non sull'**accettato**. È già così di fatto — nei dati reali un pilota ha
venti leg in `Pending` e ha continuato a volare — ma finora era una conseguenza del sistema, non
una scelta. Renderla esplicita evita l'alternativa assurda: un pilota fermo cinque giorni perché
la coda di validazione è lunga.

Ne discendono tre cose, tutte nella stessa direzione:

| Dove | Regola |
|---|---|
| **Sblocco delle leg** (tour `sequential`) | Sulla leg **riportata**, non accettata |
| **Atomicità delle rotazioni** (`exclusive`) | Una rotazione conta come chiusa quando le sue leg sono state **volate e riportate**: un esito pendente o un buco da rivolare non impediscono di aprirne un'altra |
| **Completamento del tour e award** | Qui invece serve l'**accettazione**: il tour è completo quando ogni leg ha un PIREP accettato |

La distinzione è quella giusta: la **latenza di validazione non deve mai fermare il pilota**, ma
non deve nemmeno regalargli un award che non ha guadagnato.

**Un'accortezza che rende la regola onesta:** la mail di feedback deve partire **subito** alla
decisione. Concedere una finestra di tolleranza ha senso solo se la notifica è immediata;
altrimenti la finestra non misura «quando il pilota poteva sapere», misura quando qualcuno si è
ricordato di dirglielo.


#### 7.2.3 Il PIREP diventa un modulo strutturato

Il parsing del formato `High speed approved by LIXX_APP` (§8.4) è un rattoppo: legge con una
regex una cosa che il pilota ha scritto in prosa perché non aveva un posto migliore dove
metterla. La risposta giusta non è una regex migliore, è **dargli i campi**.

Oggi il PIREP ha due campi liberi (`comment_1`, `comment_2`) in cui finisce tutto, e nemmeno
sempre negli stessi: il validatore ha un parametro `comment_field_for_procedures` per ricordarsi
se un certo tour usa il primo o il secondo. È lo stesso problema del campo `User-Info`, in
miniatura.

**Il modulo di invio proposto:**

| Campo | Tipo | Precompilato da | Alimenta |
|---|---|---|---|
| **SID** | testo, formato validato | commento/parsing se presente | check 10 |
| **STAR** | testo | idem | check 10 |
| **IAP** (avvicinamento) | testo + **pista** | pista rilevabile dalla traccia | check 10, `landing_runway` |
| **ATC contattati** | multi-selezione | **la lista di chi era online** nella finestra del volo, dall'archiver | check 12, GR16 |
| **Alta velocità autorizzata** | spunta + posizioni ATC | — | esenzione, §7.2.4 |
| **Disconnessioni** | righe `da`–`a` UTC + motivo | **i buchi rilevati nella traccia** | check 2, GR7 |
| **Manovre richieste** | spunte generate dalla leg | — | §7.1.4 |
| **Note** | testo libero | — | il validatore |

Cosa cambia davvero:

- **`PROC_NOT_DECLARED` smette di esistere.** Sei occorrenze in tre mesi nel campione, e sono
  tutte «ho dimenticato di scriverlo». Con campi obbligatori per i voli IFR/Y/Z il modulo non si
  invia finché non sono compilati.
- **`comment_field_for_procedures` sparisce.** Non serve più sapere in quale campo libero un
  tour mette le procedure: c'è un campo che si chiama SID. Un parametro in meno da configurare
  per ogni tour, e le regex del bookmarklet vanno in pensione con lui.
- **Le disconnessioni diventano confrontabili.** GR7 chiede di dichiararle con gli orari UTC:
  oggi si scrivono in prosa e il validatore le legge a occhio. Con righe strutturate il check 2
  confronta **dichiarato contro rilevato** e segnala solo quando non tornano.
- **GR16 diventa meno cieco.** Non sapremo mai se il pilota ha *parlato* con l'ATC (§5.1 della
  proposta ruleset), ma sapremo che cosa **dichiara** e chi era **effettivamente online**. Un
  pilota che dichiara un controllore che non c'era, o che non ne dichiara nessuno mentre tre
  erano connessi sulla sua rotta, è un caso che il validatore vede subito invece di doverlo
  cercare.

**Il modulo è generato dal ruleset.** Un tour VFR non chiede SID e STAR; un tour senza procedure
obbligatorie non mostra quei campi; una leg con manovre richieste aggiunge le sue spunte. Lo
stesso oggetto che guida la validazione genera il modulo — il che garantisce, per costruzione,
che **al pilota venga chiesto esattamente ciò che verrà verificato**. È forse la proprietà più
utile di tutto il disegno: oggi il pilota deve dedurre dal regolamento cosa gli serve scrivere.

**E si precompila.** Come per la scelta del volo (§7.2), il principio è che il pilota **conferma**
invece di digitare: la pista di atterraggio si ricava dalla traccia, i controllori online li
sa l'archiver, le disconnessioni sono i buchi nella traccia. Il pilota corregge quello che è
sbagliato.

> I due campi liberi non spariscono del tutto: restano come **Note**, per tutto ciò che non ha
> un campo. Ma smettono di essere il posto dove sta l'informazione, ed è la stessa medicina che
> stiamo somministrando al dossier del pilota.

#### 7.2.4 Le esenzioni hanno un perimetro dichiarato

L'autorizzazione dell'ATC all'alta velocità **non è un lasciapassare generico**: copre il limite
dei 250 kt sotto FL100 (GR14) e i vincoli di velocità pubblicati sulle procedure, e nient'altro.
Non giustifica una rotta sbagliata, un livello semicircolare errato, e tantomeno il simulatore
a velocità doppia.

Nel ruleset ogni esenzione dichiara quindi **quali check può declassare**:

```jsonc
"exemptions": {
  "atc_high_speed": {
    "field": "high_speed_approved_by",        // spunta + posizioni ATC
    "downgrades": ["CHK_09_SPEED_250", "CHK_10_PROCEDURE.speed_constraints"],
    "to_severity": "info",
    "requires": "almeno una posizione ATC indicata, che risulti online nella finestra del volo"
  }
}
```

Due proprietà che vale la pena avere fin da subito: l'esenzione **è verificabile** — la
posizione ATC dichiarata dev'essere davvero stata online, altrimenti resta violazione — e il suo
effetto è **circoscritto e scritto**, invece di dipendere da quanto il validatore di turno
interpreta larga la concessione.

#### 7.2.5 «Da correggere»: il terzo esito, e come se ne esce (ADR-053)

`to_modify` è un **rifiuto dei dati, non del volo**: separa «hai volato male» da «hai scritto
male». Nel sistema di HQ esisteva senza una via d'uscita, e infatti è morto — 2 casi su 6.975.

```
 DECISIONE «To be modified»     status: in_review → to_modify
   ├─ motivo obbligatorio (ADR-008), e una riga di dossier con severita' `info`:
   │  non conta verso nessuna soglia, non pesa sulla recidiva
   ├─ mail al pilota SUBITO, con che cosa correggere e entro quando
   └─ il lease si chiude: nessuno lo tiene mentre la palla e' al pilota

 IL PILOTA CORREGGE           status: to_modify → submitted
   ├─ lo STESSO PIREP: `open_key` include `to_modify`, quindi il server rifiuta
   │  un secondo PIREP aperto sulla stessa (pilota, leg)
   ├─ puo' cambiare il volo rivendicato (ADR-017) e i campi dichiarati del
   │  modulo; NON la leg — quella si corregge ritirando e riportando
   └─ rientra dalla cima: validazione automatica, poi la coda COMUNE, non
      il validatore che l'aveva rimandato

 NESSUNO CORREGGE             status: to_modify → withdrawn, alla scadenza
   └─ `decided_at + modify_deadline_days` (default 7). Non e' la macchina che
      rigetta un volo (ADR-035): chiude una richiesta senza risposta, e
      `withdrawn` non lascia niente nel fascicolo
```

**Il termine della correzione parte dalla richiesta, non dal volo.** Deve: la latenza di
validazione misurata è di cinque giorni in media e fino a 13,6, quindi al momento della
richiesta il termine di riporto è già speso. Sono due orologi diversi e vanno tenuti tali.

Serve **un lavoro periodico** che porti a `withdrawn` i `to_modify` scaduti, con lo stesso
scrupolo del poller ATC: un battito, altrimenti il giorno che smette di girare non se ne accorge
nessuno.

### 7.3 Eventi

Un evento è un oggetto di calendario agganciabile a leg e tour. Tre usi:

| Uso | Effetto |
|---|---|
| **Leg a finestra** | La leg è valida solo tra `starts_at` e `ends_at`; il *check 1* del validatore usa questa finestra |
| **Bonus punti** | Moltiplicatore o bonus fisso sui punti delle leg volate nella finestra |
| **Mini-tour evento** | Un tour con `completion_mode = any_n` e periodo coincidente con l'evento |

Il **report di partecipazione a un evento segue la stessa dinamica della leg** (§7.2): il
pilota dichiara la partecipazione e il sistema propone il volo che ritiene corrispondente,
con la finestra dell'evento al posto del periodo del tour e i suoi aeroporti al posto di
dep/arr della leg.

**Anche i controllori partecipano — ma con award separati.** A un evento si può contribuire
volando *o* controllando, e le due cose **non** confluiscono nello stesso riconoscimento: *Event
PILOT* ed *Event ATC* sono award distinti, con conteggi distinti. È la differenza con l'Online
Day, dove volare e controllare portano allo stesso punto (§7.5).

```
Evento ──┬── partecipazione PILOTA  → punti evento (pilota) → soglie → award «Event PILOT»
         └── partecipazione ATC     → punti evento (ATC)    → soglie → award «Event ATC»
```

La partecipazione ATC si verifica come per l'OD: minuti di connessione su posizioni ammesse
dentro la finestra dell'evento, con la stessa meccanica di proposta e lo stesso fallback
manuale.

**Predisposizione al collegamento con la sezione eventi del sito** (che oggi non esiste
ancora, ma è prevista): l'entità `event` nasce con `source` (`local | external`) ed
`external_ref` nullable. Quando la sezione eventi del sito divisionale sarà pronta, gli eventi
verranno letti da lì e questo sistema si limiterà a sincronizzarli — si aggiunge un adattatore,
nessuna migrazione di schema e nessun ripensamento del modello. È una riga di tabella oggi che
evita una riscrittura domani.

### 7.4 Award: dal calcolo alla mail

```
[cambio stato PIREP] ──► AwardEligibilityService
        │                    valuta i criteri dichiarativi di ogni award attivo
        ▼
   nuova AwardProposal (status = eligible)
        │
        ▼
[coda "Award da proporre"]  ← l'Award Officer la vede con evidenze allegate
        │   ▸ seleziona uno o più piloti  ▸ anteprima mail  ▸ invia
        ▼
   outbox_message (dedupe_key = award+tier+vid)  ──►  mail all'assegnatario
        │
        ▼
   status = mail_sent  ──►  [Officer marca] granted / declined  ──► profilo pilota
```

Nessuna assegnazione automatica: il sistema **propone, documenta e traccia**. Quello che oggi
è la riga `ALREADY AWARDED AS: BRONZE, SILVER, GOLD, PLATINUM` diventa uno stato interrogabile.

#### 7.4.1 Gli award esistono già: noi li colleghiamo

Gli award **non si definiscono nel sistema**: esistono su IVAO e si recuperano dalla sua API.
Quello che la divisione fa qui è **associare un award a un tour o a una soglia**, e nient'altro.

```
[catalogo award IVAO]  ──sync──►  award_catalog (id, nome, descrizione, icona)
                                        │
                       il Tour Manager collega:
                                        │
   tour «Dangerous Airports 2027» ──────┼──► award X            (al completamento)
   Online Day, ciclo 2026-2027 ─────────┼──► 10 punti  → award Y
                                        ├──► 25 punti  → award Z
                                        └──► 50 punti  → award W
```

Le **soglie sono configurabili dal Tour Manager** e ognuna punta a un award del catalogo. Il
motore di eleggibilità confronta i punti maturati con le soglie e produce le proposte.

Le mail vanno **al solo assegnatario**, che è un parametro di divisione: per l'Italia
`it-membership@ivao.aero`, per altre divisioni il rispettivo dipartimento. Nessuno in copia.

> L'endpoint award dell'API v2 non è documentato nel wiki pubblico: `api.ivao.aero/docs`
> risponde 403 senza sessione. Va guardato da browser autenticato in fase di sviluppo. Se
> l'elenco non fosse esposto, il ripiego è un catalogo locale importabile da CSV — il modello
> non cambia, cambia solo la sorgente.

### 7.5 Online Day e attività ricorrenti — il caso *interamente* automatico

L'Online Day si svolge ogni settimana nello stesso giorno alla stessa ora — per IVAO Italy il
**lunedì dalle 21:00 alle 23:00 ora locale**, ma è un parametro come tutti gli altri — e la
regola per ottenere il punto è **oggettiva e misurabile**. Non serve un giudizio umano: serve interrogare
il tracker. È l'unico flusso del sistema che può essere completamente automatico, e la verifica
**non tocca l'agent** — niente navdata, niente Eurocontrol, solo l'API IVAO. Gira sul server e
funziona sempre, anche in una divisione che non ha installato nulla in locale.

#### 7.4bis Diversion: una leg in più tratte (ADR-042)

Un pilota parte da A verso B, trova maltempo, dirotta su C, poi vola C→B. Ha fatto la cosa
giusta, e col modello «una leg = un volo» si vedrebbe rifiutare la leg. Quindi: **una leg si vola
in una o più tratte**, un PIREP solo, una riga di `pirep_flight` per tratta.

La leg è completa quando la prima tratta parte da A, l'ultima arriva a B, e le tratte si
concatenano. Il concatenamento **non è un controllo applicativo**: ogni tratta dichiara da quale
riparte e una FK composita `(pirep_id, prev_seq, dep_icao) → pirep_flight (pirep_id, seq,
arr_icao)` pretende che la sua partenza sia l'arrivo di quella.

| Parametro | Dove | Default |
|---|---|---|
| La diversion è permessa | `tour.allow_diversion` | sì |
| Tempo per ripartire da C | `tour.diversion_max_gap_hours` | 168 (sette giorni) |
| Stesso aeromobile | check di livello A | obbligatorio |
| Motivo del dirottamento | `pirep_flight.divert_reason` | obbligatorio, da elenco |

**In validazione**: i check di volo si applicano **per tratta**; il callsign può cambiare fra le
due; la rotta prescritta vale sulla prima tratta e degrada a informativa; il tetto giornaliero
conta **una** leg comunque; e un check nuovo, gratuito, chiede se il dirottamento è avvenuto
**sull'alternato dichiarato** — il campo e il controllo esistono già.

**Le regole di leg (§7.1.3)** portano ciascuna un `on_diversion`. Il criterio: *la diversion
scusa ciò che ha causato, non ciò da cui fa comodo essere scusati*.

| Valore | Significato | Per quali regole |
|---|---|---|
| `carry` | si applica come scritta, sull'unione delle tratte | `landing_runway`, `procedure_required`, `full_stop_required`: la diversion non le tocca — si atterra comunque a B, sulla pista giusta, con la STAR giusta |
| `waive` | non si valuta, e il rapporto **dice perché** | `overfly`, `altitude_band`: la deviazione le rende impossibili. Non è ignorarle in silenzio: il validatore vede che c'era una regola e perché non conta |
| `soften` | si valuta, ma l'esito peggiore è `warning` | `avoid` e gli ambigui: la diversion *può* aver causato la violazione, ma il pilota potrebbe anche averla ignorata |

**Default `soften`**, per le regole il cui autore non ci ha pensato: non trasforma mai un
comportamento corretto in un rifiuto.

**Il rischio da sorvegliare**: la diversion è un modo legittimo di spezzare qualunque leg in due
voli più corti, e nessuno può provare che il maltempo non ci fosse. La difesa non è un controllo:
il motivo è obbligatorio e strutturato, il PIREP arriva marcato (`pirep.is_diverted`), e il numero
di diversion per pilota nella stagione si vede nel dossier — per accorgersi di chi dirotta
sempre, non per punire chi dirotta.

> **Il regolamento pubblicato è [`REGOLAMENTO_OD.md`](./REGOLAMENTO_OD.md)** (scritto il
> 28/08/2026, bozza per il FOD). Questa sezione descrive **come** il sistema lo applica; quel
> documento dice **che cosa** è dovuto al membro. Se i due divergono, vince il regolamento —
> ed è il regolamento che va cambiato per primo, non il codice.

#### 7.5.1 La regola, interamente parametrica

Nessun numero è cablato nel codice: ogni divisione descrive il proprio OD in
`recurring_activity.rules_json`. Quello italiano — **lunedì 21:00–23:00 LT** — è una
configurazione fra le tante.

La regola italiana, in una riga: **basta che il decollo *oppure* l'atterraggio avvenga in
territorio italiano fra le 21:00 e le 23:00 LT, che l'airborne time totale sia almeno un'ora e
che il volo sia portato a termine** (parte da A e atterra davvero a B). Del resto del volo non
importa nulla: può essere decollato prima delle 21 o atterrare dopo mezzanotte.

> **Il puro sorvolo non vale** (deciso il 28/08/2026). Un Parigi-Atene che attraversa lo spazio
> aereo italiano durante la finestra **non** aggancia l'OD: servono partenza o arrivo in
> territorio. Non è un dettaglio di comodo — è ciò che tiene il check a **livello A**, dove sono
> due ICAO da confrontare; l'alternativa vorrebbe intersecare la traccia con le shape dei settori
> a ogni verifica. `anchor_in_territory` resta configurabile perché un'altra divisione può
> scegliere diversamente, ma per l'Italia la risposta è questa.

L'ora si **somma fra i voli ammissibili**: due voli da mezz'ora, entrambi agganciati, danno il
punto.

```jsonc
{
  "schedule": {
    "weekday": "monday",
    "local_start": "21:00",          // ORA LOCALE, non UTC: vedi nota sull'ora legale
    "duration_minutes": 120,
    "timezone": "Europe/Rome"
  },

  "eligibility": {
    "anchor": "takeoff_or_landing",  // l'evento che "aggancia" il volo all'OD
    //  takeoff_or_landing   decollo O atterraggio dentro la finestra   ← Italia
    //  takeoff_only / landing_only
    //  airborne_overlap     basta che una parte del volo cada dentro
    //  at_division_airport  basta essere a un aeroporto della divisione durante
    //                       la finestra, indipendentemente da quando si vola
    "anchor_in_territory": true,     // l'evento di aggancio dev'essere in territorio
    "spill_before_minutes": null,    // null = NESSUN LIMITE: il volo può essere
    "spill_after_minutes":  null,    //        iniziato prima / finito dopo, non importa
    "require_completed_flight": true // decollo da A + atterraggio VALIDO a B
  },

  "counting": "full_flight",         // un volo ammissibile conta PER INTERO
  "pilot":  { "min_total_minutes": 60 },   // sommabili su più voli
  "atc":    { "min_total_minutes": 60,
              "positions": ["DEL","GND","TWR","APP","CTR","FSS","MIL"] },

  "territory": {
    "mode": "icao_prefix_or_ground",
    "icao_prefixes": ["LI"],
    "source": "atc_sectors",         // poligoni dalle shape dei settori — §7.5.6
    "sector_callsigns": ["LIMM_CTR","LIRR_CTR","LIBB_CTR","LIPP_CTR"],
    "min_ground_minutes": 3          // IT usa 3; altre divisioni 5 — configurabile
  },

  "points_per_occurrence_per_member": 1  // vola *e* controlla ⇒ comunque UN punto
}
```

**L'aggancio, non la finestra estesa.** Quello che rende un volo ammissibile non è "stare
dentro" un intervallo allargato da buffer, ma il fatto che **un evento** — il decollo o
l'atterraggio — cada dentro la finestra e in territorio. I buffer diventano quindi
`spill_*`, cioè un limite *facoltativo* a quanto il volo può debordare, e per l'Italia valgono
`null`: nessun limite. Con questa formulazione i due casi reali si spiegano da soli, senza
inventare finestre allargate:

```
decollo 20:00 LT → atterraggio 21:20 LT in Italia    aggancio = ATTERRAGGIO, in finestra ✓
                                                     80 min airborne ✓  volo concluso ✓   → OK

decollo 22:30 LT dall'Italia → atterraggio 24:00 LT  aggancio = DECOLLO, in finestra ✓
                                                     90 min airborne ✓  volo concluso ✓   → OK
```

**Il vincolo territoriale ha due strade, in OR.** La prima è banale e copre quasi tutto:
l'aeroporto dell'evento di aggancio ha ICAO che inizia per `LI`. La seconda serve per il resto
— campi non censiti, aviosuperfici, atterraggi fuori campo — e si verifica sulla traccia:
l'aeromobile dev'essere **al suolo dentro il poligono del territorio divisionale per almeno
`min_ground_minutes`** (3 per l'Italia, 5 per altre divisioni: è un parametro). Il poligono si
ricava dalle shape dei settori ATC pubblicate da IVAO, senza dati da procurarsi a mano — §7.5.6.

**Volo portato a termine, e la guardia contro i crash.** `min_ground_minutes` non è un
dettaglio: una traccia che tocca terra a 180 kt e finisce lì, o che semplicemente si
interrompe, non è un atterraggio. Da qui esce una definizione unica di **atterraggio valido**
— discesa, velocità al suolo sotto la soglia di parcheggio, permanenza al suolo per almeno N
minuti — che serve all'OD e, identica, ai PIREP dei tour, dove diventa il check 17 e alimenta
il reason code `NO_LANDING` già presente nel vostro storico reale. Una regola sola, tre usi:
ammissibilità OD, vincolo territoriale, `NO_LANDING`.

> **Ora legale — la trappola classica.** L'OD è definito in **ora locale** (21:00 a Roma), non
> in UTC: d'inverno sono le 20:00Z, d'estate le 19:00Z. Per questo lo *schedule* conserva
> `local_start` più `timezone`, e ogni **occorrenza** materializzata calcola e memorizza la
> propria finestra in UTC secondo le regole valide *a quella data*. Chi salva l'orario già
> convertito in UTC scopre il problema l'ultima domenica di marzo, con i piloti che
> protestano.

#### 7.5.2 Il riporto automatico è una **preferenza permanente**, non un opt-in per evento

Questo è il punto in cui la meccanica differisce da quella dei tour, ed è la regola che avete
già oggi: la casella «riporto automatico l'Online Day» si può spuntare quando si vuole, ma
**vale dall'occorrenza successiva**.

```
flag spuntato  ──►  effective_from = prima occorrenza il cui window_from
                    è successivo al momento della spunta

  spunto lunedì durante l'OD, o subito dopo   →  vale dal lunedì seguente
  l'OD in corso                               →  va riportato a mano
```

Chi non ha la preferenza attiva usa il **report manuale dell'OD**, che riusa la stessa
meccanica di proposta della §7.2: il sistema cerca i voli del membro con lo stesso criterio di
aggancio della §7.5.1 — decollo o atterraggio dentro la finestra e in territorio — e gli propone
quelli ammissibili, già con i minuti conteggiati.

#### 7.5.3 Il flusso

```
[ricorrenza settimanale]  →  occorrenze materializzate in anticipo
        │
        ├─ membri con preferenza attiva  →  inclusi automaticamente
        └─ altri                         →  report manuale con proposta
        │
        ▼  (finestra chiusa + ritardo di sicurezza perché il tracker si assesti)
   VERIFICA AUTOMATICA lato server
        │   pilota: somma minuti airborne dei voli ammissibili
        │           (confermato 28/08/2026: due voli da 30' danno il punto;
        │            ogni volo conta solo se tocca lo spazio aereo italiano
        │            ed è dentro la finestra dell'OD)
        │   ATC:    somma minuti sulle posizioni ammesse
        │   (le sessioni spezzate da disconnessione si sommano)
        ▼
   ┌─ requisito raggiunto → PUNTO ASSEGNATO AUTOMATICAMENTE
   │        └─ soglia award superata? → AwardProposal → mail SOLO all'assegnatario
   └─ non raggiunto → esito «not_met» con i minuti conteggiati e i voli considerati,
                      visibile al membro, che può contestare → coda staff
```

**Il punto è automatico, l'award no.** È la distinzione che tiene insieme automazione e policy
IVAO: il punto OD misura un fatto oggettivo e si assegna da solo; al superamento della soglia
il sistema si limita a notificare chi assegna l'award, e nessun altro in copia.

#### 7.5.4 Il ciclo pluriennale

I punti OD non si accumulano all'infinito: si contano su un **ciclo**, per l'Italia **biennale**
(l'attuale è 2026-2027), al termine del quale il conteggio riparte da zero. Durata e data di
inizio sono configurazione (`cycle_years`, `cycle_start`), perché un'altra divisione potrebbe
usare cicli annuali o triennali.

I punti restano visibili nello storico anche a ciclo chiuso — servono a dimostrare gli award già
ottenuti — ma non concorrono più alle soglie del ciclo corrente. Le soglie e gli award sono
definiti **per ciclo**: cambiando ciclo si possono cambiare senza toccare lo storico.

#### 7.5.5 Fallback manuale e contestazioni

L'automazione deve avere sempre una via d'uscita, su **entrambi** i lati:

| Cosa | Fallback |
|---|---|
| **Invio** | Se il riporto automatico non era attivo, se il tracker ha perso la sessione, o se il membro semplicemente preferisce, resta il **report manuale dell'OD**, con la proposta dei voli e la possibilità di allegare una nota |
| **Verifica** | Ogni esito automatico è **ricalcolabile** su richiesta (`reverify`); se il ricalcolo non basta, la pratica passa a **un validatore**, che decide a mano con motivo obbligatorio |

**La contestazione arriva per mail** (ADR-034, decisione del 28/08/2026): non c'è un modulo nel
portale. Il membro vede l'esito con i minuti conteggiati e i voli considerati; se non è
d'accordo scrive, e **uno staff** — non necessariamente chi ha deciso — porta la pratica a
`disputed` e la lavora. Chi la lavora vede l'evidenza automatica accanto a quella portata dal
membro, decide con motivo obbligatorio, e la decisione resta nell'audit log. Un override non
cancella mai il calcolo automatico: lo affianca, così a distanza di mesi si capisce che cosa è
successo. Vale lo stesso per i tour e per gli award: **un solo canale di ricorso, la mail; un
solo meccanismo dentro il sistema, la revisione**.

> `status = disputed` resta, ma lo mette **lo staff quando riceve la mail**, non il membro da
> una schermata. Ne segue che l'endpoint pubblico di contestazione (§10) non esiste, e che il
> numero dei ricorsi si conta solo se chi apre la revisione registra il canale
> (`pirep_transition.channel = 'email'`). È una colonna: senza, i ricorsi diventano aneddoti.

**Chi rivede non può essere l'interessato** (ADR-033): né sul PIREP né sull'Online Day. È un
vincolo del database, non una regola di condotta.

> **La correzione non è mai automatica.** Una contestazione non fa ricalcolare-e-accettare da
> sola: il ricalcolo produce solo una nuova evidenza, e **l'esito lo decide un validatore, a
> mano**, esattamente come per un PIREP. Vale anche quando il ricalcolo dà ragione al membro: se
> bastasse il ricalcolo, chiunque potrebbe riaprire i propri esiti finché uno non gli torna
> comodo. La coda delle dispute usa quindi lo stesso lease e la stessa concorrenza ottimistica
> della coda di validazione (§7.6): stesso meccanismo, stesse garanzie.

Vale la pena dirlo per esteso perché è la differenza fra un sistema che i membri accettano e
uno che genera malumore: **la macchina calcola, ma non ha l'ultima parola.**

#### 7.5.6 Il territorio divisionale: derivato dalle shape dei settori ATC

Il poligono del territorio **non si carica a mano**: si costruisce dalle shape dei settori ATC
che IVAO già pubblica. Così ogni divisione che forka il progetto ottiene il proprio territorio
dichiarando i callsign dei propri settori d'area — una riga di configurazione, nessun file
geografico da procurarsi e tenere aggiornato.

```jsonc
"territory": {
  "mode": "icao_prefix_or_ground",
  "icao_prefixes": ["LI"],                 // strada rapida: aeroporto della divisione
  "source": "atc_sectors",                 // strada di riserva: poligoni
  "sector_callsigns": ["LIMM_CTR", "LIRR_CTR", "LIBB_CTR", "LIPP_CTR"],
  "refresh_days": 7,
  "extra_polygons": [],                    // override manuale, normalmente vuoto
  "min_ground_minutes": 3
}
```

**Come si recuperano.** Sono gli stessi endpoint che il validatore già usa per il check 12:
`GET /ATCPositions/{callsign}` per le posizioni d'aeroporto e `GET /subcenters/{callsign}` per
le aree. Il poligono sta in **`regionMap`**, lista di `{lat, lng}`.

> ⚠️ **Non usare `regionMapPolygon`**: è la stessa geometria ma in ordine `[lon, lat]`. È una
> trappola già documentata nel validatore, e va riportata tale e quale nell'implementazione C#.

**Solo le posizioni d'area.** `TWR`, `GND` e `DEL` hanno `regionMap` vuoto — sono punti, non
aree — e non contribuiscono al territorio. Bastano `CTR` e `FSS`: le aree terminali (`APP`,
`DEP`) ci stanno già dentro.

**Niente calcolo di unione.** Non serve fondere i poligoni in uno solo: la domanda è sempre
«questo punto sta dentro *almeno uno* dei settori?». Ray-casting con prefiltro sul bounding box,
esattamente come già fa `atc_coverage.py` in Python — a questa scala (decine di poligoni,
poche centinaia di punti) è istantaneo e non richiede una libreria geometrica.

**Una cache sola, due usi — ma due domande diverse.** Le shape finiscono in
`atc_sector_shape`, con refresh settimanale (i settori cambiano di rado) e negative-cache per i
callsign che non esistono. La stessa tabella serve il **check 12**, che ha bisogno degli stessi
poligoni. Attenzione però a non confondere i due usi:

- **Territorio** (OD, vincolo territoriale): si considerano **tutti** i settori della divisione,
  aperti o chiusi che fossero durante il volo. Il territorio italiano non smette di essere
  italiano perché nessuno era connesso su `LIRR_CTR`.
- **Copertura ATC** (check 12): contano **solo** i settori effettivamente online durante il
  volo, presi dall'archiver delle sessioni ATC.

Stessa geometria, criteri di selezione opposti: vanno tenuti separati nel codice, altrimenti si
finisce col dire a un pilota che non era in Italia perché era una notte tranquilla.

**Il limite da conoscere.** Le shape dei settori sono **FIR/UIR**, non confini nazionali: sul
mare si estendono ben oltre la terraferma, e includono enclave come San Marino e la Città del
Vaticano. Per l'uso che ne facciamo va bene — anzi, è desiderabile: la strada dei poligoni è
solo la *riserva* per campi non censiti e atterraggi fuori campo, mentre il caso normale è
risolto dal prefisso ICAO. E un ammaraggio a 200 NM da Cagliari non passa comunque, perché
`require_completed_flight` pretende un atterraggio valido con permanenza al suolo. Se una
divisione volesse confini più stretti, `extra_polygons` permette di sovrascrivere.

### 7.6 Concorrenza: un solo validatore per volta su una leg

Due validatori che aprono lo stesso PIREP e decidono entrambi è un problema reale, e la
soluzione **non** è un lock di database: una revisione umana dura minuti e attraversa più
richieste HTTP, non si può tenere aperta una transazione. Serve un **lease applicativo**.

**1. Presa in carico atomica.** Prendere un PIREP dalla coda è una singola `UPDATE`
condizionata, non un `SELECT` seguito da un `UPDATE`:

```sql
UPDATE pirep
   SET assigned_to_vid = @me,
       assigned_at     = NOW(3),
       lock_expires_at = NOW(3) + INTERVAL 30 MINUTE,
       lock_token      = @token,
       status          = 'in_review'
 WHERE id = @id
   AND status IN ('ready_for_review','in_review')
   AND (assigned_to_vid IS NULL
        OR assigned_to_vid = @me
        OR lock_expires_at < NOW(3));
```

Se `ROW_COUNT() = 0`, qualcun altro ce l'ha: la UI mostra «in revisione da Marco, da 4 min»
invece di aprire il cockpit. Nessuna finestra di gara possibile.

**2. TTL più heartbeat.** Il lock **scade**. Finché il cockpit è aperto, la pagina rinnova il
lease ogni 60 s (`POST /api/staff/pireps/{id}/renew`). Se il validatore chiude la scheda, va
via, o gli si spegne il PC, il lock decade e il PIREP torna in coda da solo. Un lock senza
TTL produce inevitabilmente PIREP bloccati per sempre da chi è andato a cena.

**3. Rilascio esplicito.** Chiudere il cockpit o premere «rilascia» libera subito, senza
aspettare la scadenza.

**4. Concorrenza ottimistica sulla decisione.** Il `POST` della decisione porta il
`lock_token` ricevuto alla presa in carico, e l'`UPDATE` finale è vincolato a
`WHERE id = @id AND lock_token = @token AND status = 'in_review'`. Anche nel caso limite in
cui un lease sia scaduto mentre l'operatore scriveva il commento, la seconda decisione
fallisce pulita con **409 Conflict** — «questo PIREP è stato nel frattempo deciso da
Cristian» — invece di sovrascrivere silenziosamente.

**5. Idempotenza.** La decisione porta anche una `Idempotency-Key`: un doppio clic o un
retry di rete non scrivono due record nel dossier e non spediscono due mail di feedback.

**6. Il pilota non modifica sotto le mani.** Preso in carico un PIREP, per il pilota diventa
in sola lettura: niente modifiche o ritiri finché il lease è attivo.

**7. Visibilità e sblocco forzato.** La coda mostra chi tiene cosa e da quanto. Solo il Tour
Manager può forzare il rilascio di un lease altrui, e l'azione finisce nell'audit log con
motivo.

#### 7.6.1 La soglia dei warning suggerisce, non decide

Il cockpit mostra in evidenza lo stato disciplinare del pilota — «2 warning attivi su questo
tour, la soglia è 3» — ma **non impone nulla**. Il validatore può decidere di dare un ulteriore
warning invece del reject, per qualunque ragione ritenga valida; il sistema registra che la
decisione si è discostata dal suggerimento e chiede una riga di motivo. Serve a due cose: non
togliere giudizio a chi lo esercita, e rendere leggibile a posteriori perché un caso è stato
trattato diversamente dagli altri.

I **warning si azzerano a fine stagione**: è la regola divisionale, ed è configurabile
(`warning_reset: end_of_season | after_months: N | never`). Oggi la decadenza si fa a occhio
leggendo le date nel testo libero; qui è il sistema a sapere quali warning sono ancora attivi.

E il contatore **resta dentro lo staff**: al pilota si dice che cosa ha sbagliato su quel volo,
mai a che punto è della scala (§3.2).

> Lo stesso schema, con TTL diverso, governa i job dell'agent (§8) e la generazione delle
> occorrenze OD: una sola primitiva — *lease con scadenza e token* — usata in tre punti.

### 7.7 Migrazione: i punti accumulati non si perdono

Cambiare sistema non può azzerare quello che i membri hanno guadagnato. La regola concordata è
netta:

| Cosa | Migrazione |
|---|---|
| **Tour** | Si **riparte pulito** dalla stagione nuova. Lo storico dei tour vecchi si può importare in sola lettura, ma i progressi non si trasportano: i tour vecchi finiscono dove sono |
| **Online Day** | **Si migra.** I punti del ciclo in corso vanno importati, altrimenti chi ne ha 34 ricomincerebbe da 0 |
| **Award eventi** | **Si migrano.** Stesso motivo: i punti *Event PILOT* ed *Event ATC* accumulati restano |
| **Award già assegnati** | Si importano come stato `granted`, con data e assegnatario se noti, così non vengono riproposti |

Tecnicamente è un import verso `points_ledger` con `is_imported = true` e `source =
"legacy:<sistema>"`. Tre accorgimenti che evitano guai:

- **Una riga per membro, non un saldo opaco**: anche se il dato di partenza è un totale, si
  importa come una voce datata e motivata («saldo riportato dal sistema precedente al
  31/12/2026»). Fra un anno qualcuno chiederà da dove viene quel numero, e la risposta dev'essere
  nel sistema, non nella memoria di qualcuno.
- **Import idempotente**: chiave di deduplica su `(vid, source, cycle)`, così rieseguire
  l'importazione non raddoppia i punti. È l'errore classico di queste migrazioni.
- **Le soglie si valutano dopo l'import, non durante**: si carica tutto, si verifica, e solo
  allora si accende il motore di eleggibilità — altrimenti parte una raffica di proposte award
  per riconoscimenti che i membri hanno già ricevuto anni fa.

La sorgente sarà un CSV estratto dal sistema attuale (o dal blob `User-Info`, dove per l'OD i
totali sono scritti a mano nella forma `PILOT SUPPORT AWARD TOTAL: 0 + 78 + 0,0 = 78,0 points`).
Va messo in conto un lavoro di pulizia manuale: è un'operazione una tantum, ma non è a costo zero.


---

## 8. Il motore di validazione

### 8.1 Il problema da risolvere

Il *Tours Validator Instrument* (Python 3.11 + FastAPI, 16 check, ~297 test) oggi si alimenta
con un **bookmarklet** che fa scraping della pagina admin HQ, e gira solo sul PC di chi lo ha
installato con la navdata Navigraph. Va sostituito con un contratto vero — ma soprattutto va
risolto un vincolo che il bookmarklet nascondeva: **una divisione che forka questo progetto e
lo mette sulla propria VM non ha né Navigraph né un tool da installare in locale.** Se la
validazione automatica esiste solo dove c'è un agent completo, il sistema per loro è solo
"l'admin HQ fatto meglio".

### 8.2 Tre livelli di validazione: quanto serve davvero la navdata

Prima di decidere *dove* gira il motore, conviene guardare *cosa* richiede ciascun check.
La risposta è meno pessimista di quanto sembri:

| # | Check | Dati necessari | Livello |
|---|---|---|---|
| 1 | Timing (TOF/LDG, finestra) | tracker | **A** |
| 2 | Disconnessioni | sessioni tracker | **A** |
| 3 | Callsign | piano di volo | **A** |
| 4 | Alternato | elenco aeroporti (fonte libera) | **A** |
| 5 | Tempo al parcheggio | track + GS | **A** |
| 6 | Eurocontrol IFPUV | **browser pilotato** | **C** |
| 7 | Rotta (deviazione) | **waypoint e aerovie** | **B** (versione ridotta in A, §8.2.1) |
| 8 | Livelli semicircolari | track + rotta magnetica (modello **WMM**, libero) | **A** |
| 9 | 250 kt sotto FL100 | track + vento (**Open-Meteo**, libero) | **A** |
| 10 | Procedure SID/STAR/APP | **legs delle procedure** | **B** |
| 11 | Rateo di discesa | track | **A** |
| 12 | Copertura ATC | posizioni ATC (API IVAO) + confini divisionali | **A** |
| 13 | Equipaggiamento / PBN | campi 10 e 18 del FPL | **A** |
| 14 | Rotta VFR | **punti VFR** | **B** |
| 15 | Quote VFR | track | **A** |
| 16 | Spazi aerei VFR | poligoni degli spazi | **B** (parziale con OpenAIP) |

**Diciannove check su ventiquattro non toccano dati proprietari.** Servono solo: il tracker IVAO, il
testo del piano di volo, un database aeroporti di pubblico dominio (OurAirports), il modello
magnetico mondiale WMM e il vento di Open-Meteo. Tutta roba che gira su un server qualunque,
senza licenze e senza installazioni.

Il criterio che separa i livelli, in una riga:

> **Guardare la traccia, il piano di volo come testo, gli orari e le posizioni ATC è livello A.
> Trasformare un identificativo scritto dal pilota — un waypoint, una radioassistenza, una
> procedura — in coordinate è livello B.**

Vale la pena tenerla a mente ogni volta che si aggiunge un check: è la domanda «devo risolvere
un nome in un punto?» a decidere dove gira.

Da qui la struttura a **livelli**:

- **Livello A — server.** I diciannove check marcati **A**. Girano nel Tour System, per ogni divisione,
  sempre. Nessun agent, nessuna navdata, nessun browser.
- **Livello B — agent con navdata.** Rotta, procedure, VFR: richiedono Navigraph/Little
  Navmap in locale. Senza agent restano `unavailable` e li fa l'uomo.
- **Livello C — agent con browser.** Solo Eurocontrol. Senza, `unavailable` e si fa a mano
  (§8.4).

Il punto pratico: **una divisione che forka il progetto e non installa niente ottiene comunque
diciannove check automatici su ogni PIREP.** Non è il 100%, ma è la differenza fra un sistema utile
da solo e un sistema che senza IT non serve a nulla.

#### 8.2.1 Cosa si può ancora dire sulla rotta senza navdata

Il check 7 completo (aderenza alla rotta espansa) richiede le coordinate di waypoint e
aerovie e resta di livello B. Ma alcune delle cose che nei dati reali fanno più danno si
rilevano senza sapere dov'è `GILIO`:

- **Rotta copiata dalla leg precedente** — `ROUTE_COPY_PASTE` compare più volte nello storico
  reale, e si trova confrontando la stringa di rotta con quelle dei PIREP precedenti dello
  stesso pilota. Costo: una `SELECT`.
- **Anomalie grossolane della traccia** — confronto della traccia con l'ortodromia
  partenza→arrivo: rapporto distanza volata / distanza diretta, inversioni di rotta,
  zig-zag. Non è una validazione di rotta, ma intercetta l'"albero di Natale" che nel log
  reale è motivo ricorrente di reject.
- **Coerenza sintattica del campo 15** — token malformati, `DCT` a raffica, waypoint
  duplicati consecutivi, livelli fuori formato.

Vanno segnalati per quello che sono — **indizi, non verdetti** — con severità `warning` e
un'etichetta chiara che il check completo non è stato eseguito. Non devono mai produrre un
reject da soli.

### 8.3 L'architettura: motore sul server, agent per il resto

```
┌──────────────────────────────────────────┐        ┌──────────────────────────────────┐
│  Tour System (.NET, VM o Plesk)          │        │  Validator Agent (PC staff)      │
│                                          │        │                                  │
│  ┌────────────────────────────────────┐  │        │  Livello B: navdata Navigraph    │
│  │ Motore livello A  (10 check)       │  │        │  Livello C: Chromium/Playwright  │
│  │ tracker · FPL · OurAirports · WMM  │  │        │                                  │
│  │ · Open-Meteo · posizioni ATC IVAO  │  │        │  POST /jobs/lease   ◄────────────│
│  └────────────────────────────────────┘  │        │  POST /jobs/{id}/partial ───────►│
│                ↓ report parziale         │        │                                  │
│  job livello B/C ────── in coda ─────────│───────►│  heartbeat: capabilities[]       │
│                ↓                          │        └──────────────────────────────────┘
│  report completato quando arriva          │
│  INavdataProvider = none | ourairports    │   ← il giorno in cui Navigraph vi approva
│                   | navigraph_api          │     come dev, il livello B migra qui
└──────────────────────────────────────────┘     cambiando una riga di configurazione
```

Tre conseguenze da mettere per iscritto:

1. **Una duplicazione c'è, e va gestita invece che negata.** Il livello A si implementa in C# nel
   Tour System — l'infrastruttura non può ospitare un processo Python, verificato (§E3 di
   [`VERIFICHE.md`](./VERIFICHE.md)) — mentre lo stesso livello A esiste già in Python nel
   validatore. In modalità **agent** il problema non si pone: l'agent esegue solo B e C. Si pone
   in modalità **standalone**, dove oggi il validatore esegue in locale tutti i suoi 16 check.

   Tre contromisure, nessuna delle quali è «non succede»:

   - **Il server è autoritativo.** In standalone e con rete, l'app chiede al server gli esiti di
     livello A invece di calcolarli; il codice Python del livello A resta come **fallback
     offline, marcato non autoritativo**. Una divergenza diventa una degradazione nota, non un
     verdetto in conflitto.
   - **Corpus di conformità in CI.** I 39 log di `logs/flights/` contengono già input ed esiti
     del motore Python su voli reali: sono casi d'oro pronti. Un job che esegue l'implementazione
     C# sugli stessi casi e confronta trasforma la divergenza in **un test rosso**. Va acceso
     *prima* del primo check in C#.
   - **Riscrittura per frequenza.** I sei check leggeri (~430 righe) prima; i due pesanti —
     livelli semicircolari e 250 kt, che trascinano profilo verticale, stack meteo e modello
     magnetico per ~1.500 righe — restano `unavailable` sul server e li fa l'agent finché non
     arrivano.

   > Per una divisione che forki su una VM propria con shell, la strada corta resta aperta: far
   > girare il motore Python come agent `capabilities: ["A"]`. La capacità `A` va tenuta nel
   > contratto anche se IVAO Italy non potrà usarla.
2. **Il server passa i dati, l'agent non li ricerca.** Track, sessioni e piano di volo li ha
   già recuperati il server per il livello A: viaggiano nel job. L'agent non interroga l'API
   IVAO e non ha bisogno di credenziali IVAO proprie.
3. **`INavdataProvider` esiste anche lato server**, con implementazione `none` di default —
   esattamente come il `navdata_provider` intercambiabile che hai già in Python. Il giorno in
   cui arriva l'approvazione Navigraph si aggiunge il provider `navigraph_api`, il livello B
   passa sul server e gli agent diventano opzionali. Nessuna riscrittura, una voce di
   configurazione.

### 8.4 Il vincolo Eurocontrol: nessuna API, un browser pilotato

Eurocontrol **non espone API**. La validazione IFPUV si ottiene solo guidando un Chromium sul
*Free Text Editor*, come già fa il validatore. Conseguenze:

**a) Non è ospitabile sul server.** Un browser pilotato su Plesk condiviso è impraticabile, e
sarebbe traffico automatizzato da un IP condiviso verso Eurocontrol. Resta sul PC dello staff,
dove è già installato e configurato.

**b) Il job si spezza per stadi.** Il check Eurocontrol impiega secondi o decine di secondi e
non è parallelizzabile: non deve tenere in ostaggio gli altri ventitré.

```
server        → livello A (10 check)         ~ subito, report pubblicato
agent stage B → rotta, procedure, VFR        ~ secondi, aggiorna il report
agent stage C → Eurocontrol, un volo alla volta, browser
```

Il cockpit mostra `CHK_06 — validazione IFPS in corso…` e la riga si completa da sola.

**c) `CHK_06 = unavailable`, mai `fail`,** se l'agent non ha Playwright installato, se
Eurocontrol è irraggiungibile o se il DOM cambia. La riga dice esplicitamente **«da verificare
a mano»** e il validatore incolla il piano nell'IFPUV come fa oggi. Nessuno viene respinto per
un guasto della nostra infrastruttura.

#### 8.4.1 La cache IFPS: cosa può e cosa non può fare

> **Correzione rispetto alla v0.2.** In quella stesura la cache per hash del piano di volo era
> presentata come il guadagno principale dell'integrazione. È sbagliato, e il motivo è
> sostanziale: **le restrizioni IFPS cambiano a ogni ciclo AIRAC (28 giorni), e molte sono
> attive solo in certi giorni o in certe fasce orarie** — tipicamente lunedì-venerdì contro
> sabato-domenica. Lo stesso identico piano può essere valido oggi e rifiutato fra tre
> settimane, o valido di sabato e rifiutato di mercoledì. Una cache con chiave "solo rotta"
> restituirebbe verdetti falsi.

La cache resta utile, ma con una chiave onesta e un'aspettativa ridimensionata:

```
chiave = hash( rotta normalizzata + dep + dest + altn + tipo aeromobile
               + equipaggiamento + PBN + livello richiesto )
       + ciclo AIRAC
       + classe di giorno   (feriale | fine settimana | festivo)
       + fascia oraria EOBT (bucket di 1 h)

scadenza = fine del ciclo AIRAC corrente
```

Con questa chiave il beneficio è reale ma circoscritto: **piloti diversi che volano la stessa
leg nello stesso ciclo, nella stessa fascia serale, in giorni dello stesso tipo** — che su un
tour divisionale è un caso frequente, ma non è "duecento voli, una sola sessione di browser"
come avevo scritto. Diciamo una riduzione sensibile, non un ordine di grandezza.

Due accorgimenti che valgono più della cache stessa:

- **Deduplica in coda.** Se in coda ci sono più job con la stessa chiave, ne gira **uno** e il
  risultato serve tutti. Nessun rischio di verdetto stantio, perché la finestra è di minuti.
- **Validare con l'EOBT reale del volo, non con "adesso".** Le restrizioni sono orarie: un
  volo delle 21:30 va validato come volo delle 21:30. È anche ciò che rende la chiave di cache
  corretta per costruzione.

E un limite da conoscere e accettare: **l'IFPUV valida contro l'AIRAC corrente, non contro
quello di allora.** Un PIREP revalidato dopo un cambio ciclo può dare un esito diverso da
quello che avrebbe dato al momento del volo. È un motivo tecnico in più a favore della regola
dei 7 giorni (§7.2) e dell'esecuzione dello stadio C appena il PIREP arriva. Il report registra
sempre `airac_cycle`, così se qualcuno rilegge la pratica sei mesi dopo sa contro cosa è stata
validata.

### 8.5 Il contratto

Il job è **autosufficiente**: contiene già la traccia e il piano di volo recuperati dal
server per il livello A, così l'agent non interroga l'API IVAO e non ha bisogno di credenziali
IVAO proprie. `stages` dice cosa deve eseguire.

**Job (server → agent)**:

```json
{
  "job_id": "01J...",
  "pirep": {
    "id": 84422, "pilot_vid": 663929, "pilot_name": "Marco Silingardi",
    "flight_date": "2026-06-04", "callsign": "OSE120",
    "tof_declared": "05:49Z", "ldg_declared": "08:06Z",
    "comment_1": "…", "comment_2": "SID LURO5Q\nSTAR KOPA1B",
    "ivao_session_ids": [12345678]
  },
  "leg": { "no": 20, "dep": "LFKJ", "arr": "LGMT",
           "prescribed_route": null, "window": null,
           "aircraft_allow": ["C25C"], "callsign_patterns": ["OSE*"] },
  "tour": { "id": 3202, "name": "Dangerous Airports Tour 2026" },
  "ruleset": { "version": 7, "payload": { "…TourRules…" } },
  "stages": ["B", "C"],
  "flight": {
    "fpl_raw": "(FPL-OSE120-IS -C25C/M-SDE2E3FGHRWXY/LB1 -LFKJ 0545 …)",
    "eobt": "2026-06-04T05:45:00Z",
    "track": [ { "t": "…", "lat": 41.92, "lon": 8.79, "alt": 1200, "gs": 187 }, … ]
  },
  "level_a_findings": [ … ]        // già calcolati dal server, per contesto
}
```

`ruleset.payload` è **esattamente** lo schema `TourRules` già implementato in
`src/models/tour.py`: nessuna riscrittura del motore.

**Risultato (agent → server)** — parziale, riferito agli stadi eseguiti:

```json
{
  "engine_version": "1.8.2", "navdata_cycle": "2608",
  "overall": "warn",
  "findings": [
    { "check_code": "CHK_08_FLIGHT_LEVELS", "severity": "fail",
      "reason_code": "SEMICIRCULAR_LEVELS",
      "detail": { "segment": "GILIO→KAPPO", "flown": "F230", "expected": "odd" } },
    { "check_code": "CHK_09_SPEED_250", "severity": "warning",
      "reason_code": "SPEED_250_EXCEEDED",
      "detail": { "max_ias": 268, "at": "2026-06-04T05:53:10Z" } }
  ],
  "feedback_draft": { "it": "…", "en": "…" },
  "geometry": { "track": [...], "planned_route": [...],
                "vertical_profile": [...], "highlights": [...] }
}
```

Le **geometrie viaggiano insieme al report**: così la revisione si fa interamente dal web,
anche da un PC che non ha il validatore installato — oggi impossibile.

### 8.6 Le regole del tour arrivano dal sito (anche in modalità manuale)

Oggi il validatore legge i tour da `src/tours/tours/*.json` e li sincronizza da un repo
pubblico. Diventa invece **il sito il luogo unico dove le regole esistono**: chi crea il tour
compila il form, e da lì le regole raggiungono ogni consumatore.

Due modalità, stesso schema `TourRules`:

| Modalità | Come arrivano le regole |
|---|---|
| **Agent** (automatica) | Il job porta con sé `ruleset.payload` e la sua versione: nessuna chiamata aggiuntiva, nessuna possibilità di disallineamento |
| **Standalone** (lo staff apre il validatore a mano) | L'app scarica dal sito l'elenco dei tour attivi e i rispettivi ruleset da `/api/sync/*`, autenticandosi con un **token personale di sola lettura** emesso dal Tour Manager (§10.3) — non è una API aperta |

Dettagli che rendono la cosa indolore:

- **`ETag` / `If-None-Match`**: il sync costa una richiesta vuota quando non è cambiato nulla.
- **Cache locale su disco**: il validatore funziona anche offline, con le ultime regole viste
  e un avviso «regole del <data>, non verificate».
- **Versionamento**: ogni report registra `ruleset_version`; a distanza di mesi si può
  rivalidare un volo con le regole *che erano in vigore allora*, che è ciò che serve quando
  un pilota contesta una decisione.
- **I JSON locali restano** come fallback e per i tour sperimentali di chi smanetta: se un
  `id` non esiste sul sito, vale il file locale.
- **Il token è personale e revocabile**: chi lascia lo staff smette di sincronizzare. Le regole
  di un tour contengono le tolleranze esatte, che è esattamente ciò che non deve circolare
  fuori dallo staff (§10).

Il guadagno pratico: le tolleranze di un tour si cambiano in un form, una volta, e valgono
immediatamente per tutti i validatori — invece di essere ricopiate a mano in una decina di
file JSON su una decina di PC diversi.

### 8.7 Cosa cambia nel validatore esistente (poco)

| Componente attuale | Modifica |
|---|---|
| Bookmarklet | **Sostituito** da `agent_client.py`: polling `lease` + `partial`/`result` |
| Esecuzione dei check | In modalità **agent** esegue solo i livelli **B e C**. In modalità **standalone** con rete chiede al server gli esiti di livello A; senza rete li calcola in locale, marcati **non autoritativi** (§8.3) |
| Recupero dati IVAO | In modalità agent **non serve**: traccia e FPL arrivano nel job. Le credenziali IVAO restano solo per l'uso standalone |
| `tour_store.py` + `tours/*.json` | I ruleset arrivano nel job (agent) o dal sito via API (standalone, §8.6); i JSON locali restano come fallback offline |
| `POST /validate` | Invariato — il job runner lo chiama internamente |
| `feedback_generator.py` | Invariato — l'output finisce in `feedback_draft` |
| UI Leaflet locale | Resta per il lavoro "a mano"; in più esporta le geometrie nel report |
| `config.json` | Aggiunge `tour_system_url` e `agent_token` |

Stima: **un modulo nuovo e due punti di innesto**. È il pezzo di integrazione meno costoso
dell'intero progetto, ed è quello che dà il salto di qualità più visibile.

### 8.8 Modalità degradata e assenza di capacità

Il sistema non si blocca mai per assenza dell'agent, e degrada per gradi:

| Situazione | Comportamento |
|---|---|
| Nessun agent online *(caso della divisione che forka)* | **I 10 check di livello A girano lo stesso**, sul server. B e C restano `unavailable` con l'etichetta «da verificare a mano» |
| Agent senza capacità `eurocontrol` | Esegue lo stadio B; lo stadio C resta in coda per un agent capace, oppure scade → `CHK_06 = unavailable`, da fare a mano sull'IFPUV |
| Eurocontrol irraggiungibile o DOM cambiato | `CHK_06 = unavailable`, **mai** `fail`: nessuno viene respinto per un guasto nostro |
| Navdata mancante o ciclo vecchio | I check di livello B sono `unavailable`; l'agent dichiara il proprio `navdata_cycle`, così nella coda si vede a colpo d'occhio chi è indietro |
| Check disabilitato dal ruleset | Esce come `skipped`, con l'indicazione di chi l'ha spento e a quale livello — non come `pass` |
| Verifica Online Day | Non tocca l'agent: gira sul server e funziona sempre (§7.5) |

---

## 9. Architettura tecnica

### 9.1 Stack

| Layer | Scelta | Note |
|---|---|---|
| Runtime | **.NET 10** | ✅ **confermato**: il Plesk della divisione ospita già un sito .NET 10. Piano B se un giorno servisse: .NET 8, oppure deploy self-contained |
| Web | **Blazor Web App** — pagine pubbliche in *static SSR*, back-office *interactive server* | Coerente con `atc.it.ivao.aero`, già in Blazor Server sullo stesso Plesk (§9.7.2) |
| Design system | **Atmosphere** — `@ivao/atmosphere-brand` (token CSS, framework-neutral) | Design system ufficiale IVAO, LGPL-3.0. I componenti React **non** si usano (§9.7.2) |
| Componenti UI | Libreria Blazor da scegliere prototipando (MudBlazor · FluentUI Blazor · Radzen), ridipinta con i token | Servono form, tabelle di lettura e componenti di coda. **Non** una griglia editabile: ADR-028 l'ha tolta |
| ORM | **EF Core 10** + `Pomelo.EntityFrameworkCore.MySql` | Provider di riferimento per MariaDB |
| DB | **MariaDB 11.4.10** | ✅ `SKIP LOCKED` disponibile (da 10.6), colonne generate e `json_valid` presenti. Vedi §6.1 |
| Auth | **IVAO OAuth 2.0 / OIDC** (authorization code + PKCE) | Scope `openid profile email`; ruoli locali |
| Background | `IHostedService` + coda su tabella (`SKIP LOCKED`) | Job validazione, award engine, outbox mailer, sync aeroporti |
| Mail | SMTP Plesk, pattern **outbox** con dedupe e retry | Nessuna mail persa, nessun doppione |
| Log | **Serilog** → file rotativi + tabella per gli eventi di dominio | |
| Mappe | **Leaflet** lato client | Stesso stack del validatore, geometrie già compatibili |
| Dominio | `tours.it.ivao.aero` | Sistema **ufficiale di divisione** |
| i18n | Risorse .NET (`.resx`) + tabelle di traduzione per i contenuti | **EN sempre** + lingue scelte dalla divisione (§9.6) |

### 9.2 Struttura della soluzione

```
IvaoTourSystem.sln
├── src/
│   ├── TourSystem.Domain/          entità, enum, regole di dominio, eventi
│   ├── TourSystem.Application/     use case, servizi (award engine, progress, ruleset merge)
│   ├── TourSystem.Validation/      motore livello A: i 10 check server-side, WMM,
│   │                               provider meteo, INavdataProvider (none|ourairports|
│   │                               navigraph_api) — §8.2
│   ├── TourSystem.Infrastructure/  EF Core, repository, IVAO API client, SMTP, outbox
│   ├── TourSystem.Web/             Blazor Web App: static SSR pubblico + interactive
│   │                               server per il back-office, API, token Atmosphere
│   └── TourSystem.Contracts/       DTO del contratto agent (pubblicabile come pacchetto)
├── tests/
│   ├── TourSystem.UnitTests/
│   └── TourSystem.IntegrationTests/   (Testcontainers → MariaDB reale)
├── db/                              migrazioni EF + seed reason_code
└── doc/                             questo documento
```

### 9.3 Vincoli e accorgimenti Plesk

Punti da verificare **prima** di scrivere codice, perché possono cambiare scelte strutturali:

1. ~~Runtime .NET 10 disponibile?~~ **Verificato**: sul Plesk della divisione gira già un
   sito .NET 10. Resta valido il ripiego *self-contained* se un giorno il runtime sparisse,
   e .NET 8 come alternativa se qualche dipendenza non seguisse.
2. ~~WebSocket attraverso il reverse proxy nginx per Blazor Server.~~ **Verificato sul campo**:
   `atc.it.ivao.aero` è già un Blazor Server su questo Plesk e funziona. Resta l'accortezza di
   configurare il timeout del proxy in modo che non chiuda i circuiti inattivi troppo presto.
3. **L'applicazione va in idle.** Un hosting condiviso può fermare il processo dopo un
   periodo di inattività, e con esso i background service. Contromisure: `alwaysRunning` se
   disponibile, altrimenti un **cron Plesk** che chiama un endpoint `/internal/tick`
   autenticato, che è anche il modo più semplice per rendere deterministico il lavoro batch.
4. ~~Versione MariaDB~~ **Verificata**: 11.4.10, quindi `SKIP LOCKED`, colonne generate e
   `json_valid` ci sono tutti.
5. **Limiti SMTP** in invio (rate limit): l'outbox deve avere throttling configurabile.
6. **Backup**: il dossier pilota è un dato che non si può perdere. Dump automatico + copia
   fuori dal Plesk.

### 9.4 Profili di deployment

Il requisito «un'altra divisione lo forka e se lo mette sulla propria VM, senza installare
nulla in locale» è soddisfatto per costruzione dalla separazione in livelli (§8.2):

| Profilo | Cosa serve | Cosa ottiene |
|---|---|---|
| **1 — solo server** | L'app .NET + MariaDB | Authoring, PIREP con proposta, coda con lease, dossier, eventi, award, **Online Day completamente automatico**, e **19 check su 24** automatici. Livelli B e C: `unavailable`, si fanno a mano |
| **2 — server + agent** | Uno o più PC staff con navdata Navigraph e Playwright | Tutti e 24. È il profilo di IVAO Italy |
| **3 — VM con navdata server-side** *(futuro)* | Approvazione Navigraph come sviluppatori → provider `navigraph_api` | Tutto automatico senza agent. Cambia **una voce di configurazione**, non il codice |

La differenza fra i profili è configurazione, non build: la stessa immagine gira in tutti e
tre. Una divisione parte dal profilo 1 e sale quando può.

### 9.5 Multi-divisione: si forka, non si condivide

La distribuzione ad altre divisioni **non** passa da un'istanza condivisa: chi vuole il sistema
**forka il repository e se lo mette sulla propria VM, al proprio indirizzo, con il proprio
database**. È la scelta giusta per tre motivi concreti:

- **Niente multi-tenancy a runtime, niente filtri di sicurezza da sbagliare.** Il modo classico
  di far trapelare i dati di una divisione a un'altra è dimenticare un `WHERE division_id = …`
  in una query. Se ogni istanza conosce una sola divisione, quel bug non è possibile.
- **Autonomia reale.** Ogni divisione decide quando aggiornare, quali lingue attivare, dove
  tenere i backup, e risponde dei propri dati personali senza catene di responsabilità fra
  divisioni.
- **Contributi che tornano indietro.** Un fork su git è anche un canale: chi aggiunge una
  politica di ammissibilità OD o un template di regola di leg può proporla a monte.

L'identità della divisione resta comunque **configurazione, non codice hard-coded**: codice
divisione, prefissi ICAO, callsign dei settori, mappatura delle cariche sui ruoli, lingue,
indirizzi mail, regole OD. Il campo `division_id` rimane nello schema — costa nulla e tiene
aperta la porta a un'istanza condivisa se un giorno servisse — ma non è su di esso che poggia
l'isolamento.

Quello che una divisione deve toccare per partire è un file di configurazione e poco altro:
nessuna modifica al codice sorgente dovrebbe essere necessaria per un deployment standard. È il
metro con cui giudicare se il lavoro di generalizzazione è riuscito.

### 9.6 Lingue

**L'inglese è obbligatorio e non disattivabile**: è la lingua franca di IVAO ed è il fallback di
ogni contenuto mancante. Accanto, ogni divisione dichiara le proprie —
`["en", "it"]` per l'Italia, `["en", "fr", "de"]` per la Svizzera.

Due livelli, con meccanismi diversi:

| Cosa | Come |
|---|---|
| **Interfaccia** (etichette, messaggi, mail) | Risorse .NET `.resx` per lingua, con localizzazione standard ASP.NET Core |
| **Contenuti** (descrizioni tour, leg, eventi, testi delle regole di leg, reason code) | Tabelle di traduzione con chiave `(entità, lingua)` |

Nell'editor, i campi traducibili mostrano un selettore di lingua e segnalano quali traduzioni
mancano: un tour non è pubblicabile se manca la versione inglese. Le altre lingue sono
facoltative e ricadono sull'inglese.

Il feedback al pilota segue la **lingua scelta dal pilota**, non quella del validatore.

### 9.7 Interfaccia: Atmosphere, il design system di IVAO

Il sito usa i **token di marca** di
**[Atmosphere](https://github.com/ivaoaero/atmosphere)**, il design system ufficiale IVAO. Non è una decisione estetica: è ciò che fa sembrare il tour system *parte* di IVAO invece
che un sito parallelo, ed è anche il modo più rapido per non dover disegnare nulla da zero.

#### 9.7.1 Che cosa offre davvero

Il repository contiene due pacchetti, e la distinzione è importante perché ne useremo uno in un
modo e uno nell'altro:

| Pacchetto | Che cos'è | Come lo usiamo |
|---|---|---|
| **`@ivao/atmosphere-brand`** | Token di marca *framework-neutral*: documento DTCG canonico, **custom property CSS** (`--ivao-color-atmos-700`, `--ivao-font-sans`), adattatore per il tema Tailwind v4, API JavaScript | **Ovunque**, anche nelle pagine Razor: è solo CSS |
| **`@ivao/atmosphere-react`** | Libreria di componenti React basata su **shadcn/ui** | **Non lo usiamo**: il progetto resta in Blazor — vedi §9.7.2 |

I token definiscono le palette **`atmos`** (il blu IVAO, default 700 = `#0d2c99`), **`ocean`**,
**`fuselage`** (i neutri, 50→950) e i colori **semantici** `red` / `green` / `yellow` / `blue`.
Le famiglie di caratteri sono **Poppins** per i titoli, **Nunito Sans** per il testo e **IBM Plex
Mono** per il monospazio.

Due conseguenze pratiche che vale la pena notare subito:

- **I tre esiti della validazione hanno già i loro colori**: `green` = accept, `yellow` = to be
  modified, `red` = reject. Non c'è da inventare una scala di severità: quella del marchio
  funziona ed è coerente con il resto di IVAO.
- **IBM Plex Mono è esattamente ciò che serve** per rotte, callsign, piani di volo grezzi e
  identificativi. Sono dati a larghezza fissa e vanno letti come tali; oggi sulla pagina HQ sono
  in proporzionale e si legge male.

#### 9.7.2 Blazor o React? — **restiamo su Blazor**

Nella stesura 1.0 avevo concluso che, essendo Atmosphere una libreria React, il back-office
dovesse essere una SPA React. **Cambio raccomandazione**: la divisione ha già
`atc.it.ivao.aero` in **Blazor Server** su quello stesso Plesk, e questo dato pesa più della
libreria di componenti.

**Perché restare su Blazor**

1. **Un deployment già dimostrato vale più di una libreria di componenti più bella.** Il rischio
   che avevo segnalato — i WebSocket attraverso il reverse proxy — non è teorico: è già
   risolto, in produzione, su quella macchina. Introdurre React significa aggiungere una
   seconda pipeline di build, un secondo modo di rompersi e, la prima volta che qualcosa non va
   alle 23:00, mettersi a debuggare Vite invece dei tour.
2. **I tipi condivisi fra server e interfaccia contano molto, in *questo* progetto.** Il cuore
   del sistema è uno schema di regole che deve restare identico fra editor, API e contratto
   dell'agent. In Blazor la stessa `record` C# è il modello del form, il DTO dell'API e la
   sorgente dello schema JSON. In React quello schema va ridichiarato in TypeScript e tenuto
   allineato a mano: è precisamente il tipo di disallineamento che questo progetto nasce per
   eliminare.
3. **Un solo linguaggio, e coerenza con l'altro sistema divisionale.** Chi manterrà questo
   sistema dopo di te sarà con ogni probabilità la stessa persona che mantiene
   `atc.it.ivao.aero`. Due stack significa due competenze richieste a chiunque erediti il lavoro.
4. **Il carico è un back-office per qualche decina di persone**, non una SPA pubblica ad alto
   traffico. I punti deboli di Blazor Server — circuito per utente, latenza sulle interazioni
   fini, niente offline — a questa scala non mordono.
5. **Il pubblico e lo staff stanno nello stesso progetto.** Il modello *Blazor Web App* di
   .NET 8+ permette pagine **static SSR** (l'area pubblica: veloce, indicizzabile, senza API
   JSON esposte) e componenti **interactive server** (il back-office) nella stessa applicazione.
   Sparisce del tutto la separazione in due front-end che avevo proposto.

**Che cosa si perde, detto chiaramente**

Si perde `@ivao/atmosphere-react`: `data-table`, `command`, `date-picker`, `sidebar`, `toast`
vanno sostituiti. **Non si perde il marchio**, perché `@ivao/atmosphere-brand` è
*framework-neutral* per scelta esplicita dei suoi autori — colori, tipografia e spaziature
arrivano come custom property CSS e funzionano in Blazor esattamente come in React. È l'80% di
«sembra IVAO».

Il restante 20% è coerenza a livello di componente: i bottoni e i dialoghi saranno *simili*,
non identici, a quelli degli altri siti IVAO in React.

**Come compensare**

- **Scegliere una libreria di componenti Blazor e ridipingerla con i token Atmosphere.**
  MudBlazor, FluentUI Blazor e Radzen sono i candidati; la scelta va fatta prototipando, non
  leggendo confronti.
- ~~**La cosa da non fare in nessun caso è scriversi la griglia a mano.**~~ **Superato da
  ADR-028**: la griglia non si costruisce affatto, né a mano né con una libreria. L'incolla da
  Excel, la validazione per riga e il riordino se li prende l'import XLSX, che è il formato in
  cui i tour nascono comunque. La libreria di componenti serve ancora, ma il criterio di scelta
  non è più la griglia: sono i form, la tabella di lettura e i componenti di coda.
- **Unificare su .NET 10.** `atc.it.ivao.aero` è oggi un misto di .NET 8 e 10; questo progetto
  nasce oggi e non ha motivo di ereditare il debito. Un runtime solo sul Plesk è anche una cosa
  in meno da aggiornare.

**Come sbagliarsi il meno possibile**

Con ADR-028 il banco di prova cambia: non è più la griglia, è il **form di modifica della
singola leg** — binding, validazione lato client, concorrenza ottimistica, salvataggio. Va
costruito **per primo** in F1, con dati veri. È meno esigente della griglia, ma è anche una
schermata che serve comunque: nella versione precedente si costruiva una schermata da quattro
settimane in parte *per sapere* se la scelta reggeva.

#### 9.7.3 Licenza

Atmosphere è **LGPL-3.0**, ma la scelta di usare **solo `@ivao/atmosphere-brand`** semplifica
molto la questione: è un insieme di token CSS e di valori di colore, non una libreria linkata
nell'applicazione. Restano due accortezze, più di buona educazione che di obbligo:

- **includere l'avviso di licenza e il rimando al sorgente** nella pagina crediti;
- **non forkare i token dentro il repository** per modificarli: se un valore manca o non va, si
  propone a monte con una pull request. Un token divergente è un sito che *quasi* sembra IVAO,
  che è peggio di uno che non ci prova.

#### 9.7.4 Identità divisionale

Il marchio della divisione — per l'Italia il simbolo `IT_symbol` — è un **asset di
configurazione, non una risorsa incorporata nel codice**: chi forka il progetto sostituisce il
proprio file e ha il proprio sito, senza toccare né i sorgenti né i template.

```jsonc
"branding": {
  "division_code": "IT",
  "symbol": "assets/branding/IT_symbol.svg",
  "symbol_inverse": "assets/branding/IT_symbol_white.svg",
  "site_name": "IVAO Italy Tour System"
}
```

Il simbolo va tenuto in **SVG** e non in bitmap: serve nell'intestazione, nella favicon, nelle
mail di feedback, nei PDF di briefing e nei badge dei tour, a dimensioni molto diverse. La
variante in negativo serve per le superfici scure — i neutri `fuselage` alti — e per il tema
scuro, che Atmosphere supporta nativamente (`dark-mode-toggle` è fra i componenti).

I colori di IVAO restano quelli del marchio: **il colore divisionale non sostituisce `atmos`**,
al massimo compare come accento nelle intestazioni e nei badge. Una divisione che ridipinge
tutto smette di sembrare IVAO, che è l'opposto di ciò che stiamo cercando.


---

## 10. Contratto API

**Nessuna API è anonima.** Il catalogo dei tour resta visibile a tutti, ma come **pagine
generate dal server**, non come endpoint JSON aperti: chi non ha fatto login vede il sito, non
ha una API da interrogare. Ogni superficie sotto `/api/` richiede un'identità.

Il motivo non è la paranoia, sono tre problemi concreti:

- **Il ruleset è il compito con le risposte.** Contiene le tolleranze esatte — quanti NM di
  deviazione passano, quanti minuti di sosta bastano, quanti nodi sopra i 250 fanno scattare il
  warning. Pubblicarlo significa che si vola *sulla* tolleranza invece che secondo le regole.
- **Dati personali.** VID, nomi, tracce e storici disciplinari non devono essere raccoglibili da
  chiunque con un `curl` in un ciclo.
- **Costo.** `candidate-flights` interroga l'API IVAO: lasciarlo aperto significa regalare a
  chiunque un modo per farci consumare quota altrui.

| Superficie | Autenticazione | Chi |
|---|---|---|
| Pagine pubbliche | nessuna, ma è **HTML server-side**, non API | chiunque |
| `/api/me/*`, `/api/tours/*` | cookie di sessione OIDC | membro autenticato |
| `/api/staff/*` | cookie OIDC + ruolo | staff di divisione |
| `/api/agent/*` | bearer token per agent, IP allowlist opzionale | validatori automatici |
| `/api/sync/*` | bearer token, **scope di sola lettura sui ruleset** | validatore in standalone |

### 10.1 Membro autenticato (cookie OIDC)

```
GET    /api/tours                          catalogo, filtri per stagione, categoria, stato
GET    /api/tours/{slug}                   dettaglio + leg + regole pubblicabili (localizzato)
GET    /api/me/progress                    progressi su tutti i tour
GET    /api/me/pireps                      storico personale: cosa ha sbagliato, MAI i contatori
GET    /api/legs/{id}/candidate-flights    voli del pilota che il sistema propone per la leg
POST   /api/me/pireps                      invio report (conferma di un candidato o manuale)
GET    /api/events                         calendario divisionale (+ export .ics)
GET    /api/events/{id}/candidate-flights  idem, sulla finestra dell'evento
PUT    /api/me/activities/{id}/auto-report { enabled }  → vale dall'occorrenza successiva
POST   /api/me/activities/occ/{id}/report  report manuale dell'OD (con proposta voli)
-- (rimosso 28/08/2026, ADR-034: la contestazione arriva per mail, non da un endpoint)
GET    /api/me/activities                  esiti OD, minuti conteggiati, voli considerati
GET    /api/me/awards
```

> `/api/tours/{slug}` espone **solo le regole pubblicabili** — quelle che il pilota deve
> conoscere per volare correttamente — non il ruleset completo con le tolleranze. Sono due
> proiezioni diverse dello stesso oggetto, e la separazione va fatta nel DTO, non lasciata al
> caso.

### 10.2 Staff (cookie OIDC + ruolo)

```
GET    /api/staff/queue                    coda validazione, con titolare e scadenza del lease
POST   /api/staff/pireps/{id}/claim        presa in carico atomica → { lock_token, expires_at }
POST   /api/staff/pireps/{id}/renew        heartbeat del lease (ogni 60 s dal cockpit)
POST   /api/staff/pireps/{id}/release      rilascio esplicito
POST   /api/staff/pireps/{id}/force-release   solo Tour Manager, con motivo → audit
POST   /api/staff/pireps/{id}/decision     { lock_token, outcome, reason_codes[], comment,
                                             deviation_reason?, send_feedback }
                                             + Idempotency-Key → 409 se il lease non è valido
GET    /api/staff/pilots/{vid}             dossier strutturato + progressi + award
POST   /api/staff/pilots/{vid}/records     nota/annotazione manuale

POST   /api/staff/seasons/{id}/clone       clonazione stagione
CRUD   /api/staff/tours | /legs | /leg-rules | /events | /rulesets | /award-links
POST   /api/staff/tours/{id}/publish
GET    /api/staff/stats/reasons            statistiche per reason_code / validatore / tour
GET    /api/staff/leaderboards             classifiche — a uso staff, non pubbliche
CRUD   /api/staff/activities               ricorrenze OD, cicli, occorrenze, regole
POST   /api/staff/activities/occ/{id}/reverify             riverifica di un'occorrenza
POST   /api/staff/activities/participations/{id}/override  { grant|revoke, reason }
GET    /api/staff/disputes                 coda contestazioni OD ed eventi
GET    /api/staff/awards/proposals         coda proposte
POST   /api/staff/awards/proposals/{id}/mail
POST   /api/staff/awards/proposals/{id}/grant
POST   /api/staff/import/points            migrazione punti legacy (idempotente) — §7.7
CRUD   /api/staff/agents                   token agent: emissione, revoca, IP allowlist
```

### 10.3 Sync ruleset (validatore in modalità standalone)

Sostituisce quella che nelle stesure precedenti era una superficie pubblica. Il validatore
standalone autentica con un **token di sola lettura**, emesso dal Tour Manager al singolo membro
dello staff, revocabile e con scadenza:

```
GET    /api/sync/tours                     elenco tour attivi + versione ruleset
GET    /api/sync/tours/{slug}/ruleset      ruleset efficace (merge dei 3 livelli),
                                           con ETag / If-None-Match
```

Il token è legato a una persona, non all'installazione: se qualcuno lascia lo staff, si revoca
il suo token e il suo validatore smette di sincronizzare. E siccome le richieste sono
tracciate, si sa sempre quali installazioni sono ancora vive e con quali regole stanno lavorando.

### 10.4 Agent (bearer token per agent)

```
POST   /api/agent/heartbeat                { engine_version, navdata_cycle, capabilities[] }
POST   /api/agent/jobs/lease               { stages: ["B","C"], max: 1 }  → job o 204
POST   /api/agent/jobs/{id}/partial        risultato parziale (stadio C, Eurocontrol)
POST   /api/agent/jobs/{id}/result         report + finding + geometrie
POST   /api/agent/jobs/{id}/fail           { error, retryable }
GET    /api/agent/ifps-cache/{fpl_hash}    verdetto già noto → niente sessione browser
GET    /api/agent/rulesets/{id}            fallback / cache locale
```

Idempotenza: `result` accetta più invii dello stesso job producendo un solo report
(`UNIQUE(pirep_id, agent_id, engine_version)` + upsert).

---

## 11. Sicurezza, privacy e conformità

### 11.1 Autenticazione e autorizzazione

- **Nessuna password locale.** Login via IVAO OIDC; il VID è l'identità. Gli scope necessari
  sono `openid profile email`; per la parte tracker il sistema usa in aggiunta un'app
  `client_credentials` con scope `tracker` e `flight_plans:read` — come già fa il validatore.
- Ruoli per divisione, verificati a livello di policy ASP.NET Core, non solo in UI.
- Token macchina (agent e sync): vedi §11.3.

### 11.2 Dati personali — il punto delicato

**Titolarità.** Il sistema gira su infrastruttura IVAO (§1.1): il **titolare del trattamento è
IVAO**, la divisione ne è l'operatore. Questo toglie di mezzo la domanda più scomoda — nessun
dato personale di membri finisce sulla macchina personale di un volontario — ma **non riduce gli
obblighi, li riqualifica**: le richieste di accesso e di cancellazione arriveranno a IVAO e
verranno girate qui, quindi il sistema deve saperle soddisfare. E le note libere sul
comportamento dei piloti, stando su infrastruttura dell'organizzazione, sono responsabilità
dell'organizzazione: semmai il livello di attenzione richiesto sul tono sale, non scende.

Il sistema tratta dati di persone identificabili: VID, nome, e-mail, tracce di volo e
**giudizi sul loro comportamento**. Il modello attuale (un campo di testo libero con anni di
annotazioni soggettive, alcune anche poco professionali, visibile a chiunque abbia accesso
all'admin) è fragile sotto il profilo GDPR. Il nuovo sistema deve fare tre cose:

1. **Strutturare**: motivo + severità + riferimento oggettivo al check. La nota libera resta,
   ma è breve, contestuale a un evento, e attribuita a un autore.
2. **Limitare**: il dossier completo è visibile solo ai ruoli che ne hanno bisogno; gli
   accessi al dossier sono loggati; l'e-mail del pilota non compare nelle liste, solo dove
   serve per il contatto. **I contatori disciplinari non escono mai dallo staff**: al pilota
   si dice che cosa ha sbagliato, mai quanti warning ha accumulato o quanto manca al reject
   (§3.2). Vale per il messaggio di feedback, per il portale, per le API pubbliche.
   Anche le **classifiche restano a uso staff**, non pubbliche.
3. **Far scadere**: retention configurabile (es. warning che decadono dopo N mesi o a fine
   stagione — cosa che oggi si fa a occhio leggendo le date nel testo), export dei propri
   dati e cancellazione su richiesta.

### 11.3 Robustezza

- **Nessuna API anonima** (§10): il catalogo pubblico è HTML server-side, tutto ciò che sta
  sotto `/api/` richiede un'identità. CORS ristretto all'origine del sito.
- Rate limiting su invio PIREP, su `candidate-flights` (che interroga l'API IVAO) e sull'opt-in OD.
- **Due proiezioni del ruleset**: quella pubblicabile per il pilota (le regole da rispettare) e
  quella completa con le tolleranze (staff e agent). La separazione sta nei DTO, non nei permessi
  di una singola query.
- Token agent e token di sync: emessi una volta, mostrati una volta, salvati **hashati**,
  personali, revocabili, con scadenza e IP allowlist opzionale.
- Validazione lato server di ogni input (mai fidarsi del client).
- Soft delete + audit log per le operazioni correnti — ma **i dati non restano per sempre**:
  vedi la ritenzione qui sotto.

**Ritenzione (ADR-038).** Per ogni elemento si conserva **il periodo corrente e quello
precedente**, secondo il periodo di quell'elemento: la stagione precedente per i tour, il ciclo
biennale precedente per l'Online Day. Oltre, si pota.

| Resta | Sparisce |
|---|---|
| Punti e award | Tracce dei voli |
| Leg completate per pilota e per tour | Payload di validazione |
| Accettati e rigettati per utente | I singoli *findings* |
| **Il fascicolo disciplinare, per sempre** (ADR-041) | Commenti di decisione e note |

**La finestra è del tour** (ADR-041): `tour.retention_months`, nulla per default — vale la regola
qui sopra — e il tour manager la muove in entrambe le direzioni. Va allora **pubblicata nel
regolamento del tour** come ogni parametro che si discosta dal default (ADR-027), e ogni modifica
va ad `audit_log`.

**Il fascicolo non si pota mai**: `pilot_record` e `pilot_record_reason` sopravvivono al PIREP che
li ha generati — restano data, tour, leg, gravità e motivi; sparisce il testo libero, e
`pruned_at` dice che è successo. È così che «quanti warning per quella categoria tre anni fa?»
resta una domanda con risposta. Perché la potatura possa girare, le FK verso `pirep` sono
`ON DELETE SET NULL` (fascicolo, partecipazioni) e `CASCADE` (transizioni): com'erano prima, la
prima cancellazione sarebbe fallita con `ERROR 1451`.

Ogni passata lascia una riga in `retention_run` con scope, data di taglio e righe cancellate per
tabella, e va preceduta da un `dry_run` che qualcuno guarda.

La **richiesta individuale di cancellazione** che arriva prima della scadenza naturale non si
soddisfa cancellando righe — il ledger dei punti e l'audit si spezzerebbero — ma
**pseudonimizzando il VID**.
- Backup giornaliero del DB con copia off-site.

### 11.4 Nessuna deroga individuale — e come lo si garantisce

**La divisione non concede deroghe ai singoli. Mai.** Non è una linea di condotta da ricordare
al momento giusto: è un vincolo che il sistema deve rendere **impossibile da violare**, perché
una politica affidata alla buona volontà dura fino alla prima richiesta insistente.

Da qui una regola di progettazione precisa:

> **Non esiste alcun meccanismo per applicare a una persona una regola diversa da quella di
> tutti.** Niente tabella di esenzioni, niente campo `limit_override_for_vid`, niente pulsante
> «concedi eccezione». Se il pulsante esiste, prima o poi qualcuno chiede di premerlo, e da quel
> momento ogni limite è negoziabile.

Il modo più solido di dire di no non è la fermezza di chi risponde: è **non avere il percorso di
codice** per dire di sì.

#### Correggere un fatto non è concedere una deroga

La distinzione che tiene in piedi tutto il resto:

| | È una deroga? | Perché |
|---|---|---|
| «Il tracker non ha registrato la mia sessione, ma quell'ora l'ho volata» → **un validatore verifica a mano** e, se è vero, assegna il punto | **No** | Si corregge un **dato sbagliato**. La regola resta «un'ora di volo»; cambia ciò che il sistema credeva fosse successo. Mai automatico: passa sempre da una persona (§7.5.5) |
| «Il limite è quattro leg, fammene fare sei» | **Sì** → si rifiuta | Si chiede una **regola diversa** per una persona |
| Validatore che non escala a reject alla terza infrazione | **No** | È discrezionalità che la regola **prevede esplicitamente** (§7.6.1): la soglia è consultiva per disegno, quindi non escalare è *dentro* la regola, non un'eccezione |
| «Ho riportato la leg il nono giorno, chiudi un occhio» | **Sì** → si rifiuta | Il termine è di sette giorni per tutti |

Gli unici due elementi scrivibili nel sistema restano quindi: **la regola**, che vale per tutti
ed è versionata; e **l'evidenza**, quando è sbagliata, con motivo e traccia in audit. Il flusso di
contestazione dell'Online Day (§7.5.5) e gli override di verifica appartengono al secondo caso,
non al primo, e vanno etichettati come tali anche nell'interfaccia: *«correggi l'evidenza»*, mai
*«concedi eccezione»*.

#### Il prezzo, detto chiaramente

Senza valvola di sfogo, **il costo di una regola sbagliata sale**. Un limite tarato male produce
ingiustizia senza rimedio, e la persona che ci finisce sotto non ha appello — perché le regole si
cambiano **in avanti**: una nuova versione del ruleset vale dalla sua data, non riscrive le
decisioni già prese.

Non è un argomento contro la politica: è ciò che la rende sostenibile. Tre conseguenze
progettuali:

1. **Parametri generosi per default.** Un tetto che morde di rado fa il suo lavoro — evitare
   l'ondata da cinquanta PIREP — senza produrre casi limite ogni settimana.
2. **`warn` prima di `block`.** Ogni regola nuova entra in modalità avviso. Si guarda per una
   stagione quante volte sarebbe scattata e su chi, e solo allora si decide se renderla
   bloccante. Il sistema raccoglie già i dati per farlo (§7.2, §5.2).
3. **Revisione a fine stagione, con i numeri.** Le statistiche per reason code (§10.2) dicono
   quali regole scattano davvero e quali non hanno mai fatto nulla. È il momento giusto per
   stringere o allargare — per tutti insieme, che è l'unico modo previsto.


---

## 11bis. Le regole che il database non può imporre

Lo schema respinge da solo 40 violazioni diverse (`db/invarianti.test.sql`). Queste **no**:
riguardano più righe o più tabelle, e vivono nel **workflow di pubblicazione**. Sono elencate
qui perché sparse per il documento si dimenticano, e ognuna, se dimenticata, produce dati
coerenti per il database e sbagliati per le persone.

| # | Regola | Da dove viene | Se manca |
|---|---|---|---|
| 1 | Un tour contenitore ha **almeno due subtour** | ADR-032 | Un contenitore con un figlio solo è un tour travestito |
| 2 | `required_subtours` **non supera** il numero dei figli | ADR-032 | Un tour che nessuno può completare |
| 3 | Le date dei subtour stanno **dentro** quelle del padre | ADR-032 | Un subtour volabile quando il tour è chiuso |
| 4 | Una stagione **non si archivia** se un tour multistagionale nato lì è in corso | ADR-039 | Un tour vivo dentro una stagione archiviata |
| 5 | Un tour a completamento in miglia vuole **`distance_nm` su tutte le leg** | ADR-043 | Un traguardo che non si raggiunge mai |
| 6 | Un'attività visibile pretende un **regolamento visibile e in vigore** | ADR-044 | Si rigetta qualcuno con un testo che non può leggere |
| 7 | Ogni contenuto pubblicato ha la **versione inglese** | §4 multilingue | Il fallback cade nel vuoto |
| 8 | Un tour che scosta un parametro dal default lo **pubblica nel proprio regolamento** | ADR-027, ADR-041, ADR-042 | Un vantaggio che conosce solo chi se ne accorge |

La 8 è l'unica che non si può nemmeno verificare a macchina: si può solo **ricordarla a chi
pubblica**, mostrandogli l'elenco dei parametri che il suo tour cambia rispetto al default. È
poco, ma è molto più di niente — ed è esattamente il difetto trovato sul campo il 28/08/2026
(Cargo 20 minuti, Ryanair 25, contro i 15 del regolamento generale, e nessuno dei due scritto
da nessuna parte).

**Dove vivono, e perché in due posti.** Le regole 1, 2, 3 e 5 sono implementate **due volte**:
in `SeasonPlanInterpreter`, che guarda il file prima di scrivere, e in
`TourPublicationChecker`, che guarda il database prima di pubblicare. Servono entrambe — un
tour si costruisce anche senza passare da un file — ma due implementazioni della stessa regola
si allontanano in silenzio. `Regole11bisTests` le mette **una accanto all'altra**: ogni
violazione si costruisce due volte, in un foglio e in una tabella, e tutte e due devono
fermarla. Non toglie la duplicazione: rende rumorosa la divergenza, che è la cosa che fa danno.
La prima volta che è girato ha trovato un contenitore che **non era importabile affatto** —
l'interprete pretendeva `required_legs`, e lo schema lo vieta sui contenitori.

La 7 sta solo nella pubblicazione (sul file non c'è ancora il testo). Le **4 e 6 non sono
implementate**: riguardano l'archiviazione delle stagioni e le attività, e arrivano con F4.

---

## 12. Piano di realizzazione a fasi

Ogni fase è rilasciabile e porta valore da sola. Le stime sono a spanne, per una persona che
ci lavora nei ritagli.

> **Stato al 29/08/2026.** **F0 fatta**, tranne il deploy: soluzione, EF Core sullo schema,
> login IVAO con i ruoli dalle cariche, configurazione di divisione, i18n con inglese
> obbligatorio, audit, client API IVAO, catalogo aeroporti e piste. **F1 fatta**: import XLSX
> idempotente con anteprima delle differenze, form di modifica della leg, clonazione della
> stagione, workflow di pubblicazione con i controlli di §11bis e la regola dei quattro occhi
> (ADR-033).
>
> **F2 aperta, e per pezzi**: il PIREP e il dossier sono mappati; la **coda con il lease** di
> §7.6 c'è (`ReviewDispatcher`) e la **decisione** anche (`PirepDecider`, accetta e rigetta).
> Mancano l'**intake** — fermo su E9, vedi [`VERIFICHE.md`](./VERIFICHE.md) — il **cockpit**, la
> **mail di feedback**, `to_modify` (progettato in §7.2.5, non implementato) e l'aggiornamento di
> `pilot_tour_progress`.
>
> 178 test, di cui 114 su MariaDB vera, più lo schema e i 40 invarianti provati da
> `db/prova-invarianti.sh`. Il codice sta in `src/`, l'orientamento in `CLAUDE.md`, il metodo
> in [`METODO.md`](./METODO.md).

| Fase | Contenuto | Valore alla fine della fase | Stima |
|---|---|---|---|
| **F0 — Fondamenta** | **Ingestione dall'archivio ATC di `atc.it.ivao.aero`** (ADR-029; il poller vive lì e sale prima di F0) ([`ARCHIVIO_ATC.md`](./ARCHIVIO_ATC.md)) · Soluzione, EF Core + MariaDB, login IVAO OIDC, **ruoli dalle cariche IVAO**, configurazione di divisione, i18n con EN obbligatorio, audit, client API IVAO, cache aeroporti (OurAirports), deploy su `tours.it.ivao.aero` | L'app esiste, si accede col VID, il deploy è provato | 2–3 sett |
| **F1 — Authoring (R1)** | **Import XLSX idempotente con anteprima delle differenze** (ADR-028) e **form di modifica della singola leg**, stagioni clonabili, tour, rotazioni e hub, ruleset ereditato, flotta di default e stima tempi, regole personalizzate di leg, validazione in scrittura, workflow publish. **Niente griglia** | **La stagione successiva si prepara qui** | 2–3 sett |
| **F2 — PIREP e validazione umana** | Intake con **proposta automatica del volo** dal tracker, anti-duplicato, coda con **lease e TTL** (§7.6), cockpit, decisione con reason code, dossier strutturato, mail di feedback | Il campo `User-Info` è morto. Niente più doppie validazioni. Statistiche vere | 3–4 sett |
| **F3a — Motore livello A, gruppo leggero** | Corpus di conformità in CI **per primo**, poi i sei check leggeri in C# (orario, disconnessioni, callsign, alternato, parcheggio, equipaggiamento) + i nuovi 17, 18 e gli indizi di rotta (§8.2.1) | Validazione automatica su ogni PIREP anche senza agent | 2 sett |
| **F3a-bis — Livello A, gruppo pesante** *(rinviabile)* | Profilo verticale, stack meteo, modello magnetico → livelli semicircolari e 250 kt; poi copertura ATC (dopo l'archivio ATC) | I due check più produttivi del registro reale passano sul server | 4–6 sett |
| **F3b — Agent (R3)** | Protocollo job per stadi, `agent_client.py` (solo livelli B e C), capacità dichiarate, cache IFPS, ruleset serviti dal sito, geometrie nel web | I restanti 5 check automatici dove c'è Navigraph | 2 sett |
| **F4 — Portale pilota e Online Day** | Catalogo, progressi, mappe, briefing, storico personale + **ricorrenze OD con verifica e punto automatici** | L'OD non si gestisce più a mano | 3 sett |
| **F5 — Eventi e award (R2)** | Calendario, leg a finestra, bonus, report evento con proposta **per pilota e per ATC (award separati)**, catalogo award dall'API IVAO, soglie configurabili, coda proposte, mail al solo assegnatario | Award tracciati, niente più righe scritte a mano | 3–4 sett |
| **F5b — Migrazione punti (R8)** | Import di Online Day e award eventi verso `points_ledger`, idempotente, con verifica prima di accendere il motore di eleggibilità | Si può spegnere il sistema vecchio senza penalizzare nessuno | 1 sett |
| **F6 — Consolidamento** | Statistiche avanzate, lingue aggiuntive, generalizzazione della configurazione, hardening, documentazione di deployment | **Forkabile da un'altra divisione senza toccare il codice** | 2–3 sett |
| **F7 — Notifiche Discord** *(facoltativa, dopo tutto)* | Webhook in **sola uscita** (ADR-040): tour pubblicati su un canale pubblico, stato della coda su un canale staff. Nessun bot, nessuna identità Discord | La divisione vede il sistema da dove già sta | 2–3 gg |
| **F8 — Pilot Life** *(rinviata, ADR-043)* | Generatore di rotazioni su un pool di leg: due proposte al giorno, hub→hub, aeromobile scelto dal pilota, hard mode. Il **pool si autora già in F1** | Una giornata da pilota di linea, proposta dal sistema | 2–3 sett |

**Fuori fase, e prima di tutto**: il **poller ATC su `atc.it.ivao.aero`** (ADR-029) non
appartiene a nessuna fase perché non dipende dal tour system. Va in produzione **entro novembre
2026**: la continuità dell'archivio non si recupera a posteriori, e a gennaio 2027 serve già
piena.

**Ordine ragionato**: F1 prima di F2 perché produce valore anche se il resto non esiste
ancora (i tour 2027 vanno preparati comunque) — e ora costa poco, perché la griglia non si
costruisce (ADR-028); il seed di F1 dipende però dall'estrazione dei dati dal pannello HQ
(ADR-031), che può correre in parallelo a F0; F3a subito dopo F2 perché il cockpit senza
report automatico è solo "l'admin HQ fatto meglio", e perché è ciò che rende il progetto
utile a una divisione che non ha agent; F3b dopo, perché aggiunge sei check a un sistema che
già funziona. L'Online Day sta in F4 e non più in avanti perché è l'unico flusso interamente
automatico: una volta acceso non chiede più lavoro a nessuno, quindi prima arriva e prima
smette di costare tempo.

---

## 13. Rischi e questioni aperte

### 13.1 Rischi

| Rischio | Impatto | Mitigazione |
|---|---|---|
| ~~.NET 10 non disponibile sul Plesk~~ | — | **Verificato**: gira già. Ripiego residuo: .NET 8 o deploy self-contained |
| ~~Blazor Server incompatibile col proxy~~ | — | **Smentito dai fatti**: `atc.it.ivao.aero` gira già così sullo stesso Plesk |
| ~~La griglia Blazor non regge l'editor leg~~ | — | **Rimosso da ADR-028**: la griglia non si costruisce. Il rischio residuo è molto minore e sta nell'import: che l'anteprima delle differenze non renda evidente cosa cambia in una leg già volata |
| Coerenza visiva solo a livello di token, non di componente | Basso | I token sono l'80% dell'identità; i componenti si ridipingono con quelli |
| Atmosphere è LGPL-3.0 | Basso | Usarlo come dipendenza non modificata, avviso di licenza in pagina crediti, componenti custom costruiti *sopra* i token (§9.7.3) |
| Background service fermati dall'idle | Medio | Cron Plesk su `/internal/tick` |
| Navdata non ospitabile sul server | — | Già risolto dall'architettura ad agent (§8.2) |
| Eurocontrol cambia il DOM o blocca l'automazione | Medio | `CHK_06 = unavailable`, mai `fail`; cache per hash del FPL con chiave AIRAC + giorno + fascia oraria (§8.4.1), che riduce le sessioni ma non di un ordine di grandezza; selettori isolati in un solo modulo del validatore |
| ~~Finestra di ricerca dei voli conclusi troppo corta~~ | — | **Chiuso**: il tracker conserva 12 mesi, e la regola divisionale dei 7 giorni rende la finestra di ricerca comodissima |
| L'API IVAO non espone il catalogo award | Medio | Ripiego: catalogo locale importato da CSV (§7.4.1); il modello non cambia |
| SimBrief cambia i parametri del form o ne vieta il referral | Basso | Il pulsante degrada a link semplice verso SimBrief; nessun'altra funzione dipende da lui |
| Import legacy eseguito due volte | Medio | Chiave di deduplica `(vid, source, cycle)`; eleggibilità accesa solo dopo la verifica (§7.7) |
| Due validatori sulla stessa leg | Medio | Lease atomico con TTL + concorrenza ottimistica (§7.6) |
| Adozione dello staff | **Alto** | Il cockpit deve richiedere **meno** clic dell'admin HQ, non di più. Coinvolgere i validatori nella F2 |
| Doppio inserimento con HQ | Medio | Finché coesistono, un'unica direzione di verità per i tour divisionali: questo sistema |
| ~~Autonomia dei tour divisionali da HQ~~ | — | **Verificata**: è la struttura organizzativa di IVAO, non un'ipotesi (§1.1) |
| ~~Titolarità dei dati personali~~ | — | **Resta di IVAO**: il sistema gira su infrastruttura IVAO al dominio `tours.it.ivao.aero` (§11.2) |
| Credenziali nominali invece che di ruolo | **Alto** | OIDC, `client_credentials`, accesso alla VM, SMTP, approvazione Navigraph: se sono legate a una persona, il sistema muore con la sua iscrizione. Vanno su un'utenza di ruolo divisionale, con un secondo detentore |
| **Logica del livello A scritta due volte (C# e Python)** | **Alto** | **Reale e non eliminabile**: l'infrastruttura non ospita Python (§E3). Contromisure in §8.3: server autoritativo, corpus di conformità in CI sui 39 log reali, riscrittura per frequenza |
| La divisione che forka non ha Navigraph | — | Risolto: profilo di deployment 1 (§9.4), 10 check automatici senza installare nulla |
| Progetto troppo grande, si arena | **Alto** | Fasi rilasciabili; F1 da sola giustifica il lavoro |

### 13.2 Domande aperte

**Chiuse** — tracker 12 mesi, report entro 7 giorni (`warn`/`block`) · OD italiano lunedì
21:00–23:00 LT, tutto parametrico · ammissibilità per evento di aggancio, volo ammissibile conta
per intero, voli sommabili · territorio da prefisso ICAO **o** presenza al suolo, con poligoni
dalle shape dei settori ATC (tutti i settori della divisione, non solo quelli aperti) ·
`min_ground_minutes` configurabile (IT 3) · un solo punto OD per chi vola e controlla · posizioni
ATC DEL/GND/TWR/APP/CTR/FSS/MIL · riporto automatico valido dall'occorrenza successiva · ciclo OD
biennale · **.NET 10 e MariaDB 11.4.10 verificati sul Plesk** · soglie award configurabili dai
Tour Manager, award dal catalogo IVAO · punti e classifiche mantenuti ma **a uso staff** ·
warning azzerati a fine stagione · award assegnati da `it-membership@ivao.aero` (parametro di
divisione) · si parte con la stagione nuova, si migrano **solo** OD ed eventi · sistema
**ufficiale di divisione** su `tours.it.ivao.aero` · distribuzione ad altre divisioni **per
fork**, non per istanza condivisa.

**Da verificare in fase di sviluppo**

1. **Catalogo award nell'API IVAO**: `api.ivao.aero/docs` risponde 403 senza sessione, va
   guardato da browser autenticato. Se l'elenco non è esposto → catalogo locale da CSV.
2. **Nomi esatti dei campi delle staff position** nell'oggetto utente dell'API (il wiki conferma
   che ci sono, non ne documenta la forma). Serve per la mappatura dei ruoli di §4.1.
3. **Termini d'uso di SimBrief** per il referral automatico da siti terzi (§7.2.1).
4. **Navigraph developer program**: richiesta inviata — dall'esito dipende il profilo di
   deployment 3 (§9.4).
5. **Il simbolo divisionale in SVG** (`IT_symbol.svg`) e la sua variante in negativo, da mettere
   in `assets/branding/` (§9.7.4). Nel validatore esistono già `IT_symbol.ico` e
   `IT_symbol_WHITE.ico`: se il vettoriale originale è quello, basta esportarlo.

**Da definire con lo staff**

6. **Soglie e award del ciclo OD 2026-2027**: quali punti, quale award per soglia.
7. **Formato della sorgente di migrazione** per OD e award eventi: esiste un export dal sistema
   attuale o si estrae dal blob `User-Info`? (§7.7)
8. **Catalogo iniziale dei reason code** e dei testi di feedback IT/EN associati.
9. **Elenco dei tipi aeromobile** da seminare in `aircraft_performance` con le rispettive
   velocità di crociera (§7.1.2).

---

## 14. Appendici

### A. Mappatura check → reason code → livello di esecuzione

**A** = server, nessuna navdata · **B** = agent con navdata · **C** = agent con browser (§8.2)

| Check | Codice | Liv. | Reason code prodotti |
|---|---|:--:|---|
| 1 Timing | `CHK_01_TIMING` | **A** | `OUT_OF_WINDOW` |
| 2 Disconnessioni | `CHK_02_DISCONNECTIONS` | **A** | `DISCONNECTION` |
| 3 Callsign | `CHK_03_CALLSIGN` | **A** | `CALLSIGN_INVALID` |
| 4 Alternato | `CHK_04_ALTERNATE` | **A** | `ALTERNATE_MISSING`, `ALTERNATE_WRONG` |
| 5 Parcheggio | `CHK_05_PARKING_TIME` | **A** | `PARKING_TIME` |
| 6 Eurocontrol | `CHK_06_EUROCONTROL` | **C** | `IFPS_INVALID` |
| 7 Rotta | `CHK_07_ROUTE` | **B** | `ROUTE_DEVIATION` |
| 8 Livelli | `CHK_08_FLIGHT_LEVELS` | **A** | `SEMICIRCULAR_LEVELS` |
| 9 250 kt | `CHK_09_SPEED_250` | **A** | `SPEED_250_EXCEEDED` |
| 10 Procedure | `CHK_10_PROCEDURE` | **B** | `SID_WRONG`, `STAR_WRONG`, `APPROACH_WRONG`, `PROC_NOT_DECLARED` |
| 11 Rateo discesa | `CHK_11_DESCENT_RATE` | **A** | `DESCENT_RATE` |
| 12 Copertura ATC | `CHK_12_ATC_COVERAGE` | **A** | *(informativo)* |
| 13 Equipaggiamento / PBN | `CHK_13_EQUIPMENT` | **A** | `EQUIPMENT_PBN` |
| 14 Rotta VFR | `CHK_14_VFR_ROUTE` | **B** | `VFR_ROUTE` |
| 15 Quote VFR | `CHK_15_VFR_LEVELS` | **A** | `VFR_LEVELS` |
| 16 Spazi aerei VFR | `CHK_16_VFR_AIRSPACE` | **B** | `AIRSPACE_INFRINGEMENT` |
| 17 Atterraggio valido | `CHK_17_LANDING` | **A** | `NO_LANDING` |
| 18 Limite giornaliero | `CHK_18_DAILY_LIMIT` | **A** | `DAILY_LIMIT_EXCEEDED` |
| 19 Modulo PIREP | `CHK_19_PIREP_FORM` | **A** | `PIREP_FORM_INVALID` |
| 20 Una sessione per tratta | `CHK_20_SESSION_PER_LEG` | **A** | `SESSION_SHARED` |
| 21 Velocità di simulazione | `CHK_21_SIM_RATE` | **A** | `SIM_RATE_NOT_REAL`, `SIM_PAUSED` |
| 22 Manovre obbligatorie | `CHK_22_MANOEUVRES` | **A** | `MANOEUVRE_MISSING`, `NO_TOUCH_AND_GO`, `WRONG_RUNWAY` |
| 23 Indizi di rotta | `CHK_23_ROUTE_HINTS` | **A** | `ROUTE_COPY_PASTE`, `POOR_ROUTING`, `FPL_MALFORMED` |
| 24 Aeromobile ammesso | `CHK_24_AIRCRAFT` | **A** | `WRONG_AIRCRAFT` |
| *(umani)* | — | — | `WRONG_AIRPORT`, `DUPLICATE_REPORT`, `PROC_NOT_DECLARED` *(solo record importati)*, `OTHER` |

**24 check in tutto: 19 di livello A, 4 di livello B, 1 di livello C.** I check 17-24 nascono in
questo documento e vivono **solo lato server**: il validatore Python ne ha 16 (1-16), quindi
nessuno dei due lati li possiede tutti.

> **Il 19 non è più «procedure dichiarate».** Con il modulo strutturato (§7.2.3) le procedure sono
> campi obbligatori e `PROC_NOT_DECLARED` non è più producibile: sopravvive solo come codice dei
> **record importati** dal sistema precedente. Il numero è stato riusato per la validazione di
> **forma** del modulo — designatori SID/STAR plausibili, pista esistente sull'aeroporto,
> disconnessioni coerenti con la finestra del volo — che è cosa diversa e utile.

Il check 17 non esiste ancora nel validatore: nasce dalla definizione di *atterraggio valido*
introdotta per l'Online Day (§7.5.1) — discesa, velocità al suolo sotto la soglia di
parcheggio, permanenza al suolo per almeno N minuti — e si applica tale e quale ai PIREP dei
tour. Una regola sola, **tre usi** (§7.5.1), e `NO_LANDING` smette di essere un giudizio umano.

### B. Merge del ruleset

```
effective_rules(leg) = merge(
        division_default_ruleset,     // livello 0 — tutti i campi valorizzati
        tour.ruleset,                 // livello 1 — solo ciò che cambia
        leg.ruleset                   // livello 2 — solo ciò che cambia
)                                     // vince il livello più specifico, campo per campo
```

Lo stesso comportamento che oggi hanno i JSON del validatore, dove `TourRules` ha un default
per ogni campo: aggiungere una regola resta retro-compatibile.

### C. Punto di partenza per la discussione sulle regole

Questa appendice non è una decisione: è il **materiale da cui partire** quando ci sediamo a
definire le regole generali e le specializzazioni. Viene dai dodici tour italiani 2026 come sono oggi nel
validatore (`src/tours/tours/*.json`).

#### C.1 Che cosa dicono davvero i dodici file

Ho confrontato i dodici JSON campo per campo. Il risultato è istruttivo:

> **Su undici parametri, dieci sono identici in tutti e dodici i tour.** L'unico che cambia
> davvero è `disconnect_tolerance_minutes` — e cambia in tre tour su dodici.

| Parametro | Valore in tutti i tour | Default del modello | Differenze reali |
|---|---|---|---|
| `min_parking_time_pre_minutes` | 3 | 5 | — |
| `min_parking_time_post_minutes` | 3 | 3 | — |
| `max_deviation_sid_nm` | 2.0 | 2.0 | — |
| `max_deviation_route_nm` | 5.0 | 5.0 | — |
| `max_deviation_star_nm` | 2.0 | 2.0 | — |
| `max_deviation_approach_nm` | 1.5 | 1.5 | — |
| `max_descent_rate_fpm` | 3000 | 2000 | — |
| `timing_tolerance_minutes` | 30 | 30 | — |
| `parking_gs_threshold_kt` | 1.0 | 2.0 | — |
| `speed_250_tolerance_kt` | 10.0 | 10.0 | — |
| `disconnect_tolerance_minutes` | 15 | 2 | **Cargo 20 · Ryanair 25** |

Le uniche altre differenze fra i tour sono i **pattern di callsign** (`NOS*`/`LAV*`, `VOE*`,
`ITY*`, `RYR*`, `IHS*`, il gruppo Lufthansa, e sei tour senza vincolo) e il **campo commento**
per le procedure (Ryanair usa il campo 1, tutti gli altri il 2).

**Che cosa ci dice.** Che le regole "individuali" oggi non sono individuali: sono la regola
divisionale ricopiata dodici volte. È esattamente la duplicazione che nasconde qual è la regola
vera, e conferma la scelta del ruleset ereditato per riferimento (§7.1.1). Tradotto nel nuovo
modello:

```
Ruleset di divisione (l'unico posto dove si scrive un numero)
  min_parking_pre 3 · post 3 · descent 3000 · gs_threshold 1.0 · disconnect 15
  sid 2.0 · route 5.0 · star 2.0 · approach 1.5 · timing 30 · speed250 10.0
      │
      ├── Cargo Tour        → cambia: disconnect 20
      ├── Ryanair Tour      → cambia: disconnect 25 · campo commento 1
      └── tutti gli altri   → nessuna differenza
```

Dodici file diventano un ruleset e due righe di specializzazione.

#### C.2 Domande da portare al tavolo

Cose che i file **non** dicono e che vanno decise insieme:

1. **Le regole generali del sistema HQ.** La pagina *Edit general tour rules/validation*
   contiene la versione ufficiale delle regole divisionali. Serve un export o uno screenshot:
   è la fonte da cui derivare il ruleset di divisione, i JSON del validatore ne sono solo un
   riflesso.
2. **`disconnect_tolerance_minutes` è la tolleranza per singola disconnessione o il totale?**
   Hai detto che serve anche un **massimo cumulato**: sono due parametri, non uno, e vanno
   separati (`max_single_disconnect_minutes`, `max_total_disconnect_minutes`).
3. **Il VFR Tour eredita tolleranze che non lo riguardano** (SID/STAR/approccio) e ha
   `alternate_required = true`. Va rivisto: probabilmente vuole un profilo di check suo, con i
   check IFR disabilitati e quelli VFR (14-16) accesi.
4. **Cinque tour senza vincolo di callsign**: è voluto o è una dimenticanza?
5. **Severità per check**: quali sono `fail` e quali `warning` nella pratica italiana? Dal
   registro reale sembra che semicircular levels e IFPS producano sia warning sia reject a
   seconda della recidiva — cioè la severità dipende dal **contesto disciplinare**, non solo
   dal check. Va deciso se modellarlo come regola o lasciarlo al giudizio del validatore (che
   è ciò che il §7.6.1 già permette).
6. **Quali check sono obbligatori per una divisione e quali facoltativi.** L'Italia usa
   Eurocontrol; altre divisioni no. Il modello lo prevede (§5.2, mappa `checks`), ma vale la
   pena scrivere quale sia il **profilo minimo** che ha senso per chiunque forki il progetto.
7. **Regole per leg** (§7.1.3): quali dei tour attuali ne avrebbero bisogno? Il caso «apri
   l'IFR entro X NM da…» da dove nasce, e su quali leg si applica?

### D. Riferimenti

- Validatore esistente: `D:\Programmazione\IVAO_Test\AutomaticValidatorTour\Tours Validator Instrument`
  (vedi il suo `doc/ARCHITETTURA.md` per i 16 check e le regole)
- Sistema HQ attuale: `https://tours.th.ivao.aero/`
- IVAO API v2: `https://api.ivao.aero/v2` — `/tracker/sessions`, `/tracker/sessions/{id}/flightPlans`,
  `/tracker/sessions/{id}/tracks`, `/users/{id}`, `/airports`
- Documentazione OAuth IVAO: <https://wiki.ivao.aero/en/home/devops/api/oauth-scopes>
- Esempi OAuth IVAO: <https://github.com/ivaoaero/OAuth-samples>
