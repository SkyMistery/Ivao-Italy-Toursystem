# Proposta di Ruleset — IVAO Italy

> Documento di lavoro per la definizione delle regole del nuovo Tour System.
> Ogni regola è accompagnata dalla **fonte** e da **esempi reali** presi dallo storico di
> validazione, così che la discussione parta da fatti e non da impressioni.
>
> Versione 0.4 — 27/08/2026 · complementare a [`ARCHITETTURA.md`](./ARCHITETTURA.md)
>
> **0.4**: **le quindici decisioni sono chiuse** (§8), più quella sul versionamento del ruleset
> che era rimasta aperta. I valori decisi sono scritti nel ruleset di §6.1; §7.1 non è più un
> nodo. Il criterio che le attraversa quasi tutte: **il numero non si incide nel codice, si
> configura** — con un default di divisione, sovrascrivibile dal tour.
>
> **0.2**: la divisione lascia il sistema HQ, quindi i valori HQ sono un termine di paragone e
> non un vincolo (§5) · l'esenzione «alta velocità» diventa un campo del modulo e non una regex
> (§4.4) · il touch-and-go trova casa nelle manovre obbligatorie di leg (§7.3).

---

## 0. Da dove viene questo documento — e cosa NON ho potuto leggere

**Non ho accesso al pannello admin di `tours.th.ivao.aero`**: non posso autenticarmi né navigare
il sistema live. Tutto ciò che segue viene da tre fonti locali:

| Fonte | Contenuto | Copertura |
|---|---|---|
| `Ui-test/Admin - IVAO Division Tour System.html` | Pagina di validazione completa (LEG-ID 852260, Marco Silingardi, Dangerous Airports 2026) | Regolamento generale **integrale** IT/EN, regole individuali del tour, esiti automatici HQ, dossier di 83 righe |
| `Ui-test/Admin - IVAO Division Tour System2.html` | Idem (LEG-ID 849810, Giulio Cesare Buldrini, stesso tour) | Dossier di 24 righe |
| `Tours Validator Instrument/src/tours/tours/*.json` | I 12 tour 2026 come sono configurati nel validatore | Parametri numerici |

**Quello che manca e che servirebbe:** i regolamenti individuali degli **altri undici tour** (ho
solo Dangerous Airports 2026), i **testi dei template di validazione** (nelle pagine ci sono solo
gli id — vengono caricati via AJAX), e dossier di **altri piloti** per capire quanto i due
campioni siano rappresentativi.

### Lo storico in numeri

**96 record disciplinari** su due piloti, dal 2023 al 2026, scritti da **7 validatori diversi**
(AP 61 · GS 13 · CC 11 · RS 5 · MS 3 · AA 2 · CG 1). Esiti: **51 reject, 28 warning, 7 last
warning, 6 unique warning, 1 no warning**.

> Un dato che vale la pena guardare: **il 53% delle decisioni è un reject**. O i piloti del
> campione sono particolarmente sfortunati, o — più probabile — si scrive nel dossier
> soprattutto quando si respinge, e i warning "leggeri" non sempre ci finiscono. È un motivo in
> più per rendere la registrazione automatica invece che discrezionale: oggi non sappiamo cosa
> non è stato scritto.

---

## 1. Regolamento generale — mappatura su parametri e check

Fonte: pannello *Tour rules → General Tour Rules*, versione integrale IT/EN letta dalla pagina
di validazione.

### 1.1 Regole verificabili automaticamente

| Regola | Testo (sintesi) | Parametro / check proposto | Liv. |
|---|---|---|:--:|
| **GR4** | Le tratte devono essere volate **in ordine** | `leg_order: sequential` — **default divisionale** | A |
| **GR5** | Minimo **3 minuti** fermi al parcheggio prima del push e dopo l'arrivo | `min_parking_time_pre_minutes: 3`, `..._post_minutes: 3` → check 5 | A |
| **GR6** | Disconnessione **prima e dopo ogni tratta**: due leg consecutive senza disconnessione non si accettano | **check nuovo** (§4.2): due leg del tour che condividono la stessa sessione tracker = violazione | A |
| **GR7** | Disconnessione involontaria max **15 minuti**, da riportare nei Remarks con orari UTC | `max_single_disconnect_minutes: 15` → check 2 | A |
| **GR9** | FPL corretto **al decollo**: ICAO dep/arr, regole di volo, dati aeromobile. Modifiche dopo il decollo non contano | Si valuta il **FPL al momento del decollo**, non l'ultimo depositato → il validatore lo fa già ("FPL on takeoff") | A |
| **GR10** | Rotta valida: **niente DCT / DCT GPS / VFR DCT** come campo rotta salvo FRA; livelli semicircolari; rotta adeguata alle performance | Tre cose distinte: sintassi campo 15 (A) · livelli semicircolari → check 8 (A) · performance (giudizio umano) | A |
| **GR11** | Ogni FPL (IFR/Y/Z) validato su **Eurocontrol NOP**, esito "No Errors" | check 6 | C |
| **GR12** | Almeno un **alternato reale**; `ZZZZ` non accettato; campo vuoto non accettato | check 4 | A |
| **GR13** | **Aeromobile adatto**, categorie specificate per tour | check WTC contro le categorie ammesse → check 13 | A |
| **GR14** | Max **250 KIAS sotto FL100**, salvo autorizzazione ATC | check 9 + **campo dedicato nel modulo** (spunta + posizioni ATC), non parsing del remark — vedi §4.4 | A |
| **GR16** | Contattare l'ATC quando online nel suo spazio aereo | check 12 — **con un limite importante**, vedi §5.1 | A |
| **RR1** | Report entro **7 giorni** dal volo | `report_deadline_days: 7` | A |
| **RR2** | Orari in **UTC**, riferiti a decollo/atterraggio **effettivi**, non a connessione/disconnessione | check 1: dichiarato vs tracker | A |
| **RR3** | Callsign e data **esatti** | check 3 + confronto data | A |
| **RR5** | Per IFR/Y/Z **obbligatorio** riportare SID, STAR e Approach usati | **check nuovo** (§4.1): il commento deve contenere le procedure. È il motivo `NoProc`, 6 occorrenze nel campione | A |

### 1.2 Regole non verificabili — e va detto

| Regola | Perché sfugge |
|---|---|
| **GR2** Volo interamente online | Parzialmente coperto: la sessione tracker esiste e i buchi sono disconnessioni. Un volo iniziato offline e poi connesso però passa |
| **GR3** Meteo reale | Nessun dato nel tracker lo dimostra. Resta un impegno d'onore |
| **GR8** Carte a bordo | Non verificabile |
| **GR15** Unicom 122.800 | La frequenza sintonizzata non è nei dati del tracker che usiamo |
| **GR16** *Contatto* con l'ATC | Vedi §5.1: sappiamo se è **entrato** nel settore, non se ha **parlato** |
| **RR4** Remarks non superflui | Giudizio umano |

**GR1 (real time 1x) è il caso interessante**: sembra non verificabile, e invece lo è. Vedi §4.3.

---

## 2. Regole individuali — Dangerous Airports Tour 2026

L'unico regolamento individuale presente nelle pagine salvate. Serve da modello per gli altri.

| Regola | Testo | Parametro proposto | Liv. |
|---|---|---|:--:|
| **IR2** | Tutto il tour in **IFR** | `required_flight_rules: ["I"]` → confronto col campo 8 del FPL | A |
| **IR3** | Solo categorie **Light o Medium**. Vietati Heavy, Super, supersonici, militari | `allowed_wtc: ["L","M"]` — HQ lo verifica già: *«Aircraft WTC (M) was good (L,M)»* | A |
| **IR5** | Quota massima **FL660** | `max_altitude_ft: 66000` — HQ lo verifica già: *«Max-Altitude was ok (66000 ft)»*. **Assente dal validatore** | A |
| **IR6** | Massimo **3 tratte al giorno** (giorno UTC) | `daily_limits.per_tour.max_legs_per_day: 3`, `day_boundary: utc` → check 18 | A |
| **IR7** | Nessun callsign obbligatorio | `valid_callsigns: []` | — |
| **IR8** | Chiusura **31 dicembre 2026** | `valid_to` | — |
| **IR1 / IR4** | Spirito del tour · la pianificazione resta responsabilità del pilota | Testo descrittivo, nessun parametro | — |

> **IR4 conferma la scelta fatta in architettura**: «nonostante sia presente il link al tool
> *Simbrief* per ogni tratta, sarà compito del pilota verificare la correttezza della rotta».
> Il link SimBrief per leg **esiste già oggi** e la responsabilità è già del pilota: quanto
> previsto in `ARCHITETTURA.md` §7.2.1 non è una novità, è la formalizzazione di una pratica
> in essere.


---

## 3. Tassonomia dei reason code, con le frequenze reali

Classificazione dei 96 record. La colonna **REJ/WARN** mostra come i validatori hanno
effettivamente graduato ciascun motivo — che è il dato più utile per decidere le severità di
default.

| # | Reason code proposto | Occ. | REJ | WARN | Fonte nel dossier |
|---|---|---:|---:|---:|---|
| 1 | `IFPS_INVALID` | **28** | 20 | 8 | `29/04 IFPS, Reject (IFR) - AP` · `03/05 IFPS, unique Warning (IFR) - AP` |
| 2 | `SEMICIRCULAR_LEVELS` | **17** | 9 | 8 | `22/05 Semicircular levels + IFPS, Reject (ITY) - AP` · `13/07 Semicircular levels, Warning (Skills) - AP` |
| 3 | `SID_WRONG` / `STAR_WRONG` | 12 | 2 | 10 | `20/06 STAR in Germany, Warning (Cargo) - AP` · `21/06 SID designator, Warning (Cargo) - RS` · `31/01 SID by ATC, Warning (IFR) - CC` |
| 4 | `FPL_MALFORMED` | 8 | 5 | 3 | `06/05 FPL pietoso + IFPS, Reject (IFR) - RS` · `24/02 FPL indecente + wrong runway, Reject (VFR) - GS` · `16/04 3x bad FPL (Wrong text in field 18), Warning (ULM) - AP` |
| 5 | `SPEED_250_EXCEEDED` | 7 | 1 | 6 | `05/05 Max250kts, Warning (IFR) - AP` · `17/06 Max250kts, Reject (Cargo) - AP` (dopo *last Warning* il 14/06) |
| 6 | `APPROACH_FLOWN_WRONG` | 7 | 6 | 1 | `26/06 Samos Approach volato male, Reject (Skills) - AP` · `14/07 Circling a Innsbruck inventato male + Semicircular levels, Reject` |
| 7 | `PROC_NOT_DECLARED` | 6 | 2 | 3 | `26/05 NoProc + Wrong ACFT, Reject (Dang) - CC` · `03/01 NoProc, No Warning (IFR) - GS` |
| 8 | `PARKING_TIME` (3 min) | 5 | 2 | 2 | `16/05 3 min, Warning (IFR) - AP` · `29/03 IFPS + 3Min, Reject (Dang) - CC` |
| 9 | `NO_LANDING` / `NO_TOUCH_AND_GO` | 5 | 4 | 0 | `26/05 not landing (ITY) reject - AA` · `04/03 No T/G, Reject (VFR) - GS` |
| 10 | `ALTERNATE_WRONG` / `_MISSING` | 5 | 3 | 2 | `04/04 Wrong ALTN, Warning (VFR) - AP` · `08/04 Bad planning, wrong ALTN, Reject (VFR) - AP` |
| 11 | `WRONG_AIRCRAFT` | 4 | 2 | 1 | `20/01 Wrong Aircraft (A380) (IFR) - GS` · `13/06 Wrong Aircraft, unique Warning (Cargo) - AP` |
| 12 | `AIRSPACE_INFRINGEMENT` | 3 | 3 | 0 | `03/04 TMA "A" infringed, Reject (VFR) - AP` · `20/04 Controlled Airspace infringed, Reject (ULM) - AP` |
| 13 | `VFR_MANDATORY_ROUTE` | 3 | 1 | 2 | `13/03 2xMandatory Routes, Warning (VFR) - GS` · `11/04 Mandatory VFR corridor altitudes not respected, Warning (VFR) - AP` |
| 14 | `WRONG_AIRPORT` | 3 | 3 | 0 | `10/04 Wrong Dep AD, Reject (VFR) - AP` · `04/04 Wrong Dest, Reject (VFR) - GS` |
| 15 | `ROUTE_COPY_PASTE` / `POOR_ROUTING` | 2 | 2 | 0 | `23/04 2x Route copy/paste from previous Leg12 flown, Reject (ULM) - AP` · `15/04 Poor routing (zig-zag), Reject (VintageProp) - AP` |
| 16 | `EQUIPMENT_PBN` | 2 | 0 | 2 | `18/08 2x Incomplete PBN + Wrong Altn, Warning (IFRprop) - AP` · `Mancanza REG/` (template) |
| 17 | `DUPLICATE_REPORT` | 1 | 1 | 0 | `04/04 VOLI RIPORTATI PER ERRORE, NON RIESCE A CANCELLARE. REJECT DOPPIO (VFR) - RS` |
| 18 | `TAXI_SPEED` | 1 | 1 | 0 | `18/08 rullaggio da formula1, Reject (IFRprop) - AP` |
| 19 | `WRONG_RUNWAY` | 1 | 1 | 0 | `24/02 FPL indecente + wrong runway, Reject (VFR) - GS` |
| 20 | `DISCONNECTION` | 1 | 0 | 0 | `26/05 3 Minute rule not ok (disconnection) (ITY) - AA` |

Dai template di validazione emergono altri due motivi che nel campione non compaiono ma che
esistono nella pratica: **`EVENT_TITLE_MISSING`** («EVENTI - Assenza Titolo evento nel pirep») e
i due dell'Online Day, **`OD_OUT_OF_WINDOW`** e **`OD_MIN_FLIGHT_TIME`**. Più due specifici:
`LCY Steep Approach` e `SID/STAR Germany`, che sono casi ricorrenti abbastanza da meritarsi un
template — quindi probabilmente meritano un reason code.

### 3.1 Severità di default suggerite dai dati

I numeri dicono una cosa netta: **la severità non è una proprietà del motivo, è una proprietà
della recidiva.** Lo stesso `Max250kts` è *Warning* il 05/05, *last Warning* il 14/06 e *Reject*
il 17/06 — stesso pilota, stesso errore, tre esiti. Vale per IFPS (20 reject ma anche 8 warning)
e per i livelli semicircolari (9 e 8).

Proposta, coerente con «le soglie suggeriscono, non decidono» di `ARCHITETTURA.md` §3.6:

| Classe | Reason code | Severità di partenza |
|---|---|---|
| **Sempre reject** — compromettono la validità del volo | `WRONG_AIRPORT`, `NO_LANDING`, `DUPLICATE_REPORT`, `AIRSPACE_INFRINGEMENT`, `WRONG_AIRCRAFT` | `fail` |
| **Scalabili con la recidiva** — il grosso | `IFPS_INVALID`, `SEMICIRCULAR_LEVELS`, `SID_WRONG`, `STAR_WRONG`, `SPEED_250_EXCEEDED`, `PARKING_TIME`, `ALTERNATE_*`, `PROC_NOT_DECLARED`, `EQUIPMENT_PBN` | `warning`, con conteggio e soglia |
| **Da valutare sempre a mano** | `APPROACH_FLOWN_WRONG`, `POOR_ROUTING`, `FPL_MALFORMED` | `warning` + revisione obbligatoria: sono giudizi, non misure |

La terza classe merita attenzione. Voci come *«Missed Approach volato a cazzo»*, *«Circling a
Innsbruck inventato male»*, *«FPL indecente»* non sono misurazioni: sono valutazioni di
qualità del volo che nessun check produrrà mai da solo. Il sistema può portare il validatore
davanti al profilo verticale e alla traccia; il giudizio resta suo. È esattamente il caso in cui
serve la **nota libera** accanto al reason code (§3.1 di `ARCHITETTURA.md`).


---

## 4. Check nuovi che i dati suggeriscono

**Tre controlli nuovi** che il regolamento richiede e i dati mostrano necessari — tutti di
**livello A** — più **un campo del modulo** che sostituisce un parsing (§4.4).

### 4.1 `CHK_19_PIREP_FORM` — RR5 si risolve nel modulo, non in un check

**RR5** rende obbligatorio dichiarare SID, STAR e Approach per IFR/Y/Z, e nel campione il motivo
`NoProc` compare 6 volte in tre mesi. La risposta però **non è un check che cerca le procedure nel
commento**: è il modulo strutturato (ARCH §7.2.3), con campi dedicati che non si inviano finché
non sono compilati. Così `PROC_NOT_DECLARED` non è più producibile — sopravvive solo come codice
dei record importati dal sistema precedente.

Al numero 19 resta una verifica **di forma**, cosa diversa e comunque utile: designatori SID/STAR
plausibili, pista esistente sull'aeroporto dichiarato, righe di disconnessione coerenti con la
finestra del volo. Scatta **al momento dell'invio**, non in validazione.

### 4.2 `CHK_20_SESSION_PER_LEG` — una sessione per tratta

**GR6** dice che bisogna disconnettersi prima e dopo ogni tratta, e che *«non sono accettate
tratte volate consecutivamente senza aver effettuato una disconnessione e riconnessione»*.
Verifica diretta: se due PIREP dello stesso pilota puntano alla **stessa sessione tracker**, la
regola è violata. Il vincolo di unicità `UNIQUE(division_id, ivao_session_id)` previsto in
architettura lo rende quasi gratuito.

### 4.3 `CHK_21_SIM_RATE` — il time compression si vede

**GR1** impone il tempo reale. Sembra non verificabile, e invece lascia una traccia inequivocabile:
se si confronta la **groundspeed calcolata dalle posizioni** (Δdistanza ÷ Δtempo reale fra due
campioni del tracker) con la **groundspeed riportata dal simulatore**, in tempo reale i due
valori coincidono; a 2x sim rate l'aereo copre il doppio della distanza per minuto reale e il
rapporto salta a ~2.

```
rapporto = GS_posizionale / GS_riportata
  ≈ 1.0   → tempo reale
  ≈ 2.0   → sim rate 2x
  ≈ 4.0   → sim rate 4x
```

Con una tolleranza generosa (il rapporto oscilla per vento, campionamento irregolare e pause) e
richiedendo che l'anomalia persista su più campioni consecutivi, il falso positivo è
improbabile. Nel campione non compare nessun caso di sim rate — il che può voler dire che non
succede, oppure che oggi non se ne accorge nessuno.

### 4.4 L'esenzione «alta velocità» non è un check: è un campo

**GR14** prevede un'eccezione ai 250 kt se autorizzata dall'ATC, con un formato di remark
standardizzato: `High speed approved by LIXX_APP`. La prima idea era leggerlo con una regex.

**È la soluzione sbagliata al problema giusto.** Quel formato esiste perché il pilota non ha un
posto migliore dove mettere l'informazione — e la risposta non è una regex migliore, è dargli il
campo: una spunta *«alta velocità autorizzata»* più l'elenco delle posizioni ATC che l'hanno
concessa. Da lì nasce il modulo PIREP strutturato descritto in `ARCHITETTURA.md` §7.2.3, che
generalizza la stessa idea a SID, STAR, IAP, ATC contattati e disconnessioni.

Due precisazioni sul perimetro, perché un'esenzione vaga è peggio di nessuna esenzione:

- l'autorizzazione copre **il limite dei 250 kt sotto FL100 e i vincoli di velocità pubblicati
  sulle procedure**, e nient'altro. Non giustifica una rotta sbagliata né un livello
  semicircolare errato;
- è **verificabile**: la posizione ATC dichiarata dev'essere davvero risultata online nella
  finestra del volo, altrimenti l'esenzione non si applica.

Vedi `ARCHITETTURA.md` §7.2.4 per la forma che assume nel ruleset.

---

## 5. Discrepanze trovate — da sanare

**Premessa importante: dal sistema HQ ce ne andiamo.** I valori che seguono non ci vincolano —
sul nostro sito le regole le scriviamo noi. Restano però il termine di paragone più utile che
abbiamo, per due motivi: sono ciò che i piloti hanno **sperimentato per anni**, quindi ogni
scostamento va spiegato; e mostrano dove il validatore e HQ oggi **divergono senza che nessuno
l'abbia deciso**.

C'è anche un guadagno: alcuni di questi valori sono **approssimazioni imposte
dall'implementazione di HQ**, non scelte di regolamento. Andandocene siamo liberi di fare la
cosa giusta invece di ereditare il compromesso — il caso della regola dei 3 minuti, sotto, è
esattamente questo.

Confrontando i valori che HQ usa oggi (leggibili nell'esito automatico stampato in pagina) con
quelli configurati nel validatore, **cinque non coincidono** — più una sesta di natura diversa,
in fondo alla sezione.

Gli esiti automatici HQ, testualmente:

```
- Aircraft WTC (M) was good (L,M)
- Flight found in tracker
- TOF / LDG time (+/- 15 minutes) reported time
- Maximum Speed IAS defined below FL100 (265 kts) ok
- Speed was ok (300 below 6.000 ft)
- Max-Altitude was ok (66000 ft)
- Alternate airport filed
- Route seems to be ok
- 3 Minute rule ok (First and last 3 tracks = 0 kts)
- Flightrules correct : I - flightplan
```

| # | Parametro | HQ oggi | Validatore | Nota |
|---|---|---|---|---|
| 1 | Tolleranza orari TOF/LDG | **± 15 min** | `timing_tolerance_minutes: 30` | Il validatore è **il doppio più permissivo**. Quale vale? |
| 2 | Velocità sotto FL100 | soglia a **265 kt** (= 250 + 15) | `speed_250_tolerance_kt: 10` (= 260) | Cinque nodi di differenza: piccola, ma decide dei casi |
| 3 | Seconda soglia di velocità | **300 kt sotto 6.000 ft** | *assente* | HQ ha una regola che il validatore non conosce affatto |
| 4 | Regola dei 3 minuti | «prime e ultime **3 tracce a 0 kt**» | 3 minuti con GS < 1.0 kt | Il regolamento (GR5) dice **tre minuti**. «Tre tracce» è un'approssimazione dell'implementazione HQ e, a seconda della frequenza di campionamento, può valere molto meno. Qui non c'è da scegliere: si misurano i minuti, come la regola prescrive |
| 5 | Quota massima | **66.000 ft** (IR5) | *assente* | Da aggiungere come parametro di tour |

**Una sesta discrepanza, di natura diversa e più delicata.** **GR7 fissa a 15 minuti** il
massimo di disconnessione. Ma nei JSON del validatore:

```
Cargo Tour 2026      →  disconnect_tolerance_minutes: 20
Ryanair Summer 2026  →  disconnect_tolerance_minutes: 25
tutti gli altri (10) →  15
```

Due tour sono **più permissivi del regolamento generale**. Delle due l'una: o è una regola
individuale voluta — e allora va scritta nel regolamento individuale di quei tour, dove oggi non
c'è — oppure è una deriva della configurazione che nessuno ha più rivisto. È il tipo di cosa che
un ruleset unico e versionato rende impossibile da lasciare in sospeso.


### 5.1 Un limite da non nascondere: GR16 non è verificabile come sembra

**GR16** chiede di *contattare* l'ATC quando è online nel proprio spazio aereo. Il check 12
verifica una cosa **diversa**: che il volo sia **entrato** in un settore che risultava aperto.
Sono due affermazioni distinte, e confonderle produrrebbe accuse sbagliate.

Il check 12 va quindi presentato per quello che è — *«ha attraversato i settori X, Y, Z, che
erano online»* — come **contesto per il validatore**, non come violazione. Il contatto radio non
lascia traccia nei dati che abbiamo.

---

## 6. Il ruleset proposto

Traduzione di tutto quanto sopra nella struttura prevista da `ARCHITETTURA.md` §5.2. Sono
**due** oggetti: il ruleset di divisione, e la specializzazione del singolo tour.

### 6.1 Ruleset di divisione — l'unico posto dove si scrivono i numeri

```jsonc
{
  "name": "IVAO Italy — Regolamento generale",
  "version": 1,
  "source": "GR1-GR17 / RR1-RR5, pannello Tour rules",

  "tolerances": {
    // GR5 — tempi minimi al parcheggio
    "min_parking_time_pre_minutes": 3,
    "min_parking_time_post_minutes": 3,
    "parking_gs_threshold_kt": 1.0,

    // GR7 — disconnessioni
    "max_single_disconnect_minutes": 15,       // D6 — vale per tutti, il tour può alzarlo
    "max_total_disconnect_minutes": 25,        // D7 — nuovo: somma delle disconnessioni

    // RR2 — orari dichiarati vs tracker
    "timing_tolerance_minutes": 15,            // D1 — default, sovrascrivibile dal tour

    // GR14 — velocità
    "speed_250_tolerance_kt": 15,              // D2 — default (265 kt), sovrascrivibile
    // D3 — la regola HQ «300 kt sotto 6.000 ft» NON si adotta: è un rattoppo
    // all'implementazione di HQ, non una regola. Sotto FL100 vale il limite dei 250.

    // IR5 — quota massima, D5
    "max_altitude_ft": 66000,                  // default, sovrascrivibile dal tour

    // GR10 — aderenza alla rotta (livello B, invariati)
    "max_deviation_sid_nm": 2.0,
    "max_deviation_route_nm": 5.0,
    "max_deviation_star_nm": 2.0,
    "max_deviation_approach_nm": 1.5,

    "max_descent_rate_fpm": 3000,

    // GR9 / GR12 / GR13
    "equipment_check_enabled": true,
    "mandatory_equipment": ["S", "G", "Y", "R", "D"],
    "require_mode_s_transponder": true,
    "require_rnav5_b": true,
    "alternate_required": true,
    "alternate_reject_zzzz": true
  },

  "structure_defaults": {
    "leg_order": "sequential",                 // GR4
    "leg_chaining": "linked",                  // D13 — default; il tour può slegarle
    "report_deadline_days": 7,                 // RR1
    "report_deadline_mode": "warn",
    "daily_limits": {
      "per_division": { "max_legs_per_day": 10 },   // D8 — nuovo, con avviso preventivo
      "day_boundary": "utc",                        // IR6
      "day_anchor": "takeoff",
      "counts": "flown",
      "on_exceed": "warn"
    },
    "reject_grace_minutes": 720                // D9 — 12 ore, parametro di divisione
  },

  "checks": {
    "CHK_06_EUROCONTROL":  { "enabled": true,  "on_fail": "warning" },   // GR11
    "CHK_08_FLIGHT_LEVELS":{ "enabled": true,  "on_fail": "warning" },   // GR10
    "CHK_09_SPEED_250":    { "enabled": true,  "on_fail": "warning" },   // GR14
    "CHK_12_ATC_COVERAGE": { "enabled": true,  "on_fail": "info" },      // §5.1
    "CHK_19_PIREP_FORM":      { "enabled": true, "on_fail": "warning" },  // RR5, via modulo
    "CHK_20_SESSION_PER_LEG": { "enabled": true, "on_fail": "fail" },     // GR6
    "CHK_21_SIM_RATE":        { "enabled": true, "on_fail": "info" },     // GR1 — parte in info
    "CHK_22_MANOEUVRES":      { "enabled": true, "on_fail": "warning" },  // manovre di leg
    "CHK_23_ROUTE_HINTS":     { "enabled": true, "on_fail": "warning" },  // GR10, indizi
    "CHK_24_AIRCRAFT":        { "enabled": true, "on_fail": "fail" }      // GR13 / IR3
  },

  "exemptions": {
    // D15 — l'autorizzazione ATC copre velocità, quota e rotta (non solo la
    // velocità come proposto in §4.4). Resta condizionata: la posizione ATC
    // dichiarata deve risultare davvero online nella finestra del volo.
    "atc_clearance": {                                                    // GR14 e affini
      "field": "atc_clearance_by",
      "requires_atc_online": true,
      "downgrades": [
        "CHK_09_SPEED_250", "CHK_10_PROCEDURE.speed_constraints",
        "CHK_08_FLIGHT_LEVELS", "CHK_23_ROUTE_HINTS"
      ],
      "to_severity": "info"
    }
  }
}
```

### 6.2 Specializzazione — Dangerous Airports Tour 2026

Tutto quello che serve per **questo** tour, dato il ruleset sopra:

```jsonc
{
  "tour": "dangerous_airports_2026",
  "inherits": "IVAO Italy — Regolamento generale v1",

  "period": { "valid_from": "2026-01-01", "valid_to": "2026-12-31" },   // IR8
  "valid_callsigns": [],                                                // IR7

  "constraints": {
    "required_flight_rules": ["I"],       // IR2
    "allowed_wtc": ["L", "M"],            // IR3
    "deny_military": true,                // IR3
    "max_altitude_ft": 66000              // IR5
  },

  "daily_limits": { "per_tour": { "max_legs_per_day": 3 } },   // IR6

  // niente `comment_field_for_procedures`: con il modulo strutturato (ARCH §7.2.3)
  // le procedure hanno campi propri
}
```

**Quindici righe.** Confrontate con i 12 file JSON attuali, che ripetono undici parametri identici
ciascuno: è la differenza fra scrivere le regole e ricopiarle.

Applicando lo stesso schema agli altri tour, dai dati che ho le specializzazioni note sono
soltanto:

```
Cargo Tour 2026        →  max_single_disconnect_minutes: 20     ⚠ confligge con GR7
Ryanair Summer 2026    →  max_single_disconnect_minutes: 25     ⚠ confligge con GR7
Airline NEOS           →  valid_callsigns: ["NOS*", "LAV*"]
Airline Volotea        →  valid_callsigns: ["VOE*"]
Long Haul ITA          →  valid_callsigns: ["ITY*"]
Lufthansa Group        →  valid_callsigns: ["ITY*","DLH*","EWG*","AUA*","SWR*","EJU*"]
Vintage Jet Itavia     →  valid_callsigns: ["IHS*"]
VFR Tour 2026          →  profilo VFR — vedi §7.2
```

---

## 7. Nodi da sciogliere

### 7.1 Le cinque discrepanze numeriche — chiuse

Sono state decise il 27/08/2026: i valori sono nel ruleset di §6.1 e le motivazioni in §8.
In sintesi: ci si allinea a HQ dove HQ è più stretto (orari ±15, velocità 265 kt, quota
66.000 ft), la regola dei 3 minuti si misura in **minuti** perché è ciò che GR5 prescrive, e la
regola dei «300 kt sotto 6.000 ft» **non** si adotta.

Il criterio che le attraversa tutte: **i numeri non si incidono nel codice, si configurano**,
con un default di divisione che il tour può sovrascrivere.

### 7.2 Il VFR Tour eredita regole che non lo riguardano — deciso: profilo dedicato

Nei JSON attuali il `vfr_tour_2026` ha `alternate_required: true` e le tolleranze
SID/STAR/approccio — parametri che per un tour interamente VFR non significano nulla. Con la
mappa `checks` diventa il primo caso d'uso reale: spegnere i check IFR, accendere i 14-16, e
sostituire le tolleranze di procedura con quelle di rotta VFR.

Dallo storico il tour VFR ha una sua fisionomia di violazioni tutta diversa — `Mandatory
Routes`, `VFR corridor altitudes`, `TMA infringed`, `No T/G`, `Wrong Dep AD` — che conferma che
merita un profilo suo.

### 7.3 «No T/G»: una regola che non ho trovato scritta — deciso: manovra di leg

Cinque record citano `No T/G` (`No Touch and Go`) come motivo di reject, tutti su tour VFR:

```
30/03 3min + bad planning, no T/GO, reject (VFR) -MS
04/03 No T/G, Reject (VFR) - GS
29/03 2xNo T/G, Reject (VFR) - GS
04/04 No T/G, Reject (VFR) - GS
```

Ma **nel regolamento generale non c'è nessuna regola sui touch-and-go**, e nemmeno nelle regole
individuali del Dangerous Airports: o sta nel regolamento del VFR Tour che non ho potuto
leggere, o è prassi consolidata mai messa per iscritto.

**Risolto in architettura**: il touch-and-go rientra nelle *manovre obbligatorie di leg*
(`ARCHITETTURA.md` §7.1.4), insieme a riattaccate, circuiti, pista di atterraggio e atterraggio
completo. Da regola non scritta diventa un requisito **pubblicato sulla leg**, che il pilota
legge nel briefing, conferma nel modulo di invio e che il sistema verifica dalla traccia.

Con una avvertenza che vale la pena riportare anche qui: di «ILS 15L con riattaccata» il sistema
verifica **la pista, la riattaccata e l'atterraggio**, ma *non* il tipo di avvicinamento — un ILS
e un RNAV sulla stessa pista producono tracce quasi indistinguibili. Quella parte resta una
dichiarazione del pilota, e va detto al pilota che è così.

Nel contesto della politica «nessuna deroga» (§11.4 dell'architettura), avere ogni motivo di
reject agganciato a un requisito pubblicato non è un dettaglio formale: è la precondizione
perché quella politica sia difendibile.

### 7.4 Le tre iniziali del validatore

Nel campione compaiono sette validatori diversi (AP, GS, CC, RS, MS, AA, CG) e **AP da solo ha
firmato 61 decisioni su 96**. Due considerazioni:

- I dati sono sufficienti per generare, nel nuovo sistema, **statistiche per validatore**
  (§10.2 dell'architettura): non per classificare le persone, ma per accorgersi se due
  validatori applicano la stessa regola in modo sistematicamente diverso. Con sette persone e
  una severità che dipende dalla recidiva, la coerenza è un problema reale.
- Nel nuovo sistema le iniziali spariscono: ogni decisione porta il VID di chi l'ha presa.

### 7.5 Cosa serve per completare questo documento

1. **I regolamenti individuali degli altri 11 tour** — ne ho letto uno solo.
2. **I testi dei 12 template di validazione**: sono la formulazione già collaudata dei messaggi
   al pilota, e diventerebbero i testi IT/EN dei reason code senza doverli riscrivere. Nelle
   pagine salvate ci sono solo gli id (`132`, `277`, `475`, `297`, `290`, `396`, `472`, `270`,
   `30`, `367`, `124`, `280`); i testi arrivano via AJAX. Basta aprirne uno per volta e
   salvarli, o esportarli dalla pagina *Add/edit validation comments*.
3. **Il regolamento dell'Online Day**, che dai template esiste (`OD - Fuori Fascia Oraria`,
   `OD - Ora minima di volo`) ma non compare in nessuna delle pagine salvate.
4. **Un paio di dossier di altri piloti**, per capire quanto i due campioni siano
   rappresentativi. Il 53% di reject è alto e va capito se è la norma o l'eccezione.

---

## 8. Le decisioni, e perché — chiuse il 27/08/2026

| # | Decisione | Esito |
|---|---|---|
| 1 | Tolleranza orari TOF/LDG | **configurabile**, default **±15 min** |
| 2 | Tolleranza velocità sotto FL100 | **configurabile**, default **+15 kt → 265** |
| 3 | Regola «300 kt sotto 6.000 ft» | **non si adotta** |
| 4 | Regola dei 3 minuti | **minuti**, come dice GR5 |
| 5 | Quota massima | parametro di tour, default **66.000 ft** |
| 6 | Disconnessione singola | default **15 min**, il tour può alzarla dichiarandolo |
| 7 | Disconnessione cumulata | configurabile, default **25 min** |
| 8 | Tetto giornaliero di divisione | configurabile, default **10 leg**, con avviso |
| 9 | `reject_grace_minutes` | parametro di divisione, default **12 ore** |
| 10 | Severità per classe di motivo | **confermate le tre classi** di §3.1 |
| 11 | Manovre obbligatorie di leg | solo dove il tour le dichiara, **mai reject automatico** |
| 12 | Profilo del VFR Tour | **profilo VFR dedicato** |
| 13 | `leg_chaining` | **`linked`** di default, il tour può slegarle |
| 14 | Campi del modulo PIREP | selezionabili per tour, **di default tutti obbligatori** |
| 15 | Perimetro dell'esenzione ATC | **velocità, quota e rotta**, con ATC verificato |
| 16 | Versione del ruleset di un tour pubblicato | **fissata alla pubblicazione** |

### Le motivazioni che vale la pena ricordare

**D1, D2 — configurabili, non incisi.** La domanda era «15 o 30 minuti». La risposta è che il
numero è un parametro, con un default allineato a HQ perché è quello che i piloti hanno
sperimentato per anni. Attenzione a una conseguenza: se un tour sovrascrive una tolleranza,
quel valore **dev'essere scritto nel regolamento pubblicato del tour**. Un parametro più
permissivo che vive solo nella configurazione è esattamente la situazione che abbiamo trovato
sul Cargo e sul Ryanair (D6), ed è indistinguibile da una deroga.

**D3 — la regola dei 300 kt non è una regola.** Esiste perché il controllo di HQ sotto FL100
non funziona bene, ed è un rattoppo, non un requisito di volo. Sotto 6.000 ft vale già il
limite dei 250 kt con la sua tolleranza. Portarsela dietro significherebbe ereditare il difetto
di un'altra implementazione.

**D4 — non era una scelta.** GR5 dice tre minuti. «Prime e ultime tre tracce a 0 kt» è
un'approssimazione dell'implementazione di HQ e, a 10 secondi di campionamento (misurati su
14.913 punti di traccia reali), **copre trenta secondi dei centottanta scritti nella regola**.

**D6 — il vantaggio si pubblica o non esiste.** Cargo a 20 minuti e Ryanair a 25 restano
possibili, ma come regola individuale scritta nel regolamento di quei tour. Oggi sono un
vantaggio che vive dentro un file JSON, e nessuno dei piloti che ne beneficia lo sa.

**D11 — il limite tecnico si dichiara, non si nasconde.** A 10 secondi di campionamento un
touch-and-go lascia uno o due punti: il controllo segnala al validatore che la manovra non si
vede nella traccia, ma la decisione resta umana. Un reject automatico su un dato così fragile
produrrebbe torti, e i torti si pagano cari sulla fiducia nello strumento.

### Due conseguenze da tenere d'occhio

**D15 è la decisione più larga del ruleset.** L'esenzione «autorizzato dall'ATC» ora declassa
anche livelli di crociera e aderenza alla rotta, non solo la velocità. È difendibile — una
clearance può davvero riguardare un livello o una deviazione — ma è anche l'oggetto più potente
del regolamento, e l'unica cosa che gli impedisce di diventare una casella da spuntare è il
vincolo che **la posizione ATC dichiarata sia risultata online nella finestra del volo**: quel
vincolo non va tolto. Se nella prossima stagione i reject per livelli semicircolari e routing
calassero in modo sospetto, è il primo posto dove guardare.

**D14 rende obbligatorio, di default, anche «ATC contattati»** — che è l'unico campo del modulo
che il sistema **non può verificare** (§5.1: il check 12 vede se il volo è entrato in un settore
aperto, non se qualcuno ha parlato alla radio). Chiederlo come obbligatorio è legittimo se resta
chiaro che è una **dichiarazione del pilota**, non un dato misurato, e che nessun controllo
automatico la contraddirà mai. Va etichettato così nell'interfaccia, altrimenti sembra una prova
che non è.

### D16 — cosa cambia il ruleset fissato

Un tour, al momento della pubblicazione, **congela la versione del regolamento**. Cambiare una
soglia nel ruleset di divisione non tocca i tour già pubblicati: per applicarla serve un atto
esplicito su quel tour. È ciò che rende vera la frase «le regole si cambiano in avanti», ed è la
risposta che serve quando un pilota chiede *con quali regole mi avete valutato*.

Prezzo da mettere in conto: **una correzione al regolamento non si propaga da sola**. Se una
regola è scritta male, va ripubblicata su ogni tour attivo — e l'interfaccia deve rendere
quell'operazione visibile e facile, altrimenti i dodici tour della stagione divergono lentamente
senza che nessuno se ne accorga.

---

## 9. Cosa manca ancora

> **28/08/2026** — La direzione ha accettato le quindici decisioni della §8 **come
> dataset iniziale** (richiesta §6.4 della proposta): entrano nel sistema come
> configurazione con un default, e la stagione di rodaggio le mette alla prova.
> Il recupero dei dati qui sotto è formalizzato in **ADR-031**: si estraggono
> prima di F1 e si depositano in `data/hq/` come dati versionati, non come prosa.

**I dati sono stati estratti il 28/08/2026** e stanno in `data/hq/`:

| Cosa | Dove | Esito |
|---|---|---|
| Regolamenti individuali | `tour_rules_individuali.md` | **18**, non 11: 14 tour attivi + 4 Special Ops |
| Template di validazione | `validation_comments.md` | **12 attivi** + 1 disattivato, IT/EN |
| Regolamento generale GR/RR | `general_tour_rules.md` | GR1-GR17, RR1-RR5, IT/EN |
| Numero delle leg italiane | `statistiche_tour.md` | **~20.000 validazioni/anno ≈ 1.700 ore** |
| Regolamento dell'Online Day | — | **Non esisteva.** Scritto: [`REGOLAMENTO_OD.md`](./REGOLAMENTO_OD.md) |

Resta da fare sui dati, prima del seed di F1:

1. **Convertire le flotte da prosa a codici ICAO.** Solo NEOS usa già i codici (`B738`, `B38M`);
   gli altri scrivono «Airbus A32x Family», «versioni cargo (F) dei seguenti aeroplani»,
   «prop/turboprop di categoria A». È lavoro di conversione, non di import, ed è l'unica parte
   del seed che non si può automatizzare.
2. **Tradurre in inglese quattro regolamenti** (Newbie solo IT; SO Fighter Jets, SO Helicopters,
   SO IFR Transport solo EN) e i quattro template senza inglese (270, 277, 367, 314).
3. **Decidere che fine fa `FL660`**, scritto come «quota massima» su undici tour su quattordici
   dove nessun aeromobile ci arriva: valore vero per tour, o regola che non si scrive.
4. **Sanare GR4** («le tratte devono essere volate in ordine») contro il fatto che quasi tutti i
   tour 2026 hanno ordine libero: nel nuovo modello l'ordine è una proprietà del tour, quindi il
   generale va riscritto come default, non come obbligo.

E una che i quattro punti sopra non coprono, ma che la risposta del 28/08 ha aperto:
la **§6.6 non è stata accolta** — le statistiche per validatore restano visibili anche ai
tour manager, com'è oggi. La scelta è di continuità e va rispettata; il rilievo che l'aveva
motivata (misurare il lavoro di volontari e mostrarlo cambia il rapporto con lo strumento)
resta però valido, e il posto dove si vedrà è la prima stagione.
