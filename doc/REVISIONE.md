# Revisione critica del design — 27/08/2026

> **Stato**: D1 chiuso dall'autore (vedi [D1](#d1)). **E2 ed E5 verificati sul campo** — esiti in
> [`VERIFICHE.md`](./VERIFICHE.md). **Tutte e sei le verifiche della sezione E sono chiuse**:
> tracker a 10 s mediani (§7.1.4 regge) · schema §6.2 che non si carica su MariaDB · **niente
> Python sull'hosting, quindi D2 è confermato** · 5 min/leg, il progetto ha margine · sim rate
> testato su tracce sintetiche.

> Riesame indipendente di [`ARCHITETTURA.md`](./ARCHITETTURA.md) v1.6 (ora v1.7) e
> [`RULESET_PROPOSTA_IT.md`](./RULESET_PROPOSTA_IT.md) v0.2, condotto da tre revisori distinti
> (coerenza interna · completezza funzionale · modello dati) più una critica alle decisioni di
> fondo. I rilievi sono stati deduplicati e verificati sul testo.
>
> **Come usarlo:** è una lista di lavoro, non un saggio. La colonna *Azione* dice cosa fare;
> la sezione [E](#e--prima-di-scrivere-codice) è ciò che va fatto **prima** di aprire l'IDE.

---

## Sommario esecutivo

Il riesame ha prodotto **quattro categorie** di rilievi, e non sono equivalenti:

| | Cosa | Quanti | Costo di rimando |
|---|---|---:|---|
| **A** | Contraddizioni interne — testo contro testo | 26 | Basso: si correggono in un pomeriggio |
| **B** | Buchi funzionali — comportamenti mai progettati | 32 | Medio-alto: alcuni sono flussi interi da disegnare |
| **C** | Modello dati — errori e mancanze nello schema | 11 bloccanti + 22 | **Alto**: correggerli dopo il go-live significa migrare dati vivi |
| **D** | Decisioni di fondo — scelte da rimettere in discussione | 12 | Variabile, ma alcune valgono settimane di lavoro risparmiate |

**Le cinque cose che contano più di tutte le altre**, in ordine:

1. ~~**Non esiste il permesso.**~~ **Chiuso in revisione** dall'autore: l'autonomia dei tour
   divisionali è la struttura organizzativa di IVAO, verificata, e il sistema gira su una VM
   dell'infrastruttura IVAO — quindi il **titolare del trattamento resta IVAO**. Restano tre
   residui circoscritti, non esistenziali. → [D1](#d1)
2. **«Nessuna duplicazione di logica» è falso, e sta scritto due volte.** Se il livello A è in C#
   e il validatore standalone fa tutti e 16 i check, dieci check hanno due implementazioni in
   due linguaggi. → [D2](#d2)
3. **Lo schema è fermo a due versioni fa.** Il PIREP strutturato (§7.2.3), le manovre di leg
   (§7.1.4) e l'archivio ATC non hanno una sola colonna. Tre capitoli descrivono funzioni che
   non hanno dove essere memorizzate. → [C-B2](#c-bloccanti), [C-B4](#c-bloccanti), [C-B5](#c-bloccanti)
4. **`to_modify`, i ricorsi e l'iscrizione a un tour non esistono.** Tre buchi funzionali su
   flussi centrali: uno dei tre esiti della validazione non ha seguito, un validatore che sbaglia
   non ha modo di correggersi, e il primo gesto del pilota non è modellato. → [B1](#b-bloccanti)–[B3](#b-bloccanti)
5. **Un'assunzione tecnica non verificata regge un intero capitolo.** Se il tracker campiona ogni
   15–60 secondi, touch-and-go, riattaccate e conteggio circuiti non sono rilevabili e §7.1.4 va
   riscritta. Si verifica in una sera. → [E2](#e--prima-di-scrivere-codice)

---

## A — Contraddizioni interne confermate ✅ **corrette**

> **Stato: tutte applicate** in ARCHITETTURA v1.9 e RULESET_PROPOSTA v0.3. La sezione resta come
> registro di ciò che era divergente e perché, non come lista di cose da fare.

Tutte verificate sul testo. Sono per lo più **residui di decisioni ribaltate**: il documento è
passato per sedici revisioni e alcune sezioni non sono state riallineate.

### A.1 — Gravi (producono bug diretti se qualcuno implementa)

| # | Contraddizione | Chi ha ragione | Azione |
|---|---|---|---|
| A1 | **`CHK_22` significa due cose**: `CHK_22_MANOEUVRES` in ARCH App. A, `CHK_22_HIGH_SPEED_APPROVAL` in RULESET §6.1. È la chiave con cui il ruleset accende i check e con cui si indicizzano le finding | App. A | Rinumerare; l'alta velocità **non è un check** (lo dice RULESET §4.4 stesso) |
| A2 | **`PROC_NOT_DECLARED` è dichiarato impossibile e prodotto da due check.** §7.2.3 dice che sparisce; App. A lo assegna a `CHK_10` e `CHK_19`; RULESET §6.1 tiene `CHK_19` acceso | §7.2.3 | O si elimina `CHK_19`, o lo si ridefinisce come *validazione del formato del campo* — che è un'altra cosa |
| A3 | **`comment_field_for_procedures` è dichiarato eliminato e usato due volte** nel ruleset proposto (RULESET §6.2), che poi si vanta di stare in «sedici righe» | §7.2.3 | Toglierlo da RULESET §6.2 |
| A4 | **I conteggi dei check sono fermi alla v0.3**: «10 su 16», «gli altri quindici», «tutti e 16», «i restanti 6» — ma i check sono **22**, e quelli di livello A sono 16-17, non 10. Il claim del profilo 1 (§9.4) è sottostimato di parecchio | App. A | Ricontare ovunque. Riguarda §8.2, §9.4, §12 F3a/F3b, §13.1 |
| A5 | **Il livello A è «dieci» nel testo e undici nella tabella** della stessa §8.2 (il check 15, quote VFR, è marcato A ma non compare nell'elenco di F3a) | Tabella | Decidere se il 15 è A, e allinearlo in entrambi i posti |
| A6 | **Due modelli di award incompatibili**: §5.2 descrive award locali con `tiers` e `criteria`; §7.4.1 e lo schema dicono che gli award vengono dall'API IVAO e qui si collegano soltanto. In più due indirizzi diversi per l'assegnatario (`tours@` vs `it-membership@`) | §7.4.1 | Riscrivere la voce *Award* di §5.2; correggere la `dedupe_key` di §7.4 che cita un `tier` inesistente |
| A7 | **Le ricorrenze conservano «ora UTC»** in §5.2, mentre §6.1 e §7.5.1 dichiarano l'ora locale + fuso *l'unica eccezione* alla regola «tutto in UTC» — cioè §5.2 prescrive il bug che §7.5.1 chiama «la trappola classica» | §6.1/§7.5.1 | Correggere §5.2 |
| A8 | **Lo stato del PIREP in revisione ha due nomi**: `assigned` in §5.2, `in_review` nell'SQL normativo di §7.6. Aggravante: `assigned_to_vid` è già una colonna che significa un'altra cosa | `in_review` | Fissare l'enum in un punto solo |
| A9 | **`validation_job.stage` usa `'core'/'eurocontrol'`**, il contratto usa `"B"/"C"`. E `'core'` corrisponderebbe al livello A, che per progetto **non genera job** | B/C | Correggere §6.2 |
| A10 | **`ROUTE_COPY_PASTE` è livello A nel testo e livello B nell'appendice** — in una divisione senza agent non verrebbe mai emesso, cioè il caso che §8.2.1 esiste per risolvere | §8.2.1 | Serve un check di livello A distinto per gli «indizi di rotta» |
| A11 | **`GR13` (categoria WTC) è mappata su `CHK_13`, che è equipaggiamento/PBN.** E `WRONG_AIRCRAFT` è classificato «motivo umano» in ARCH ma «sempre reject automatico» in RULESET §3.1 | ARCH per `CHK_13` | Manca un check per il tipo/categoria di aeromobile: non esiste in nessuno dei due documenti |

### A.2 — Medie (confondono chi legge, non rompono nulla)

| # | Contraddizione | Azione |
|---|---|---|
| A12 | **`CHK_20_SESSION_PER_LEG` è irraggiungibile**: il vincolo `UNIQUE` impedisce di inserire il secondo PIREP, quindi il check che dovrebbe rilevarlo non può mai scattare | O il vincolo o il check, non entrambi |
| A13 | **La cache IFPS «riduce di molto le sessioni»** in §13.1 — la stessa affermazione che §8.4.1 corregge esplicitamente. E parla di «cache per hash del FPL», la chiave che §8.4.1 dichiara insufficiente | Allineare §13.1 |
| A14 | **§8.2 si intitola «Due livelli di validazione» e ne definisce tre** | Titolo |
| A15 | **«Finestra estesa» è abolita in §7.5.1 e riusata in §7.5.2** per la ricerca dei voli candidati | §7.5.2 |
| A16 | **RULESET §1.1 propone il parsing del remark**, che RULESET §4.4 nello stesso documento dichiara sbagliato | §1.1 |
| A17 | **RULESET §4.1 fonda `CHK_19` sulle regex sul commento**, che §7.2.3 manda in pensione | §4.1 |
| A18 | **Quattro rimandi a «§7.5.4»** puntano al ciclo pluriennale invece che al territorio (§7.5.6). §7.5.6 non è citata da nessuna parte | Correggere 4 rimandi |
| A19 | **Rimandi a «§8.3c»** (la cache è §8.4.1) e a «§8.5» per la modalità standalone (è §8.6/§10.3) | Correggere |
| A20 | **RULESET §6.1 mette nel ruleset campi che ARCH mette nella tabella `tour`** (`leg_order`, `leg_chaining`, `report_deadline_*`, `reject_grace_minutes`): due sorgenti di verità per la stessa impostazione | Decidere dove stanno |
| A21 | **L'elenco reason code di §5.2 non contiene i codici dei check 17-22** e diverge dai nomi usati in RULESET (`APPROACH_WRONG` vs `APPROACH_FLOWN_WRONG`, `VFR_ROUTE` vs `VFR_MANDATORY_ROUTE`). È una chiave primaria: i nomi divergenti spezzano le statistiche | Un solo elenco autoritativo |
| A22 | **§5.1 «Mappa delle entità» è ferma alla 0.5**: mancano Rotation, TourHub, PilotRotationState, ActivityCycle, PointsLedger, EventParticipation, LegRule, AircraftPerformance, AtcSectorShape | Rigenerare dalla §6.2 |
| A23 | **§5.2 dice che la leg si sblocca sull'**accettata**, §3.7 e §7.2.2 sul **riportato** | §3.7 vince |
| A24 | **RULESET §5: «quattro non coincidono»**, tabella di cinque righe, «una quinta discrepanza», §7.1 «le cinque» | Ricontare: cinque + una di natura diversa |
| A25 | **RULESET §4: «quattro controlli, tutti di livello A»**, ma il quarto (§4.4) dichiara di non essere un check | «Tre controlli, più un campo» |
| A26 | **ARCH App. C.1: «cinque tour senza vincolo» di callsign — sono sei** (bizjet, cargo, dangerous, ifr, turboprop, vfr). 6 con pattern + 6 senza = 12 | Correggere |

Più due minori: «una regola sola, **tre usi**» in §7.5.1 contro «**due usi**» in App. A; e
`mandatory_equipment` con due valori diversi (`["S","G","W"]` in §5.2 come esempio,
`["S","G","Y","R","D"]` in RULESET §6.1).

---

## B — Buchi funzionali

### B — Bloccanti

**B1. ~~`to_modify` è uno stato senza uscita.~~ → chiuso il 29/08/2026, [ADR-053](./ADR.md).**
Il rilievo chiedeva che cosa il pilota può modificare, se il PIREP torna in coda da solo o va
reinviato, se conserva la sessione tracker agganciata, se ha una scadenza e chi lo rivede.
Risposte, nell'ordine: i campi dichiarati e il volo rivendicato ma **non la leg**; rientra dalla
cima (`to_modify → submitted`) e torna nella coda **comune**; sì, la sessione resta agganciata
finché il PIREP è vivo; sì, `modify_deadline_days` con default 7 **contati dalla richiesta e non
dal volo**; chiunque, tranne il pilota stesso. E quello che il rilievo temeva davvero — «resta
appeso per sempre» — si chiude da sé: alla scadenza il PIREP diventa `withdrawn`, che non lascia
niente nel fascicolo. Progettato in §7.2.5, **non ancora implementato**.

**B2. Nessun ricorso sui PIREP, e nessun modo di correggere una decisione umana sbagliata.**
Non c'è riapertura, annullamento né rettifica. §3.13 promette che l'audit «è l'unico modo per
gestire i **ricorsi** dei piloti», ma il flusso non esiste: la coda dispute è esplicitamente
*«contestazioni OD ed eventi»*. Con sette validatori, il 53% di reject e una severità che dipende
dalla recidiva, l'errore umano è certezza statistica. Senza rettifica l'unica via è modificare il
database a mano — cioè esattamente ciò che l'audit dovrebbe rendere superfluo.

**B3. L'iscrizione a un tour non esiste come concetto.** Il documento la assume («un pilota
*iscritto* a sei tour») ma non c'è entità, azione né data. Ne discende a catena: non si sa chi
partecipa prima del primo PIREP (quindi non c'è lista destinatari per **nessuna** comunicazione
di tour), non c'è ritiro, non si può sapere quanti piloti ha attirato un tour.

**B4. Nessuna barriera all'autovalidazione.** I validatori sono piloti. Nulla impedisce a un
validatore di prendere in carico e accettare **il proprio** PIREP, a un Tour Manager di forzare
il rilascio del lease sul proprio, a un Award Officer di marcare `granted` una proposta su sé
stesso. La `UPDATE` di §7.6 condiziona su stato e lease, non su `pilot_vid <> @me`. Tutto
l'impianto disciplinare poggia sull'imparzialità, e questa è la falla più facile da usare.

**B5. Comunicazione al pilota: esistono due sole mail in tutto il sistema.** Manca la notifica
per: esito Online Day, esito di una contestazione, award proposto o assegnato **al pilota**,
pubblicazione di un tour, modifica o annullamento di un tour su cui sta volando, scadenza
imminente dei 7 giorni, chiusura del tour con leg pendenti, cambio di regolamento. Manca anche
l'infrastruttura: `outbox_message` non ha il VID destinatario né la lingua, non ci sono
preferenze di notifica né un centro notifiche.
**È bloccante per due decisioni già prese**: §7.2.2 fonda la tolleranza sul reject sull'assunto
che «la notifica è immediata», e §11.4 nega ogni deroga — entrambe reggono solo se il pilota è
informato sistematicamente.

**B6. L'*amendment* dopo la pubblicazione è nominato una volta e mai progettato.** Un tour
pubblicato con un errore e dieci piloti che ci hanno già volato: non esistono tabella di
amendment, versionamento della leg (il ruleset è versionato, la leg no), regola su cosa succede ai
PIREP già accettati, notifica ai partecipanti, né stato «sospeso»/«annullato». `leg.is_active`
compare nello schema senza che nessun testo dica cosa comporti. E `tour_translation.rules_html`
— il regolamento su cui il pilota viene giudicato — **non è versionato affatto**.

**B7. GDPR: due promesse di una riga che contraddicono due principi.** §11.2 promette
«cancellazione su richiesta», §3.13 e §11.3 impongono «nessuna cancellazione fisica». Non è detto
cosa si cancella, come si anonimizza mantenendo coerenti i conteggi, e non esiste endpoint né job.
Peggio: **il diritto di accesso obbliga a consegnare al pilota il suo dossier**, cioè proprio ciò
che §3.2 vieta di mostrargli — note libere comprese, che il sistema conserva senza alcuna regola
di tono o moderazione, mentre §2.2a cita come difetto dell'as-is esattamente i «giudizi
soggettivi, anche coloriti».

### B — Importanti

| # | Buco | Perché conta |
|---|---|---|
| B8 | **Nessun flusso di chiusura di stagione/tour**: PIREP in coda al 31/12, leg volate il 29 e riportabili al 5/1 (il termine di 7 giorni scavalca `ends_on`), piloti a 28/30, chi azzera i warning e con quale effetto sui PIREP ancora da decidere | Succede una volta l'anno, su tutti insieme, ed è il momento in cui si consegnano gli award |
| B9 | **Bootstrap**: al primo deploy `user_role` è vuota, i ruoli vengono dalle cariche IVAO — i cui nomi di campo sono una domanda aperta (§13.2). Se non aggancia, **nessuno è admin** e non c'è percorso alternativo. Mancano anche i flussi per creare il ruleset di livello 0, seminare i reason code, popolare `aircraft_performance` | Rischio di sistema installato e inaccessibile |
| B10 | **Ricerca ed esportazione: regressione rispetto all'as-is.** Nessun endpoint di ricerca; `GET /api/staff/pilots/{vid}` richiede il VID esatto. §2.1 elenca fra le funzioni **esistenti** «Search tour user» e «Lookup PIREP»; §5.2 promette storico «filtrabile ed esportabile»; §10.2 non implementa nulla | Perdere funzioni rispetto al sistema che si sostituisce è il modo più rapido per far fallire l'adozione |
| B11 | **La coda è ancora senza priorità, SLA e assegnazione** — che è precisamente il difetto (e) denunciato in §2.2. §7.6 risolve solo la mutua esclusione. Le 20 leg `Pending` del caso reale non sono causate dalla concorrenza | Il problema citato come motivazione resta irrisolto |
| B12 | **Nessuna concorrenza in authoring**: tour, leg, rotazioni, ruleset non hanno lease né `row_version`. L'editor a griglia è il posto in cui una *lost update* cancella un pomeriggio. Il passo `review` non dice chi revisiona, non impedisce l'autoapprovazione, non ha colonna | Si cura la concorrenza su un'azione di minuti e si ignora su una di settimane |
| B13 | **Quale versione del ruleset si applica a un volo non è stabilito.** `ruleset` ha `version` e `is_current`, **non** `effective_from`. §11.4 enuncia il principio, nessun meccanismo lo implementa | È la regola che rende difendibile l'impianto disciplinare |
| B14 | **L'«archiver» delle sessioni ATC storiche non esiste nel progetto**: nominato quattro volte, non è un componente di §9.2, non è una tabella, non è un endpoint IVAO. Tre funzioni ci poggiano | Vedi anche C-B5: i dati **non si recuperano a posteriori** |
| B15 | **Ciclo di vita dei dati e prestazioni: nessuna stima.** `validation_report` conserva payload **e** geometrie in LONGTEXT; nessuna retention, nessun purge, nessuna archiviazione | Il sistema è pensato per durare anni e non affronta mai la dimensione dei dati |
| B16 | **Se l'integrazione che cambia è quella IVAO, non c'è piano.** OIDC giù = nessuno entra, staff compreso (nessuna password locale). Rate limit del tracker, sessioni oltre i 12 mesi, Open-Meteo, OurAirports, coefficienti WMM scaduti: tutte trattate come acquisite | Sono le dipendenze senza le quali il sistema non funziona **affatto** |
| B17 | **Award: nessuna revoca, nessuna riproposta, e il pilota non lo sa mai.** `UNIQUE(award_link_id, pilot_vid)` impedisce di riproporre dopo un `declined`; manca `revoked`; nessuna riconciliazione con l'assegnazione reale che avviene fuori dal sistema | L'award è il prodotto finale, e il suo stato può divergere dalla realtà in modo permanente |
| B18 | **Nessuno storno nel registro punti**: `points_ledger` accumula e basta, ma la revoca di un esito OD esiste | Le soglie award si calcolano su un totale che non sa tornare indietro |
| B19 | **Le occorrenze OD non si possono spostare, saltare o annullare** (OD il 25 dicembre, edizione speciale, sospensione). `activity_occurrence.status` non è mai enumerato | È l'unico flusso interamente automatico, quindi l'unico dove un'eccezione di calendario non ha un umano che la assorba |
| B20 | **Anagrafica pilota**: dati stantii per chi non entra da un anno (mail di feedback nel vuoto), nessuna semantica per il cambio divisione a metà ciclo, e **nessuna colonna per la lingua** benché §9.6 dica che il feedback segue la lingua del pilota | La colonna mancante è un difetto immediato; il resto sono decisioni di prodotto mai prese |
| B21 | **Il piano rilascia funzioni non raggiungibili**: F1 pubblica i tour, ma i PIREP arrivano in F2 e il portale pilota in F4. E manca qualunque piano di **cutover** dal sistema attuale | La difesa contro «il progetto si arena» è che ogni fase valga da sola: una fase che i piloti non vedono non vale |
| B22 | **Mobile e accessibilità: zero occorrenze in 190 KB.** Il gesto tipico del pilota è compilare il modulo strutturato dopo il volo, spesso da telefono. Blazor Server è un circuito persistente: su rete mobile instabile una decisione lunga si perde. §9.7.2 valuta i limiti di Blazor **solo** sul carico dello staff | Riguarda l'attore più numeroso, e una scelta tecnologica già presa senza considerarlo |
| B23 | **Il termine dei 7 giorni in `block` non ha valvola per il disservizio nostro.** Sito giù tre giorni + «nessuna deroga» = danno che nessuno può riparare. Il principio giusto è già nel documento (§8.4c, «nessuno viene respinto per un guasto della nostra infrastruttura») ma applicato solo a `CHK_06` | |
| B24 | **Lo «storico dei tour vecchi in sola lettura» non ha modello**, e soprattutto: **i warning e i reject accumulati su HQ fino al 2026 pesano nel conteggio recidiva del nuovo sistema?** | Il primo pilota rigettato nel 2027 farà questa domanda |

### B — Minori

`to_modify` a parte, restano: il PIREP **unmatched** (quali campi compila il pilota, quali check
restano eseguibili senza traccia — praticamente nessuno di livello A); il **doppio modello** per
la partecipazione a un evento (`pirep.event_id` contro `event_participation`, senza regola su
quale si scrive); `leg.is_active` senza semantica; nessuna **anteprima «come lo vede il pilota»**
prima di pubblicare; il **PDF di briefing** citato una volta e mai previsto; **backup senza
procedura di ripristino** né prova periodica.

---

## C — Modello dati ✅ **risolto in `db/schema.sql`**

> **Stato: lo schema è stato riscritto** come SQL eseguibile e verificato
> ([`db/schema.sql`](../db/schema.sql), 66 tabelle · 86 FK · 181 indici · 57 CHECK), con
> [`db/invarianti.test.sql`](../db/invarianti.test.sql) a provarne le regole. Gli undici bloccanti
> sono chiusi; delle importanti restano aperte quelle che dipendono da scelte funzionali ancora da
> fare (ritenzione, cancellazione GDPR, storicizzazione). I rilievi sotto restano come traccia
> del perché ogni scelta è stata fatta.

> Nota di metodo del revisore, e ha ragione: **§6.2 è una lista di nomi di colonna** — nessun
> tipo, nessuna `FOREIGN KEY`, nessun `ENGINE`, sette indici su quaranta tabelle, e **nessuna
> colonna generata** benché §6.1 le presenti come lo strumento chiave per MariaDB. Quattro dei
> bloccanti qui sotto si manifesterebbero come **errori del server al primo `SOURCE`** se lo
> schema fosse un `.sql` eseguibile. Convertirlo e caricarlo su MariaDB 11.4 in Testcontainers,
> prima di F0, costa mezza giornata e li trova da solo.

### C — Bloccanti

| # | Rilievo | Correzione |
|---|---|---|
| **B1** | `pirep_session`: `UNIQUE` cita `division_id`, **colonna che non esiste** nella tabella; il vincolo blocca il riuso della sessione dopo un ritiro o un reject; e rende `CHK_20` impossibile | Occupazione su tabella dedicata (o colonna generata sullo stato), PK esplicita, `CHK_20` come query e non come vincolo |
| **B2** | **Il PIREP non contiene i dati del volo**: mancano `fpl_raw`, rotta, aeromobile, alternato, EOBT, livello. Senza di essi i check 3/4/13, `ROUTE_COPY_PASTE` e la chiave della cache IFPS non hanno sorgente | Tabella `pirep_flight` 1:1 con i campi del FPL, più `route_norm`/`route_hash` indicizzati su `(pilot_vid, route_hash)` |
| **B3** | Cardinalità PIREP↔report contraddittoria: `pirep.report_id` è 1:1, ma §10.4 dichiara più report e §8.4 uno mutabile per stadi; nessun indice | Un report per PIREP con `UNIQUE(pirep_id)`, più `validation_report_stage` per l'idempotenza |
| **B4** | **Manovre obbligatorie e modulo PIREP senza persistenza**: §7.1.4 e §7.2.3 non hanno una sola colonna | `leg_manoeuvre`, `pirep_procedure`, `pirep_disconnection`, `pirep_atc_contact`, `pirep_exemption`, `pirep_manoeuvre_ack` |
| **B5** | **Manca l'archivio storico delle sessioni ATC** | `atc_session_archive` con indici su finestra, vid e callsign, **alimentata da polling fin da F0**: i dati non si recuperano dopo |
| **B6** | `ifps_cache`: la PK è `fpl_hash` da solo, quindi ignora AIRAC, classe di giorno e fascia EOBT — cioè produce esattamente i verdetti falsi che §8.4.1 dice di voler evitare | PK composita sui quattro elementi, o folding dentro l'hash |
| **B7** | `points_ledger` senza chiave unica, e la deduplica proposta `(vid, source, cycle)` permetterebbe **una sola riga OD per ciclo biennale** | `UNIQUE(vid, source, source_ref, cycle_id)`, più colonne `role` e `reverses_id` |
| **B8** | **Ruleset**: `owner_id` polimorfico duplica `tour.ruleset_id` ed è incompatibile con la condivisione fra stagioni; `is_current` è duplicabile; `ruleset_version` non identifica nulla | Separare `ruleset` da `ruleset_version`, togliere `owner_id`, unicità della corrente via colonna generata, congelare sul report le versioni **e** il merge efficace |
| **B9** | La coda dispute OD non ha le colonne del lease, benché §7.5.5 le attribuisca «stesse garanzie» | Colonne di lease + indice di coda + `activity_verification` per storicizzare i ricalcoli invece di sovrascrivere l'evidenza |
| **B10** | `pilot_tour_progress`: nessun token di concorrenza, e i soli contatori non dicono **quale** leg è sbloccata o quale è il buco | UPSERT con delta atomici, `row_version`, proiezione `pilot_leg_state`, punti letti dal ledger |
| **B11** | Nessun vincolo contro **PIREP aperti duplicati sulla stessa leg**: un doppio clic crea due report, due validatori, due mail | `UNIQUE` parziale via colonna generata su `(pilot_vid, leg_id)` per gli stati non terminali + idempotency key sul submit |

### C — Importanti (estratto)

`outbox_message` senza lease né backoff, con `dedupe_key` troppo larga (tick sovrapposti del cron
Plesk → mail doppie; una seconda decisione sullo stesso PIREP → soppressa) · nessuna colonna per
la **lingua del pilota** · `user_role` senza `expires_at`/`source`, quindi il job di sync revoca i
ruoli manuali e ogni login duplica righe · **immutabilità delle leg dichiarata ma non registrata**
(niente amendment, niente snapshot sul PIREP) · `pilot_rotation_state` impedisce abbandono e
riapertura · check 18 con conteggio non indicizzato e data del volo che richiede un `CONVERT_TZ`
non ammesso in colonna generata · **stati del PIREP con tre nomi** e nessuno storico decisionale ·
**l'`Idempotency-Key` non ha dove essere memorizzata** (il retry restituisce 409 invece del
risultato originale: l'opposto dell'idempotenza promessa) · indici con le colonne in ordine
sbagliato per tutte le query «i miei…» di §10.1 · statistiche di §10.2 senza percorso indicizzato
· le due query del cockpit sul dossier non sono indicizzate · **nessun posto dove congelare i
punti** di un PIREP alla decisione · `award_link`/`award_proposal` senza tier e con riproposta
bloccata · **`validation_report` esaurisce la quota dell'hosting**: 2–7 GB/anno stimati, senza
ritenzione · `audit_log` senza alcun indice · colonne non atomiche su cui si deve joinare
(`airports_csv`, `icao_type_or_family`) · `reason_code` come FK verso una tabella configurabile
alimentata da un motore esterno: **un codice non seminato fa fallire l'intera ingestione del
report** · `criteria_json` costringe l'eleggibilità a girare fuori dal database · **EF Core**:
`row_version` mappato come `Timestamp` non fallisce mai su MariaDB, `ValueConverter` senza
`ValueComparer` perdono le modifiche, sei tabelle senza PK sono di sola lettura ·
**nessuno `schema_version` sui JSON**, il cui contratto vive in un altro repo e in un altro
linguaggio.

### C — Minori (elenco)

`app_user.division_code` FK verso colonna non unica · `division_id` su 15 tabelle e assente su 25
(la via di mezzo induce filtri dimenticati) · `UNIQUE(division_id, slug)` su `tour` è
cross-stagione, quindi **la clonazione fallisce** · nessun lineage del clone · `tof`/`ldg` come
orari senza data (volo che scavalca la mezzanotte ambiguo) · tipi temporali disomogenei fra tour,
leg ed event · `leg` e `rotation` possono appartenere a tour diversi · manca
`UNIQUE(rotation_id, seq_in_rotation)` · sei tabelle di collegamento senza PK ·
`effective_from_occurrence` come FK a un'occorrenza non ancora materializzata ·
`activity_cycle.is_current` duplicabile e cicli sovrapponibili · nessuna colonna di priorità sulla
coda («unmatched in cima» non è esprimibile) · `capabilities_csv` non permette di filtrare i job ·
`validation_job` senza `UNIQUE(pirep_id, stage)` né backoff · hash come `VARCHAR utf8mb4` ·
`recurring_activity.weekday` singolo (due OD settimanali non esprimibili) · mancano le **piste** e
gli override di performance, da cui dipendono tre check di livello A · FK verso `app_user` per
membri mai loggati: **l'import legacy fallisce**.

---

## D — Decisioni di fondo da rimettere in discussione

### D1 — ~~Il permesso non c'è~~ → **chiuso, con tre residui** {#d1}

> **Aggiornamento 27/08, dall'autore.** Il rilievo si basava sulla formulazione di §1.1
> (*«questo è il **presupposto** che rende il progetto realizzabile»*), che si legge come
> un'ipotesi di lavoro. Non lo è: **l'autonomia dei tour divisionali da quelli HQ è la struttura
> organizzativa di IVAO, ed è verificata**. E la VM su cui il sistema girerà è
> **sull'infrastruttura IVAO**, quindi **il titolare del trattamento dei dati personali resta
> IVAO**, esattamente come oggi.
>
> Cade quindi il rilievo più grave della revisione: non c'è un rischio esistenziale, e non c'è
> alcuno spostamento di responsabilità sui dati dei membri verso una persona. §1.1 e §11.2
> dell'architettura sono stati corretti perché lo dicano esplicitamente, invece di lasciarlo
> dedurre.

**Restano tre residui**, tutti circoscritti e nessuno bloccante:

1. **Gli award passano comunque da IVAO.** Era già noto e già progettato (§7.4.1: il catalogo
   viene dall'API, la divisione collega soltanto; la mail va al solo assegnatario). Da chiudere
   solo la verifica tecnica sull'endpoint del catalogo, già in §13.2.
2. **Gli obblighi GDPR non spariscono: cambiano titolare.** Le richieste di accesso e
   cancellazione arriveranno a IVAO e verranno girate al sistema, che quindi deve **saperle
   soddisfare** — ed è esattamente il buco [B7](#b--bloccanti), che resta aperto tale e quale.
   Con una sfumatura in più, non in meno: le note libere sul comportamento dei piloti stanno su
   infrastruttura dell'organizzazione, quindi sono responsabilità dell'organizzazione, e
   l'attenzione richiesta sul tono **sale**.
3. **Le credenziali diventano più importanti, non meno** — vedi [D9](#d9--fattore-bus-il-problema-sono-le-credenziali-non-il-codice). Su
   infrastruttura IVAO è ancora meno accettabile che l'accesso alla VM, il client OIDC e
   l'applicazione `client_credentials` siano legati all'utenza personale di un volontario.

### D2 — «Nessuna duplicazione di logica» è falso — **confermato** {#d2}

> **Aggiornamento 27/08.** Verifica E3 eseguita: **l'infrastruttura non ospita Python**. La
> scorciatoia proposta qui sotto (motore Python come agent `capabilities: ["A"]`) **non è
> percorribile per IVAO Italy**, quindi il rilievo è confermato nella sua forma peggiore: la
> duplicazione è reale e non eliminabile. §8.3 dell'architettura non la nega più e descrive tre
> contromisure — server autoritativo sul livello A, **corpus di conformità in CI** costruito sui
> 39 log reali già esistenti, riscrittura per frequenza con i due check pesanti rinviati
> all'agent. Dettagli e stime in [`VERIFICHE.md`](./VERIFICHE.md) §E3.

§8.3 punto 1 si contraddice nella stessa riga: *«il livello A si implementa in C# … il validatore
standalone continua a fare tutti e 16 come oggi»*. Se entrambe sono vere, **dieci check hanno due
implementazioni in due linguaggi**, da tenere d'accordo per anni, con una persona sola. §13.1
ripete l'affermazione come se fosse una mitigazione.

Il costo non è scrivere il codice due volte: è **il giorno in cui divergono**, e un pilota viene
respinto dal server e assolto dallo standalone sullo stesso volo.

**Alternativa, e i pezzi ci sono già:** il livello A gira nel validatore Python esistente,
invocato come **agent con `capabilities: ["A"]`**. Protocollo, capabilities e 297 test esistono
già; un agent «A» non richiede navdata né browser. F3a passerebbe da 3–4 settimane a qualche
giorno di packaging.

**Il nodo da verificare:** l'obiezione «su Plesk non gira Python» è argomentata in §8.4a solo per
il **browser**, non per dieci check numerici. E il profilo di deployment «Plesk nudo» che
giustifica la riscrittura **non è un requisito espresso**: la richiesta era che un'altra divisione
potesse forkare e mettere il sistema *sulla propria VM*, dove Python gira. Resta da capire se il
Plesk di IT possa ospitare un piccolo servizio Python — se sì, la riscrittura del livello A in C#
non serve a nessuno.

### D3 — L'ordine delle fasi, e «F1 da sola giustifica il lavoro»

F1 consegna un editor di tour. Ma finché non esiste F2, i tour scritti lì non hanno un posto dove
i piloti li riportino: se il progetto si ferma dopo F1 — la fase più lunga e più rischiosa — la
divisione sta **peggio** di oggi. E la giustificazione data per metterla per prima è tecnica
(«è la schermata che mette alla prova la scelta Blazor»), non di valore.

L'**Online Day** è invece l'unica funzione interamente automatica, senza prerequisiti: non ha
bisogno di tour, leg, ruleset, PIREP, validazione, agent né award, e §7.5 lo dice da sé. Consegna
R5 per intero, non peggiora la vita di nessun pilota, elimina lavoro ricorrente per sempre, e nel
farlo obbliga a risolvere OIDC, API IVAO, tracker, deploy e job schedulati — cioè **valida tutto
lo stack al costo di una funzione utile invece che di un editor**.

Ordine proposto dal revisore: OD → dossier strutturato + reason code → ruleset con `inherits` →
PIREP con proposta + coda + cockpit che chiama il validatore Python per tutti i check → authoring
per import CSV. Rotazioni, hub, manovre, eventi, award, migrazione, multi-divisione e lingue
oltre EN/IT **solo dopo che i primi cinque sono in uso**. Circa un terzo del lavoro per la
maggior parte del valore.

### D4 — La griglia si evita non costruendola

§9.7.2 dice *«la cosa da non fare in nessun caso è scriversi la griglia a mano»* e §13.1 classifica
«la griglia Blazor non regge l'editor leg» come rischio medio-alto. La mitigazione proposta è
costruirla per prima per scoprire prima di aver sbagliato. Ce n'è una migliore: **non costruirla**.

Il Tour Manager vive già in Excel, e il valore cercato non è l'editing in linea ma la **validazione
in scrittura**. Quella ha bisogno di un import, non di una griglia: carichi CSV/XLSX → validazione
riga per riga → errori con numero di riga → correggi in Excel → ricarichi → pubblichi. **1–2
settimane invece di 4–5**, nessuna dipendenza da MudBlazor/Radzen/FluentUI, rischio medio-alto
eliminato. Il documento elenca «import CSV/XLSX» come *funzione della* griglia; è invece
l'*alternativa alla* griglia.

### D5 — Il ruleset gerarchico è sovradimensionato per il problema che risolve

App. C.1 dimostra che su undici parametri **dieci sono identici in tutti e dodici i tour**. La
soluzione progettata per due righe di differenza è: entità di prima classe, gerarchia a tre livelli
con merge per campo, versionamento immutabile, mappa `checks` a tre livelli, esenzioni con
perimetro, catalogo di template, **due proiezioni distinte**, API `/api/sync/*` con ETag e token
revocabili, form di editing, e generazione del modulo PIREP.

La versione al 20%: **un file JSON con una chiave `inherits`, nel repo che il validatore già
sincronizza**. Git dà gratis versionamento, diff, storico, autore, rollback e workflow di
revisione (la PR). Il merge a due livelli è venti righe di Python.

**Ma c'è un buco vero dentro questa parte, e va chiuso comunque:** §3.4 dice che i tour clonati
*puntano* al ruleset esistente («si modifica una volta e vale per tutti»); §5.2 dice che il ruleset
è versionato e immutabile e che le leg pubblicate non si toccano «perché i piloti stanno già
volando su quei dati». **Un tour pubblicato punta a `is_current` o a una versione fissata?** Se al
primo, cambiare una tolleranza riscrive silenziosamente le regole di ogni tour in corso; se al
secondo, «vale per tutti» è falso. Lo schema regge entrambe le letture e il documento non sceglie
— ed è sul percorso diretto del ricorso di un pilota.

### D6 — «Nessuna deroga»: la politica ha già tre eccezioni dentro il documento

Il principio è chiaro e l'intento è giusto. Ma i meccanismi di eccezione **esistono già, con altri
nomi**: la discrezionalità del validatore (§7.6.1), l'override OD — che ha persino le colonne
`overridden_by_vid, override_reason` — il force-release, e §4.1: *«Restano possibili assegnazioni
manuali … come l'autore del sistema»*. La prima eccezione individuale del sistema è per il suo
autore.

E la distinzione «correggere un'evidenza ≠ piegare una regola», concettualmente corretta, **non è
verificabile dall'esterno** nel caso guida: se il tracker non ha registrato niente, il validatore
verifica «a mano» con la parola del membro. È lo stesso favore, per un percorso etichettato
diversamente — quindi **meno visibile**, non più.

C'è anche una tensione diretta con §10: le tolleranze sono tenute segrete perché «il ruleset è il
compito con le risposte», mentre §7.1.4 dice che «ogni motivo di reject agganciato a un requisito
pubblicato è la precondizione perché la politica sia difendibile». **Giudicare con un numero
segreto e negare ogni appello è la combinazione peggiore.**

Alternativa proposta dal revisore: una tabella `rule_exception` con **due firme di staff
distinte**, scadenza obbligatoria, e il **conteggio esposto** in cima alla dashboard e nella
revisione di fine stagione. La disciplina la fa la visibilità, non l'assenza.

### D7 — Stime e costo di esercizio

Somma delle fasi: 23–29 settimane. Lette come «settimane nei ritagli» (5–8 ore) fanno **oltre
1000 ore, cioè 3–4 anni di calendario**. Prova su una riga: F0 in 2–3 settimane contiene soluzione
multi-progetto, EF Core + MariaDB, OIDC IVAO *«per cui non esiste un esempio ufficiale in C#»*,
mappatura ruoli, i18n, audit, client API, cache OurAirports e deploy su dominio pubblico.

E manca del tutto il **costo di esercizio**: tenere acceso il PC agent, guardare l'outbox, lavorare
le dispute, aggiornare `aircraft_performance`, ruotare i token, applicare gli aggiornamenti,
verificare i backup. Ore alla settimana, per sempre.

**Il numero che manca e che decide se il progetto ha senso:** quante ore/settimana costa oggi la
validazione ai sette validatori reali. Se sono tre in totale, un sistema che ne chiede due di
manutenzione ha un margine che non giustifica 1000 ore di costruzione.

### D8 — Forkabilità: costo certo contro una domanda che nessuno ha espresso

Mappa `checks` a tre livelli, territorio dalle shape ATC, mappatura ruoli configurabile, i18n con
tabelle di traduzione, tre profili di deployment, l'intera F6. Divisioni che l'hanno chiesto:
zero. E l'esito realistico di un fork riuscito — un'altra istanza abbandonata dopo un anno, e tu
che rispondi al supporto per sempre — non è necessariamente migliore di nessun fork.

Spia coerente: §9.5 vende il fork come «niente multi-tenancy, niente filtri da sbagliare» e poi
tiene `division_id` in quasi ogni tabella «perché costa nulla». Non costa nulla: **reintroduce nel
successore il dubbio "ho filtrato?"** che il fork doveva eliminare.

Proposta: tenere le **cuciture** (file di configurazione, EN come lingua base) perché costano
poco; togliere dal piano il **lavoro di generalizzazione** finché la divisione numero due non
chiede davvero.

### D9 — Fattore bus: il problema sono le credenziali, non il codice

Il sistema dipende da una registrazione OIDC presso IVAO, un'app `client_credentials`, un accesso
Plesk, un dominio, un account SMTP, i backup, e — nel profilo 3 — un'approvazione Navigraph
**nominale**. Se sono legate all'account personale dell'autore, **il sistema muore con la sua
iscrizione**. Non compare da nessuna parte nel documento.

*Costa un'ora, va fatto in F0:* tutte le credenziali su un account di ruolo divisionale, con il
direttore come secondo detentore, documentate in un file cifrato nel repo.

E una schermata che vale più dell'Appendice B: **«ruleset efficace per questa leg»**, che elenca
ogni campo, il valore finale e **da quale livello viene**. È l'unica cosa che rende il sistema
diagnosticabile da chi non l'ha scritto — oggi servono cinque meccanismi interagenti (merge a 3
livelli → mappa `checks` → esenzioni → regole di leg → manovre) per rispondere a «perché non mi ha
segnalato X?».

### D10 — Il giorno uno i piloti stanno peggio

Il go-live porta insieme: un modulo che chiede molto più di due caselle libere e **non si invia
finché non è completo**; **cinque check nuovi** (18, 19, 20, 21, 22); e «nessuna deroga». Cioè un
**inasprimento del regolamento presentato come migrazione di strumento**. §13.1 ha una riga
sull'adozione dello staff e **zero righe sui piloti**.

*Proposta:* al lancio, tutti i check nuovi in `info`/`warn` e **zero nuove regole applicate per
una stagione**. L'unica cosa che il pilota deve notare il primo giorno è che il modulo si compila
da solo.

E sul lato staff il rischio vero non è il numero di clic: è che il nuovo sistema **rende visibile
il giudizio dei validatori** (reason code obbligatorio, motivo scritto quando ci si discosta,
statistiche per validatore). Chi ha firmato 61 decisioni su 96 leggerà quella frase come
sorveglianza, quale che sia l'intenzione — e i volontari se ne vanno per molto meno.
*Proposta:* prima stagione, statistiche per validatore visibili **solo al validatore stesso**; al
Tour Manager solo l'aggregato. E il codice `OTHER` sempre accettabile senza attriti, altrimenti il
reason code obbligatorio diventa un modulo da aggirare.

### D11 — 190 KB di design prima di una riga di codice

Tre osservazioni, l'ultima è la più utile.

**Il documento è stato iterato sedici volte senza mai incontrare la realtà**, e si vede dalle sue
stesse correzioni (la cache IFPS, il livello di `rule_change_within`): giuste, dichiarate
onestamente, ma **arrivate rileggendo, non misurando**. Le prossime della stessa specie non
usciranno da una v1.7.

**Il documento accresce e non toglie mai.** Da 0.2 a 1.6 sono entrati rotazioni, hub, limiti
giornalieri, mappa `checks`, Atmosphere, PIREP strutturato, manovre, esenzioni, ciclo biennale,
migrazione punti. Nulla è stato tolto perché non valeva il costo. Un design che solo accresce non
ha funzione di costo.

**Sono tre documenti che oggi sono uno solo**, con tre lettori diversi:
1. **la proposta allo staff e alla direzione** — 4-5 pagine, da mandare *questa settimana* (vedi
   D1). §2.2 è già scritta e ottima; le 15 decisioni di RULESET §8 vanno allegate così come sono;
2. **le decisioni con la loro motivazione** — 10 pagine di ADR (livelli A/B/C, lease, fork,
   Blazor, PIREP strutturato). È l'artefatto che serve **davvero** al successore, perché spiega il
   *perché*, che dal codice non si ricava;
3. **il resto** — schema, API, flussi — che va nel repo accanto al codice, perché in un file da
   162 KB separato sarà falso al primo commit e nessuno lo riaprirà per correggere una colonna.

---

## E — Prima di scrivere codice

Sei verifiche, tutte da poche ore, che decidono parti intere del disegno.

| # | Verifica | Che cosa decide |
|---|---|---|
| ~~**E1**~~ | ~~Mandare la pagina a HQ e alla direzione~~ | **Non serve**: autonomia verificata e infrastruttura IVAO (D1). Resta utile una comunicazione alla direzione su *quando* si passa al nuovo sistema, ma non è una condizione di esistenza |
| ~~**E2**~~ | ~~Misurare gli intervalli fra campioni~~ | ✅ **Fatto**: mediana **10,1 s** su 23 voli reali (14.913 punti). §7.1.4 regge; il touch-and-go è al limite e va affiancato al profilo verticale. Resta da guardare **una** traccia punto per punto per il flag `onground` |
| **E3** | **Verificare se il Plesk di IT può ospitare un piccolo servizio Python** | Se il livello A va riscritto in C# o basta un agent `capabilities: ["A"]` (D2) — vale 3-4 settimane |
| **E4** | **Misurare quante ore/settimana costa oggi la validazione** ai sette validatori | Se il progetto ha un margine che giustifica lo sforzo (D7) |
| ~~**E3**~~ | ~~Python sull'hosting~~ | ❌ **No**: il livello A va riscritto in C#, D2 confermato. Contromisure in `VERIFICHE.md` §E3 |
| ~~**E4**~~ | ~~Costo della validazione~~ | ✅ **5 min/leg** → 830–2.000 h/anno in divisione: il progetto ha margine, rientro in 1-2 anni |
| ~~**E6**~~ | ~~Sim rate~~ | ✅ **Testato su tracce sintetiche**: 1x ≤ 1,012 · 2x ≥ 1,946, zero falsi positivi. Soglia 1,25 su mediana scorrevole |
| ~~**E5**~~ | ~~Caricare §6.2 su MariaDB~~ | ✅ **Fatto**: **non si carica** (`pirep_session`), cinque tabelle senza PK, una FK non creabile, quattro query di §10 in scansione completa |
| **E6** | **Fare un volo a 2x e uno a 4x** e guardare il rapporto GS posizionale / GS riportata | Se `CHK_21` è implementabile — e comunque va acceso in `info`, non in `fail` |

---

## F — Verificato e scartato

Non sono rilievi, per memoria:

- I rimandi `§3.1`, `§3.2`, `§3.6` sono corretti: entrambi i documenti usano coerentemente
  «§3.N = principio N».
- `timing_tolerance_minutes` 15/30 e `speed_250_tolerance_kt` 10/15 divergenti fra i due
  documenti **non** sono incoerenze: RULESET li marca `⚠` e li porta come decisioni aperte.
- «96 record» contro «83 + 24 righe»: la differenza sono le righe di award e le intestazioni
  d'anno, che non sono record disciplinari. Il conteggio è corretto.
