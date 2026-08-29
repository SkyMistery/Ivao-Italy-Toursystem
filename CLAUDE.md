# Tour System IVAO Italy — orientamento

Sistema **ufficiale della divisione italiana** per i tour, l'Online Day, gli eventi e gli award.
Sostituisce l'uso del back-office di HQ (`tours.th.ivao.aero`) per i tour divisionali.
Gira su `tours.it.ivao.aero`, **.NET 10 + Blazor Server + EF Core + MariaDB 11.4** sul Plesk
della divisione. Proposta **approvata dalla direzione il 28/08/2026**.

**A che punto siamo:** F0 completa tranne il deploy, F1 completa, **F2 aperta**. **178 test
verdi** (64 unitari + 114 su MariaDB vera), più lo schema e i 40 invarianti provati dalla CI.
Il repository è sotto git dal 28/08/2026.

## Dove sta la verità

| File | Che cos'è | Regola |
|---|---|---|
| `db/schema.sql` | **Lo schema.** 72 tabelle, 102 FK, 213 indici, 88 CHECK, 8 colonne generate | Se diverge dalla prosa, **vince il file**: è l'unico dei due che il server sa rifiutare |
| `db/evoluzioni/` | Script numerati per i database già creati | Ogni modifica allo schema ne aggiunge uno, **e** aggiorna `schema.sql` |
| `db/invarianti.test.sql` | 40 violazioni che il server respinge | Ogni invariante nuovo si aggiunge qui, e deve **fallire** se lo si rompe |
| `db/prova-invarianti.sh` | L'esecutore di quella regola: carica lo schema pulito, conta i rifiuti | Gira in CI e in locale. Il numero atteso è **esatto**, non un minimo |
| `doc/ADR.md` | **52 decisioni**, con il perché e cosa le rimetterebbe in discussione | Si legge prima di cambiare idea su qualcosa |
| `doc/ARCHITETTURA.md` | Il progetto tecnico (176 KB) | Non si dà da leggere a nessuno; si consulta per sezione |
| `doc/VERIFICHE.md` | Nove misure sul campo, con il metodo per rifarle | Le misure vanno qui, non nell'ADR. **E9 è aperta e blocca l'intake di F2** |
| `doc/METODO.md` | **Come non ricascarci**: tre regole, un cancello, una domanda | Si legge prima di aprire una fase nuova. È corto apposta |
| `doc/PROPOSTA.md` | Le 5 pagine per la direzione | È il contratto: dice cosa abbiamo promesso |
| `doc/REVISIONE.md` | La revisione critica del 27/08: rilievi A/B/C/D | È una **lista di lavoro**, non un saggio. Le B ancora aperte sono il grosso di F2; **B1 è chiuso** (ADR-053) |
| `doc/ARCHIVIO_ATC.md` | Il poller ATC di `atc.it.ivao.aero` (ADR-029) | Va in produzione **entro novembre 2026**: la continuità dell'archivio non si recupera |
| `doc/RULESET_PROPOSTA_IT.md` · `doc/REGOLAMENTO_OD.md` | Regole GR/RR/IR · regolamento OD | |
| `data/hq/` | Estrazione dal pannello HQ del 28/08 | I numeri veri, 18 regolamenti, 12 template. Il `README.md` elenca **le cinque cose impreviste** che ha trovato |
| `authoring/` | Modello XLSX 2027 + generatore Python | Il formato di scambio con i tour manager (ADR-026, ADR-050, ADR-051) |

## Dove sta il codice

```
IvaoTourSystem.slnx
├── src/TourSystem.Domain/          entità, mappate a mano sullo schema (niente migrazioni EF)
├── src/TourSystem.Application/     casi d'uso, interprete del file di stagione, GCD, ruoli, i18n
├── src/TourSystem.Validation/      motore livello A — vuoto, arriva con F3
├── src/TourSystem.Infrastructure/  EF Core, client API IVAO, import/export, audit
├── src/TourSystem.Web/             Blazor Web App: login OIDC, back-office staff
├── src/TourSystem.Contracts/       DTO del contratto agent — vuoto, arriva con F3b
└── tests/                          64 unitari + 114 di integrazione su MariaDB vera
```

**Cosa funziona già:** login IVAO con i ruoli derivati dalle cariche · audit · i18n IT/EN ·
catalogo aeroporti e piste · importazione XLSX con anteprima delle differenze · form di modifica
della leg · clonazione della stagione · workflow di pubblicazione con i controlli di §11bis e la
**regola dei quattro occhi** (ADR-033: chi scrive un tour non lo approva, salvo che
`Division:AllowSelfApproval` lo consenta — per le divisioni con un solo tour manager).

**Di F2 c'è finora:** il PIREP e il dossier mappati su EF · la **coda di revisione con il lease**
di §7.6 (`ReviewDispatcher`): presa in carico con una sola `UPDATE` condizionata, TTL di 30
minuti, rinnovo e rilascio legati al token, e la coda che **nasconde a ogni validatore i propri
PIREP** invece di lasciarglielo scoprire contro il vincolo del server · la **decisione**
(`PirepDecider`): accetta o rigetta con il token del lease a comandare, motivo obbligatorio dal
catalogo `reason_code`, riga di `pilot_record` con la severità, e una riga di spiegazione
obbligata quando il validatore si scosta da quello che la soglia suggeriva.

⚠️ **Tre cose che il documento promette e il codice ancora non fa**, ed è meglio saperlo prima di
fidarsi: `to_modify` **è progettato ma non implementato** (ADR-053 e §7.2.5 — `PirepDecider`
conosce solo accetta e rigetta, e manca il lavoro periodico che scade i `to_modify`);
`expires_on` resta `null`, quindi **i warning non decadono**, contano tutti per sempre (serve
`warning_reset` nella configurazione di divisione, §7.6.1); e nessuno aggiorna
`pilot_tour_progress`, spedisce la mail di feedback o rivaluta gli award.

## Come si fa girare

```bash
docker compose up -d                                    # MariaDB 11.4, porta 3307
dotnet run --project "src/TourSystem.Web" --urls "https://localhost:7009"
dotnet test tests/TourSystem.UnitTests/TourSystem.UnitTests.csproj
dotnet test tests/TourSystem.IntegrationTests/TourSystem.IntegrationTests.csproj   # vuole il container

MARIADB="docker exec -i toursystem-db mariadb" bash db/prova-invarianti.sh   # le 40 violazioni
```

Gli stessi tre passi girano in CI su ogni push (`.github/workflows/ci.yml`): schema su MariaDB
11.4, invarianti, build senza warning e tutti i test. Il repository è
[SkyMistery/Ivao-Italy-Toursystem](https://github.com/SkyMistery/Ivao-Italy-Toursystem),
pubblico — coerente con ADR-002, che distribuisce il progetto per fork.
⚠️ La CI gira su **ubuntu**, e non è un dettaglio: alla prima esecuzione ha trovato un difetto
che su Windows non si vedeva (vedi [`METODO.md`](doc/METODO.md) §2). È l'ambiente del Plesk, non
quello di sviluppo, ad avere ragione.

Le credenziali IVAO stanno in `dotnet user-secrets` sul progetto Web (`Ivao:ClientId`,
`Ivao:ClientSecret`), **mai nel repository**. Quelle attuali sono temporanee e vanno sostituite.
I due test che parlano con l'API vera si saltano da soli se in ambiente mancano
`TOURSYSTEM_IVAO_CLIENT_ID` e `TOURSYSTEM_IVAO_CLIENT_SECRET`.

## Come si lavora qui — cinque abitudini che il progetto si è dato

1. **Se il server può rifiutarlo, lo rifiuta il server.** Non controlli applicativi dove un
   CHECK o una FK composita bastano. Lo schema usa spesso colonne generate STORED per le unicità
   parziali, e FK composite verso `(id, colonna)` per vincolare una riga a un *tipo* di riga
   padre. ⚠️ Una colonna generata **non può riferire una `AUTO_INCREMENT`** (`ERROR 1901`).
2. **I numeri del regolamento sono parametri, non costanti** (ADR-027) — con un default di
   divisione, sovrascrivibile dal tour, e **da pubblicare** quando si scosta.
3. **Ogni decisione va nell'ADR con il perché**, comprese quelle di non fare qualcosa. Il
   documento è già stato rifatto una volta perché accresceva e non toglieva mai: **ogni aggiunta
   ne sposti un'altra** — e «spostare» va preso alla lettera: ciò che esce deve **atterrare da
   qualche parte**, perché il valore di questo ADR è la memoria di trappole che nessuno
   ricostruirebbe. ⚠️ *Debito: le sette schede 045-051 restano tutte vive, quindi non si
   scaricano cancellando. Il 28/08 si è pagato in peso invece che in numero: la 052 è rientrata
   nella 033 (stesso principio), la stima delle ore della 030 è andata in PROPOSTA §4, il
   verbale dell'estrazione della 031 in `data/hq/README.md`, e la 016 e la 026 hanno perso la
   parte stantia. La 045, la 048 e la 053 ora dichiarano nell'indice **con che cosa scadono**:
   usciranno da sole. Il 29/08 si è pagato ancora in peso: la 053 costa 84 righe, e le due
   tabelle della 042 — parametri della diversion e modalità di `on_diversion` — sono uscite
   dall'ADR e atterrate in ARCHITETTURA §7.4bis, che già le portava quasi per intero. La 042
   passa da 99 a 71 righe; l'ADR cresce di 42 nette invece di 84.*
4. **Provare, non supporre.** Otto verifiche sul campo hanno ribaltato tre scelte di
   progetto. Lo schema si carica su MariaDB vera prima di dire che funziona, e il codice che
   parla con IVAO si prova contro IVAO.
5. **Un commento che descrive un comportamento o ha un test, o si cancella** ([`METODO.md`](doc/METODO.md)).
   Il difetto che questo progetto produce davvero non è il codice sciatto: è la **prosa che
   corre più veloce del codice**. Il 28/08/2026 cinque commenti descrivevano garanzie che non
   c'erano — e tre le ha trovate il primo test che le guardava. Poi la CI ne ha trovati altri
   due che **non erano invisibili: erano verdi**, cioè provati nel posto sbagliato.

## Le otto regole che il database NON impone

Stanno in `ARCHITETTURA.md` §11bis. **Sono implementate** in
`SeasonPlanInterpreter` (import) e `TourPublicationChecker` (pubblicazione): le regole 1, 2, 3, 5
e 7 bloccano, la 8 non è verificabile e si mostra come elenco dei parametri scostati.
Le 4 e 6 restano da fare, e riguardano l'archiviazione delle stagioni e le attività (F4).

⚠️ Le regole 1, 2, 3 e 5 vivono **in due posti** — l'interprete guarda il file, il checker
guarda il database — e servono entrambi. `Regole11bisTests` costruisce ogni violazione due volte
e pretende che tutte e due la fermino: non toglie la duplicazione, rende **rumorosa la
divergenza**. Al primo giro ha trovato un contenitore che non era importabile affatto.

## Trappole trovate sul campo — costano mezza giornata a riscoprirle

- **L'API IVAO non risponde uguale due volte.** Gli stessi campi tornano `null` in una chiamata
  e `""` in quella dopo: ogni numero opzionale passa da convertitori tolleranti (ADR-049).
- **Il nonce OIDC non sopravvive.** Il codice di autorizzazione è un JWT che non lo trasporta:
  la validazione va disattivata, PKCE resta (ADR-046).
- **Pomelo è fermo a EF Core 9.** Lo stack EF è pinnato a 9.x su runtime .NET 10 (ADR-045).
- **`CHAR(36)` è di Pomelo, non tuo: è il tipo che riserva ai GUID.** Mapparci sopra una
  `string` — `pirep.lock_token` — non sbaglia una query: **impedisce di costruire il modello**,
  cioè fa cadere l'applicazione all'avvio e *tutti* i test di integrazione insieme, con una
  `NullReferenceException` dentro EF che non nomina la colonna. La proprietà è un `Guid?`.
- **Un `DbCommand` scritto a mano non entra nella transazione di EF.** MySqlConnector lo rifiuta:
  va passata esplicitamente a ogni comando.
- **In Blazor Server un servizio *scoped* vive quanto il circuito**, cioè ore. Le pagine aprono
  uno scope per operazione, mai iniettano un `DbContext`.
- **Nel file di stagione, una riga che comincia con `#` è un commento** — esempi e note. Senza
  quella convenzione il modello vuoto produceva ventiquattro tour fatti di note.
- **Su Linux una cultura inventata non solleva: la fabbrica.** .NET usa ICU fuori da Windows, e
  `CultureInfo.GetCultureInfo("zz-QQ-nonexiste")` torna una cultura buona invece di
  `CultureNotFoundException`. Il codice che valida le lingue chiede l'appartenenza a
  `GetCultures(AllCultures)`, non prova a costruirla. ⚠️ **Il Plesk è Linux, il PC di sviluppo
  no**: qualunque comportamento che dipende dalla piattaforma va provato in CI, non qui.
- **Un test che si appoggia a dati che nessuno ha messo lì apposta non prova quello che dice.**
  Dodici test di integrazione cercavano aeroporti in `airport_cache`, piena sul PC di sviluppo
  perché l'app l'aveva sincronizzata. `CatalogoDiProva` li semina il test stesso.

## Che cosa manca

**Per chiudere F0:** il **deploy** su `tours.it.ivao.aero`. Non ancora possibile — ⚠️ e *perché*
non lo sia non è scritto da nessuna parte: prima di pianificarlo, chiedere se manca l'accesso al
Plesk, il DNS, l'hosting .NET o le credenziali IVAO definitive (quelle attuali sono temporanee).

**Prima del seed di F1**, lavoro sui dati: flotte da prosa a codici ICAO, quattro regolamenti e
quattro template da tradurre, `FL660` da decidere, GR4 da riscrivere come default.

**Per finire F2**, in ordine di utilità:

1. La **mail di feedback** (outbox). Non è rimandabile per una ragione di merito: §7.2.2 fonda
   la tolleranza sul reject — e ADR-053 il termine della correzione — sull'assunto che «la
   notifica è immediata». Senza, quei termini non misurano quando il pilota poteva sapere:
   misurano quando ce ne siamo ricordati. ⚠️ `outbox_message.lock_token` è un altro `CHAR(36)`:
   vedi la trappola di Pomelo qui sopra.
2. Il **cockpit**: la coda e la decisione esistono, ma non c'è nessuna schermata che le usi.
3. **`to_modify`**: progettato (ADR-053, §7.2.5), da implementare. È un ramo in più in
   `PirepDecider` e un **lavoro periodico** che porta a `withdrawn` gli scaduti — con un battito,
   altrimenti il giorno che smette di girare non se ne accorge nessuno.
4. `pilot_tour_progress`, che oggi nessuno aggiorna, e lo sblocco forzato del lease (§7.6.7).

⚠️ L'**intake** — la «proposta automatica del volo» di §7.2 — è **fermo su E9**: non sappiamo
come si chiedono all'API le sessioni del tracker di un pilota. Tre forme provate contro l'API
vera il 29/08, tre esiti e nessuno utile; il dettaglio e il metodo per rifarlo stanno in
[`VERIFICHE.md`](doc/VERIFICHE.md). Serve la documentazione di `api.ivao.aero/docs` o una
domanda a HQ. **Non ci si costruisce sopra a indovinare**: è esattamente ciò che ADR-049 è già
costato una volta.

**Poi:** F3 validazione livello A · F4 portale e Online Day · F5 eventi e
award · F6 consolidamento · F7 Discord (webhook) · F8 Pilot Life (rinviata).
Fuori fase e **prima di tutto**: il poller ATC su `atc.it.ivao.aero` (ADR-029), in produzione
entro novembre 2026.

**Le decisioni che restano da prendere** prima di F3 e F4 sono i rilievi B ancora aperti di
[`REVISIONE.md`](doc/REVISIONE.md) — B1 è chiuso (ADR-053), il resto no. I più vicini: **B2**
(non esiste modo di rettificare una decisione umana sbagliata), **B3** (l'iscrizione a un tour
non esiste come concetto), **B11** (la coda non ha priorità né SLA: oggi ordina solo
unmatched-prima-poi-per-data, che è quanto §7.2 specifica).

**Debiti minori:** i token di Atmosphere non sono ancora integrati (serve una pipeline che non
li forki nel repository, ADR-005); il CSS è dichiaratamente di servizio.

## Cosa NON riproporre

Sono state valutate e respinte: **pre-check del piano prima del volo** (fuori perimetro),
**modulo di contestazione nel portale** (si contesta per mail, ADR-034), **Discord
bidirezionale** (solo webhook in uscita, ADR-040), **prova di ripristino del backup**,
**griglia di editing delle leg** (ADR-028), **completamento a punti** (ADR-050), gamification e
classifiche pubbliche.

## Due cose da tenere a mente sul contesto

- Il progetto è **mille ore su una persona sola**, con ~150 ore l'anno di esercizio. Il rischio
  non è tecnico, è di tenuta: le funzioni nuove si aggiungono dopo che il sistema fa il lavoro
  per cui è stato approvato.
- **`api.ivao.aero` si raggiunge dal PC di sviluppo** — verificato il 28/08/2026, contro quanto
  si credeva prima. `tours.th.ivao.aero` resta raggiungibile solo dal browser. Il Plesk della
  divisione arriva all'API **v2**.
