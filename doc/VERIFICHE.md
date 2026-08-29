# Verifiche sul campo — 27/08/2026, aggiornate al 29/08/2026

> Esiti delle verifiche elencate nella sezione E di [`REVISIONE.md`](./REVISIONE.md).
> Ogni voce riporta **come** è stata misurata, così che il risultato sia ripetibile.

| # | Verifica | Stato | Esito in una riga |
|---|---|---|---|
| E1 | Permesso di HQ / titolarità dati | ✅ **chiusa** | Autonomia verificata, VM su infrastruttura IVAO, titolare del trattamento resta IVAO |
| **E2** | **Risoluzione temporale del tracker** | ✅ **misurata** | **Mediana 10,1 s** su 23 voli reali: sufficiente per tutte le manovre di §7.1.4 |
| **E5** | **Lo schema §6.2 è caricabile?** | ❌ **no** | Si ferma su `pirep_session`; e cinque tabelle sono senza chiave primaria |
| **E4** | **Costo attuale della validazione** | ✅ **misurata** | **~5 minuti a leg per validatore**: il progetto ha margine, vedi l'aritmetica sotto |
| **E6** | **Sim rate 2x/4x** | ✅ **testata su tracce sintetiche** | Il rapporto separa nettamente: 1x ≤ 1,012 · 2x ≥ 1,946. Zero falsi positivi su 1.536 campioni |
| **E3** | **Python sull'hosting** | ❌ **no** | Non gira: il livello A va riscritto in C#. La duplicazione è reale — vedi §E3 per come contenerla |
| **E8** | **Copertura dei dati pista** | ✅ **misurata, e ha cambiato la fonte** | OurAirports: soglie per il **37%**. Si e' passati all'**API IVAO** con OurAirports come paracadute (ADR-049): **24.039** aeroporti, **8.549** con IATA — piu' di entrambe le fonti da sole |
| **E9** | **Come si chiedono le sessioni del tracker di un pilota** | ❌ **aperta, e blocca l'intake di F2** | Tre forme provate, tre esiti diversi e nessuno utile: **503**, **404**, **400 con corpo vuoto**. Il token e il whazzup funzionano, quindi non e' un problema di credenziali |

---

## E2 — Risoluzione temporale del tracker ✅

**Come.** Nessuna chiamata all'API: il validatore conserva un log per volo in
`logs/flights/AAAA-MM/GG/*.json`, che riporta `track_points`, `connection_time` e
`disconnection_time`. L'intervallo medio di campionamento di ogni volo è
`(disconnessione − connessione) / (punti − 1)`. Sono stati usati **60 log**, deduplicati per
volo distinto.

**Risultato — 23 voli reali, 14.913 punti di traccia complessivi:**

```
mediana            10,1 s
media              12,1 s
intervallo         7,9 s  …  12,9 s     (voli reali)
```

Il campione copre aeromobili e operatori diversi — `CFG7UV`, `RYR4851`, `VOE8555`, `DLH2JV`,
`ITY295`, `ADH005`, `BCS4245`, `OSE120`, `N43XS` — con durate da 59 a 166 minuti, quindi non è
un artefatto di un singolo tipo di volo.

> Un volo del campione ha un intervallo di **58,9 s**: è il **volo demo sintetico** generato da
> `sample_flight.py` (108 punti su 105 minuti), non un volo reale. Escluso dal calcolo. Vale però
> come nota per chi svilupperà: **il volo demo non è rappresentativo della risoluzione reale**, e
> tarare un algoritmo su di esso porta fuori strada.

### Che cosa significa per §7.1.4

Il rilievo della revisione ipotizzava un campionamento fra 15 e 60 secondi, che avrebbe reso non
rilevabili le manovre brevi. **L'ipotesi è smentita: a ~10 secondi il margine c'è.**

| Manovra | Durata tipica | Campioni attesi | Verdetto |
|---|---|---:|---|
| Regola dei 3 minuti al parcheggio | 180 s | ~18 | **Robusta** |
| Circuito di traffico | 4–8 min | 25–50 | **Robusta** |
| Riattaccata | 60–120 s | 6–12 | **Robusta** |
| Pista di atterraggio | finale, 2–3 min | 12–18 | **Robusta** |
| **Touch-and-go** | **10–20 s a terra** | **1–2** | **Al limite ma praticabile** |

Sul touch-and-go vale la pena essere precisi, perché è il caso critico. Con campionamento
periodico di passo *P* e permanenza al suolo di durata *T*, la probabilità di cogliere almeno un
campione è `min(1, T/P)`. Con *P* = 10 s: un T&G da 15 s è colto con certezza pratica; uno da 8 s
può sfuggire. Nel caso peggiore osservato (*P* = 12,9 s) un T&G da 10 s ha circa il **78%** di
probabilità di lasciare un campione.

Da cui due conseguenze operative:

1. **La conferma del touch-and-go non può poggiare solo sul flag `onground`.** Va affiancata al
   **profilo verticale**, che alla stessa risoluzione mostra chiaramente discesa fino alla quota
   di campo e successiva risalita — un segnale lungo decine di secondi, non uno di dieci.
2. **`touch_and_go` mancante non può valere `fail` da solo.** Severità `warning` con revisione
   umana: il costo di un falso negativo (il pilota lo ha fatto e il sistema non lo vede) è che un
   validatore guarda la traccia, ed è accettabile; il costo di un falso positivo su una politica
   senza deroghe non lo è.

### Ciò che resta non verificato

I log riportano il **numero** dei punti, non i punti. Non è quindi stato possibile misurare né la
**dispersione** degli intervalli (un campionamento medio di 10 s con code a 40 s si comporta
diversamente da uno regolare), né soprattutto **l'affidabilità del flag `onground`**, che è
l'altra metà della domanda.

*Verifica residua, breve:* scaricare **una** traccia di un volo con touch-and-go noto e guardare i
punti attorno al contatto — intervalli reali e comportamento del flag. È l'unica cosa che manca
per chiudere §7.1.4.

### Un dato collaterale che chiude una discrepanza aperta

A ~10 s per campione, la regola HQ *«first and last 3 tracks = 0 kts»* copre **circa 30 secondi**.
Il regolamento (GR5) ne chiede **180**. Cioè il sistema attuale sta verificando **un sesto** della
regola scritta — il che spiega perché nel dossier reale compaiano contestazioni sui 3 minuti
(«3 min, Warning», «3 Minute rule not ok») nonostante il check automatico dia `ok`: le due cose
misurano fatti diversi. La discrepanza n. 4 di `RULESET_PROPOSTA_IT.md` §5 è quindi confermata e
quantificata: non è una sfumatura di implementazione, è un fattore sei.

---

## E5 — Lo schema §6.2 non è caricabile ❌

**Come.** §6.2 è stato tradotto in DDL eseguibile — tipi plausibili, ma **chiavi e vincoli
riportati esattamente come dichiarati** — e caricato su un server MariaDB reale.

> *Caveat*: la versione disponibile in laboratorio è **10.11**, non la 11.4.10 di produzione. Per
> ciò che si sta verificando qui (correttezza delle chiavi, presenza delle PK, indicizzabilità)
> le due versioni si comportano allo stesso modo.

### Il caricamento si interrompe

```
ERROR 1072 (42000) at line 55: Key column 'division_id' doesn't exist in table
  CREATE TABLE pirep_session (pirep_id, ivao_session_id, seq,
                              UNIQUE(division_id, ivao_session_id))
```

Il rilievo **C-B1** è confermato dal server, non da una lettura: `pirep_session` non contiene
`division_id`. E non è una tabella qualsiasi — quel vincolo è citato **tre volte** nei documenti
come la garanzia strutturale contro il doppio riporto (§7.2 «Anti-duplicato strutturale»,
`RULESET` §4.2, App. A check 20). La garanzia più citata del progetto è, oggi, l'unica riga che
impedisce allo schema di esistere.

### Cinque tabelle senza chiave primaria

```
leg_aircraft · leg_callsign_rule · pilot_record_reason · tour_default_fleet · tour_hub
```

Conseguenze concrete: nulla impedisce di inserire due volte lo stesso aeromobile sulla stessa
leg, o lo stesso reason code sullo stesso record; e **EF Core mappa una tabella senza chiave in
sola lettura**, quindi quelle cinque non sarebbero nemmeno scrivibili tramite il modello.

### Una chiave esterna dichiarata non si può creare

```
ERROR 1005 (HY000): Can't create table `app_user` (errno: 150
  "Foreign key constraint is incorrectly formed")
  → app_user.division_code REFERENCES division(code)
```

`division.code` non è dichiarata `UNIQUE`, quindi non può essere il bersaglio di una FK.
Conferma **C-M1**.

### Gli indici: quattro query di §10 fanno scansione completa

Il documento dichiara **15 indici su 43 tabelle**. Interrogando l'ottimizzatore sulle query che
gli endpoint di §10 richiedono:

| Query (endpoint) | `possible_keys` | Esito |
|---|---|---|
| `/api/me/awards` → `award_proposal WHERE pilot_vid` | **NULL** | **scansione completa** |
| `/api/me/activities` → `activity_participation WHERE vid` | **NULL** | **scansione completa** |
| eventi del pilota → `event_participation WHERE vid` | **NULL** | **scansione completa** |
| `audit_log WHERE entity, entity_id` | **NULL** | **scansione completa** — la tabella non ha alcun indice |
| `/api/me/pireps` → `pirep WHERE pilot_vid ORDER BY submitted_at` | `pilot_vid` | usa il prefisso, ma **ordina con filesort** |
| `CHK_18` → `pirep WHERE pilot_vid AND flight_date` | `pilot_vid` | scansiona **tutti** i PIREP di quel pilota, di ogni tempo |

La causa è sempre la stessa: gli unici indici su quelle tabelle sono `UNIQUE` che **iniziano con
l'entità padre** — `(award_link_id, pilot_vid)`, `(occurrence_id, vid, role)`, `(event_id, vid,
role)` — mentre tutte le pagine «i miei…» del portale partono dal **pilota**. Conferma **C-I9**.

> Nota metodologica: nel test alcuni indici su `pirep` (`leg_id`, `report_id`) compaiono perché
> creati automaticamente dalle chiavi esterne che ho aggiunto io per provarle. Il documento, da
> solo, ne dichiara tre.

### Che cosa comporta

Nessuno di questi difetti è difficile da correggere — sono una colonna, cinque `PRIMARY KEY`, una
`UNIQUE` e sei indici. Il punto è un altro, ed è il rilievo di metodo della revisione: **§6.2 è
una lista di nomi di colonna**, e in quella forma un errore che il server rifiuta può
sopravvivere a sedici revisioni e a tre riletture. Convertirlo in un `.sql` versionato accanto al
codice — che è poi ciò che le migrazioni EF Core produrranno comunque — toglie di mezzo per
sempre un'intera classe di rilievi.

---

## E4 — Quanto costa oggi la validazione ✅

**Dato dallo staff: circa 5 minuti a leg, per validatore.**

Manca il moltiplicatore — quante leg valida la divisione in un anno — ma un ordine di grandezza
si ricava dai dati che abbiamo. Gli ID dei PIREP nel sistema HQ sono una sequenza globale, e nelle
pagine salvate ce ne sono due coppie datate:

```
848443  →  23/05/2026 20:35        544103  →  25/04/2024 20:29
852690  →  05/06/2026 14:13        548006  →  04/05/2024 13:55
Δ 4.247 ID in 12,7 giorni          Δ 3.903 ID in 9,1 giorni
≈ 334 leg/giorno                   ≈ 429 leg/giorno
```

Sono **tutte le divisioni insieme**: circa 120.000–160.000 leg l'anno su tutta la rete. La quota
italiana non la conosciamo; ipotizzando che l'Italia valga fra l'8% e il 15% del totale:

| | Leg/anno IT | Ore/anno di validazione | Per validatore (÷7) |
|---|---:|---:|---:|
| stima bassa (8%) | ~10.000 | **~830 h** | ~120 h/anno ≈ 2,3 h/settimana |
| stima alta (15%) | ~24.000 | **~2.000 h** | ~285 h/anno ≈ 5,5 h/settimana |

**Che cosa ne segue.** La revisione poneva la domanda giusta — *«se la validazione costa tre ore
alla settimana in totale, un sistema che ne chiede due di manutenzione non giustifica 1.000 ore di
costruzione»* — e la risposta è che **non siamo in quello scenario**. Con 830–2.000 ore l'anno
spese oggi, un'automazione che porti i 5 minuti a 2 (i check già fatti, il modulo precompilato, il
volo già agganciato) libera **500–1.200 ore l'anno**. Contro un costo di costruzione stimato
attorno alle 1.000 ore, il rientro è **fra uno e due anni**, e da lì in avanti è tutto guadagno.

> **Attenzione all'ipotesi.** L'unica incognita è la quota italiana, ed è una stima, non un dato.
> Il numero vero si legge dalla pagina *Statistics* del pannello admin: quante leg ha validato la
> divisione nell'ultimo anno. Vale la pena andarlo a prendere, perché è **il** numero che giustifica
> il progetto davanti alla direzione — e a differenza di tutto il resto di questo documento sta in
> una schermata sola.

Da notare anche che le 5 ore/settimana della stima alta sono per **volontari**: il vero costo non
è economico, è che sette persone dedicano quel tempo a una attività ripetitiva invece che ai tour,
agli eventi e alla formazione.

---

## E6 — Sim rate: test su tracce sintetiche ✅

Non essendo disponibile un simulatore, il check è stato provato **generando tracce** in cui la
distanza percorsa non corrisponde alla velocità riportata, e verificando se il rapporto

```
GS_posizionale = distanza ortodromica fra due campioni / intervallo di tempo reale
rapporto       = GS_posizionale / GS_riportata
```

separa il tempo reale dalla compressione temporale **in presenza del rumore vero**.

**Modello.** Integrazione a passo di 1 secondo con: virate continue (1,5–3 °/s per 10–40 s),
profili di accelerazione in salita e discesa, campionamento irregolare con la statistica misurata
in E2 (media 10,1 s, jitter 2,5 s), timestamp arrotondati al secondo, coordinate quantizzate a 4
decimali come nei log reali, buchi occasionali nella traccia.

**Risultato:**

```
                                       mediana    p01     p99     min     max
1x  medio raggio                        1.000    0.988   1.007   0.979   1.009
1x  molte virate (VFR / circuiti)       0.999    0.977   1.006   0.972   1.010
1x  campionamento peggiore 12,9 s       1.000    0.974   1.006   0.953   1.008
1x  volo corto 25 min                   1.000    0.983   1.008   0.977   1.012
2x  intero volo                         1.999    1.969   2.011   1.946   2.012
2x  solo in crociera                    1.994    0.991   2.009   0.980   2.012
4x  intero volo                         4.000    3.948   4.018   3.877   4.025
```

**Separazione: 1x non supera mai 1,012 · 2x non scende mai sotto 1,946.** Fra le due c'è quasi un
punto intero di margine. Con soglia in qualunque punto fra 1,15 e 1,50: **zero falsi positivi su
1.536 campioni a 1x, zero mancati su 506 campioni a 2x.**

**Tre conclusioni operative.**

1. **La soglia consigliata è ~1,25 su una mediana scorrevole** di ~30 campioni, non sul singolo
   campione. La mediana scorrevole non cambia nulla sul caso pieno (già perfetto) ma serve al caso
   realistico della **compressione parziale**: chi accelera solo in crociera produce una
   distribuzione bimodale, che la mediana per finestra individua e la mediana globale annacqua.
2. **La pausa del simulatore è l'anomalia opposta e va rilevata a parte.** Con il sim in pausa la
   posizione non avanza mentre la GS riportata resta di crociera: il rapporto tende a **zero**. È
   anch'essa una violazione di GR1, ma è un'altra regola e merita un altro codice.
3. **Resta il rischio dei dati, non della matematica.** Il test dimostra che *la metrica separa*;
   non dimostra che i dati reali si comportino come il modello. Interpolazioni del tracker, deriva
   dell'orologio del client, punti duplicati o fuori ordine possono produrre rapporti anomali su un
   volo perfettamente onesto.

**Verifica residua, e costa poco:** far girare la stessa metrica sulle **tracce reali** già
disponibili via API. Se la distribuzione si concentra su 1,00 con la dispersione vista qui, il
check è pronto; se compaiono code inspiegate, sono artefatti dei dati e vanno capiti *prima* di
accusare qualcuno.

E in ogni caso resta valida la raccomandazione della revisione: **`CHK_21` parte in `info`,
visibile solo allo staff, per una stagione intera.** La matematica è solida; l'accusa di barare no,
finché non l'ha vista funzionare su dati veri.

> Lo script è riproducibile: genera i profili, calcola i rapporti e stampa la tabella qui sopra.
> Va conservato come test di regressione del check.

---

## E3 — Python non gira sull'infrastruttura ❌

**Esito: negativo.** Sulla VM che ospiterà il sito non è possibile far girare un processo Python.
Cade quindi la scorciatoia — riusare il validatore esistente come agent `capabilities: ["A"]` — e
**i dieci check di livello A vanno riscritti in C#**.

Ne consegue che **la contraddizione segnalata dalla revisione ([D2](./REVISIONE.md#d2)) è reale e
non eliminabile**: dieci check avranno due implementazioni, in due linguaggi. La frase di §8.3
«nessuna duplicazione di logica» era falsa e va corretta, non aggirata. Quello che si può fare è
**contenere il danno**, e ci sono tre mosse concrete.

### Quanto costa davvero la riscrittura

Il codice Python da portare non è omogeneo: sei check sono banali, due trascinano dietro
un'infrastruttura intera. Righe di codice effettive (commenti e righe vuote escluse):

| Gruppo | Check | Righe da portare | Note |
|---|---|---:|---|
| **Leggero** | 01 orario · 02 disconnessioni · 03 callsign · 04 alternato · 05 parcheggio · 13 equipaggiamento/PBN | 330 + ~100 di supporto (`geo`, `phases`) | Aritmetica su orari, stringhe e campi del FPL. Nessuna dipendenza esterna |
| **Medio** | 11 rateo di discesa · 15 quote VFR | 166 + `vertical_profile` (314) | Il profilo verticale serve a tre check, si porta una volta sola |
| **Pesante** | 08 livelli semicircolari · 09 250 kt | 265 + `vertical_profile` (314) + tutto lo stack meteo (~950: Open-Meteo, fallback GFS, cache su disco, livelli) + un'implementazione del modello magnetico **WMM** | È qui che sta il costo vero |
| **Pesante** | 12 copertura ATC | 390 (`atc_coverage` + check) | E dipende comunque dall'archivio ATC, che va costruito prima (C-B5) |

In totale **circa 2.800–3.000 righe**, di cui **~1.900 sono meteo, profilo verticale e copertura
ATC**. La stima di 3-4 settimane della fase F3a vale per il gruppo leggero; per il resto, con una
persona nei ritagli, si parla di mesi.

### Le tre mosse per contenere il danno

**1. Riscrivere per frequenza, non per completezza.** Il gruppo leggero — sei check, ~430 righe —
si porta in un paio di fine settimana e copre gli errori procedurali più comuni (parcheggio,
alternato, callsign, orari, equipaggiamento), ai quali si aggiungono i check nuovi 17 (atterraggio
valido), 18 (limite giornaliero) e gli indizi di rotta di §8.2.1, che in C# sono banali. I due
pesanti — livelli semicircolari e 250 kt — restano `unavailable` sul server e li fa l'agent, che
per IVAO Italy c'è. Sul server arrivano quando arrivano.

> Va detto per onestà che i due check pesanti sono anche i più produttivi nel registro reale
> (semicircolari 17 occorrenze, 250 kt 7, insieme più di tutti i leggeri messi assieme). Non è un
> rinvio indolore: è la scelta di avere subito otto check ovunque invece di dieci fra sei mesi.

**2. Togliere la duplicazione dove è possibile: il validatore standalone smette di essere
autoritativo sul livello A.** Oggi §8.3 prevede che in modalità manuale il validatore esegua tutti
e 16 i check — ed è lì che nasce la doppia verità. La correzione: in modalità standalone e **con
rete disponibile**, l'app chiede al server i risultati di livello A invece di calcolarli, e in
locale esegue solo B e C. Il codice Python del livello A resta come **fallback offline**, marcato
esplicitamente *non autoritativo*: se i due divergono, vince il server, e la divergenza è una
degradazione nota invece che un baco di correttezza.

**3. Un corpus di conformità in CI — e la parte migliore è che esiste già.**
In `logs/flights/` ci sono **39 log con gli esiti completi** del motore Python su voli reali: per
ciascuno, l'elenco dei check con `status` e `details`. Sono casi d'oro pronti all'uso.

```
input  = traccia + piano di volo + ruleset          (già nei log)
atteso = gli esiti registrati dal motore Python     (già nei log)
```

Un job di CI che esegue l'implementazione C# su quei 39 casi e confronta gli esiti trasforma la
divergenza fra i due motori in **un test rosso**, invece che in un pilota respinto dal server e
assolto dallo standalone. È la sola difesa strutturale contro il problema, costa poco, e va messa
in piedi **prima** di scrivere il primo check in C#, non dopo.

Il corpus va poi allargato con i casi che i log non coprono: oggi i check 14-17 (VFR) compaiono in
2-3 log soltanto, e l'equipaggiamento in uno.

### Una nota per chi forka

Questa è una limitazione **della nostra infrastruttura**, non del disegno. Una divisione che metta
il sistema su una VM propria con accesso alla shell può far girare il motore Python come agent
`capabilities: ["A"]` e non riscrivere nulla. Il protocollo lo prevede già: vale la pena
**tenere la capacità `A` nel contratto dell'agent** anche se IVAO Italy non potrà usarla — costa
zero e regala agli altri la strada corta.

---

## E7 — Il Plesk della divisione raggiunge `api.ivao.aero` ✅

**Chiusa il 28/08/2026 dall'autore.** Dal Plesk divisionale le API di IVAO si raggiungono
attraverso **`v2/`**, quelle documentate su `api.ivao.aero/docs`. Ne segue che **ADR-029 regge**:
il poller dell'archivio ATC può vivere su `atc.it.ivao.aero` e il Worker Cloudflare si spegne
quando il nuovo archivio è in servizio.

> **Rettifica del 28/08/2026, in giornata.** Qui c'era scritto che «il container e il PC di
> sviluppo non ci arrivano». **Non è vero**, ed era un assunto mai misurato: dal PC di sviluppo
> `api.ivao.aero` risponde in 139 ms, con TLS valido, e l'intero client macchina —
> `client_credentials`, catalogo aeroporti, piste — è stato scritto e provato da lì. Resta vero
> per `tours.th.ivao.aero`, che si guarda solo dal browser.
>
> Vale come promemoria sul metodo: un assunto scritto in un documento e mai misurato ha lo
> stesso aspetto di un fatto, e costa quanto un errore.

## E8 — Quanto copre davvero OurAirports sulle piste ⚠️

**Come.** Scaricati `airports.csv` (12,7 MB) e `runways.csv` (4,0 MB) da OurAirports il
**28/08/2026**, importati nella cache con il codice di F0 e contati sul database. Le righe
della fonte sono state ricontate a parte con uno script, per non misurare il nostro filtro
invece del dato.

**Risultato.**

```
aeroporti con ICAO vero, in cache             19.778
  di cui con almeno una testata usabile        7.377   (37%)

righe di runways.csv                          48.199
  con airport_ident di 4 lettere              18.273
    chiuse                                       698
    SENZA alcuna coordinata di soglia          7.193   (39%)

aeroporti distinti citati dalle piste         13.862
  presenti nella nostra cache                 13.699
```

Lo scarto fra **13.699 aeroporti che hanno righe di pista** e **7.377 che hanno una testata
usabile** non è colpa del filtro: sono righe che nella fonte **non hanno le coordinate della
soglia**. Senza quelle, la riga non è nemmeno rappresentabile — `runway_cache.lat_thr` è
`NOT NULL`, e lo schema ha ragione: una testata senza posizione non serve al check che la usa.

**Il dato che conta è però un altro**, perché i tour non si volano sugli eliporti:

| Gruppo | Totale | Con piste |
|---|---|---|
| Aeroporti italiani con IATA | 51 | **47** |
| Aeroporti mondiali con IATA | 8.118 | 5.348 |
| Tutti | 19.778 | 7.377 |

I quattro italiani scoperti sono Comiso, Belluno, Oristano-Fenosu e un eliporto alle Tremiti.

**Un caso che vale come controprova.** Fiumicino ha tre piste parallele, ma in cache ne
compaiono due: la `16C/34C` nella fonte ha `closed = 1` **e** nessuna coordinata di soglia. Il
filtro non ha perso un dato, ha rifiutato una riga che non c'era.

**Che cosa ha comportato.** Questa misura ha fatto cambiare la fonte. Alla domanda «l'API di
IVAO non li ha?» la risposta è sì, e i numeri sono migliori: **22.641 aeroporti** (contro 19.778),
**190 italiani** (contro 153), la **variazione magnetica su tutti**, e le piste su richiesta che
coprono tre dei quattro buchi italiani. Vedi **ADR-049**; da lì in poi OurAirports non è più la
fonte della cache aeroporti.

Resta valida, e anzi rafforzata, la conseguenza sul motore: il **check 10 `landing_runway`**
(§8, livello A) può girare solo dove le soglie esistono, quindi **deve restituire `unavailable`
quando la pista non è in cache, mai `reject`**. Rigettare un atterraggio corretto perché a noi
manca un dato è il peggior tipo di falso positivo — quello che il pilota non può né prevedere né
contestare con successo.

**Come rifarla.** Avviare l'applicazione con la cache vuota o vecchia, poi:

```sql
SELECT COUNT(*) FROM airport_cache;
SELECT COUNT(DISTINCT icao) FROM runway_cache;
SELECT COUNT(*) FROM airport_cache a
WHERE a.iata IS NOT NULL
  AND NOT EXISTS (SELECT 1 FROM runway_cache r WHERE r.icao = a.icao);
```

---

## E9 — Come si chiedono le sessioni del tracker di un pilota ❌ aperta

**Perché conta.** È il primo passo di §7.2: il pilota dichiara di aver volato una leg e il
sistema gli **propone il volo** interrogando l'API per il suo VID. Senza il contratto di quella
chiamata, l'intake di F2 si scriverebbe su una forma supposta — che è precisamente ciò che
ADR-049 è già costato una volta.

**Come, il 29/08/2026.** Token `client_credentials` con le credenziali di sviluppo (quelle di
`dotnet user-secrets`), poi tre GET con `Authorization: Bearer`. Il VID di prova è un pilota
qualunque preso dal whazzup pubblico in quel momento.

| Chiamata | Esito |
|---|---|
| `GET /v2/tracker/sessions?limit=2` | **503** Service Unavailable |
| `GET /v2/users/{vid}/tracker/sessions?limit=2` | **404** Not Found |
| `GET /v2/tracker/sessions/pilots?userId={vid}` | **400** Bad Request, **corpo vuoto** |
| idem, con `from=`/`to=` · idem, senza `userId` | **400**, corpo vuoto |

**Cosa si può concludere, e cosa no.** Il token si ottiene e vale mezz'ora, e
`GET /v2/tracker/whazzup` risponde con i dati veri: **non è un problema di credenziali né di
raggiungibilità** — E7 regge. Il 404 dice che quella forma non esiste. Il **400 su
`/tracker/sessions/pilots` è l'indizio buono**: l'endpoint c'è, e rifiuta i parametri che gli
abbiamo dato. Ma risponde con un corpo vuoto, quindi non dice quali vuole, e tirare a indovinare
su un'API che ci ospita gratis è il modo di farsi limitare.

**Cosa serve per chiuderla.** La documentazione di `api.ivao.aero/docs` sulla famiglia
`/tracker/sessions`, oppure una domanda a HQ. Finché resta aperta, di F2 si costruisce tutto il
resto — la coda, la decisione, il feedback — che non dipende da questa chiamata.

## E2 residuo — affidabilità del flag `onground` ✅ chiuso per decisione

**28/08/2026, decisione dell'autore: dieci secondi di campionamento sono sufficienti.** Non si
fa l'esame punto per punto di una traccia.

Resta valida la conclusione di E2, che non è in contraddizione ma va tenuta: a 10 s un
touch-and-go lascia **uno o due campioni**, quindi la sua conferma **non può poggiare sul solo
flag `onground`** — va affiancata al profilo verticale, e da sola non può valere `fail`.
La decisione dice che il dato basta; non dice che un campione basta a fondare un rifiuto.

## E6 residuo — metrica del sim rate sulle tracce reali ⏳ confermato non bloccante

Si farà quando ci saranno tracce reali dal server. `CHK_21` parte comunque in `info` per una
stagione (ADR-036 lo misura), quindi non blocca nulla.

