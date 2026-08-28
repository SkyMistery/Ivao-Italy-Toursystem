# Archivio ATC — stato, correzioni, contratto di ingestione

> 27/08/2026 · riguarda `atc_session_archive` di [`db/schema.sql`](../db/schema.sql)
> e il microservizio esistente `atc-archiver`.

## 1. Esiste già, gira da giugno, ed è vivo

La revisione elencava l'archivio storico delle sessioni ATC come **l'unico
rilievo su dati irrecuperabili** (B5): senza polling da subito, il check di
copertura ATC, i minuti ATC dell'Online Day e la verifica delle esenzioni non si
potranno mai fare a posteriori, perché il whazzup racconta solo l'adesso.

Il polling c'è dal **2 giugno 2026**. È un Worker Cloudflare scritto per il
validatore:

| | |
|---|---|
| Codice | `AutomaticValidatorTour/Tours Validator Instrument/atc-archiver/` |
| URL | `https://atc-archiver.skymistery.workers.dev` |
| Database | Cloudflare D1 `atc-archiver-db` |
| Cadenza | cron ogni minuto |
| API | `GET /sessions?from=&to=[&prefix=]`, `GET /sessions?callsign=`, `GET /health` |

**Verificato dal browser il 27/08/2026 alle 23:08 UTC**: `/health` dà
`consecutive_failures: 0` e un `last_success_at` di un minuto prima (l'unico
fallimento risale al 17 agosto). Nelle due ore precedenti aveva registrato 125
sessioni, 108 con le coordinate, 33 ancora aperte, comprese `LIPE_TWR`,
`LIRN_TWR`, `LICC_TWR`. La sessione più vecchia in archivio è del **2 giugno
alle 19:43 UTC**: la potatura non aveva ancora colpito.

Sta su un **account Cloudflare personale**. È esattamente il rischio
«credenziali nominali invece che di ruolo» di §13.1 — e qui pesa più che
altrove, perché è l'unico componente che custodisce dati che nessuno può
rigenerare. Va spostato su un'utenza di ruolo divisionale, oppure i dati vanno
travasati regolarmente nel database del tour system (§4), o entrambe le cose.

## 2. I difetti, e una data

**Il primo aveva una scadenza.** Il poller cancellava tutto ciò che aveva più di
90 giorni (`CLEANUP_DAYS = 90`), con la `DELETE` eseguita **a ogni tick**, cioè
1440 volte al giorno. Con l'archivio partito il 2 giugno, la prima cancellazione
sarebbe caduta il **31 agosto 2026**: quattro giorni dopo che ce ne siamo
accorti. Da lì in poi ogni giorno avrebbe portato via un giorno, in silenzio.

**Il secondo non ne aveva, ed era peggio.** Una sessione era identificata dal
**solo callsign**. Se `LIRF_APP` passava di mano, la riga restava aperta a nome
del primo controllore e i minuti del secondo finivano sul primo. Un errore che
non si sarebbe visto mai — se non come un punto Online Day assegnato alla
persona sbagliata.

## 3. Cosa è cambiato (27/08/2026)

Guardando il whazzup vero si è scoperto che due delle nostre assunzioni erano
inutilmente povere. Un record ATC contiene:

```json
{"id": 63272974, "userId": 366268, "callsign": "YBBE_W_CTR",
 "createdAt": "2026-08-27T20:10:31.000Z", "time": 10675,
 "atcSession": {"frequency": 118.8, "position": "CTR"},
 "lastTrack": {"latitude": -27.22, "longitude": 143.55, …}, "atis": {…}}
```

Quindi:

1. **L'identità di una sessione è l'`id` che le dà IVAO**, non una chiave
   costruita da noi. È più forte anche di `callsign + utente`: distingue lo
   stesso controllore che cade e si riconnette sulla stessa posizione, che sono
   due sessioni e non una. Le righe di giugno-agosto restano a `NULL` e il
   poller le segue alla vecchia maniera finché non si chiudono
   (`migrations/001_ivao_session_id.sql`).
2. **`started_at` è `createdAt`**, l'ora vera di connessione, non l'ora del
   poll. Si vede a occhio che prima non lo era: tutti i record archiviati fino a
   oggi hanno i secondi allineati al tick del cron (`…:10.5xxZ`). Il valore si
   accetta solo se è nel passato e non più vecchio di 30 giorni; altrimenti
   ricade sull'ora del poll.
3. **Ritenzione spenta di default.** Riaccendibile col secret `RETENTION_DAYS`,
   e in quel caso la potatura gira **una volta al giorno** (03:11 UTC) e **non
   tocca le sessioni ancora aperte**.
4. Chiusura iterando sulle righe aperte e non su una mappa: un eventuale
   doppione non resta appeso per sempre.
5. `GET /sessions` restituisce anche `ivao_session_id`, accetta `prefix=LI`
   (facoltativo) e alza il limite da 1.000 a 5.000 righe — la vecchia versione
   troncava in silenzio, e su una finestra di due giorni ci arrivava davvero.
6. `test/poller.test.mjs`: D1 finto e whazzup finto, **16 asserzioni** su ora di
   connessione, campi assurdi, handover, riconnessione, righe senza id e i
   quattro casi della potatura. `npm test`.

**Da fare a mano — non più urgente** (ADR-029: i dati del 2026 non servono, la
potatura a 90 giorni non toglie niente di utile). Resta utile solo finché il
validatore standalone punta a questo Worker, e per la qualità dei dati che legge:

```bash
cd "…/Tours Validator Instrument/atc-archiver"
npm install
npm test                 # 16 asserzioni verdi
npm run type-check
wrangler d1 execute atc-archiver-db --file=migrations/001_ivao_session_id.sql --remote
wrangler deploy
curl https://atc-archiver.skymistery.workers.dev/health
```

Dopo il rilascio, la verifica che conta: una sessione aperta **dopo** il deploy
deve avere `ivao_session_id` valorizzato e uno `started_at` con i secondi
*non* allineati al tick del cron.

## 4. Contratto di ingestione verso il tour system

`atc_session_archive` ha `ivao_session_id` (UNIQUE, nullo per le righe di
giugno-agosto) e una **chiave naturale** `(callsign, vid, started_at)`, più
`center_lat`/`center_lon`/`source`. Servono due chiavi perché le righe vecchie
non hanno l'id, e la seconda regge solo ora che `started_at` è stabile — quando
era l'ora del poll, non lo era.

```sql
INSERT INTO atc_session_archive
  (ivao_session_id, callsign, vid, position, started_at, ended_at,
   center_lat, center_lon, source)
VALUES (?,?,?,?,?,?,?,?,'archiver')
ON DUPLICATE KEY UPDATE
  ended_at = VALUES(ended_at),
  position = VALUES(position);
```

Provato in `db/invarianti.test.sql` (casi 11 e 12) su MariaDB reale: la stessa
sessione importata tre volte resta una riga, e la stessa posizione con due
controllori resta due righe.

Il job di ingestione (da F0, insieme agli altri background service):
`GET /sessions?from=<ultimo travaso − 6h>&to=<adesso>`, poi la UPSERT sopra. La
finestra si sovrappone perché le sessioni aperte al giro precedente vanno riviste
per prendere il loro `ended_at`.

## 5. Limiti noti, da non nascondere

- **`ended_at` resta l'ora del poll**, fino a 60 secondi in eccesso: la
  disconnessione si scopre al giro dopo, e il whazzup non dice quando una
  sessione è finita. Saperlo con precisione costerebbe un `last_seen` scritto a
  ogni tick per ogni stazione — ~700.000 scritture al giorno contro le 100.000
  del piano gratuito D1.
- Le sessioni **ATIS** finiscono in archivio come le altre: giusto per
  l'archivio, ma vanno escluse quando si contano i minuti dell'Online Day
  (posizioni ammesse: DEL/GND/TWR/APP/CTR/FSS/MIL).
- Le righe di **giugno-agosto 2026** hanno `started_at` con l'errore di
  campionamento e nessun `ivao_session_id`: se una posizione è passata di mano
  in quel periodo, quelle sessioni sono fuse e non si separano più. Se in quei
  mesi cade una data che conta per l'Online Day, va guardata a mano.
- L'API dell'archiver è **anonima**. Espone dati che IVAO pubblica comunque, ma
  contraddice il principio «nessuna API anonima» (§11). Con ADR-029 il problema
  si risolve spegnendo l'archiver, non chiudendolo.

## 6. Aggiornamento 28/08/2026 — l'archivio va su `atc.it.ivao.aero` (ADR-029)

La direzione ha risposto alla §6.2 della proposta: le credenziali sono già
dell'organizzazione **tranne** questo archivio. La scelta è di portarlo dentro il
**sito ATC divisionale**, non dentro il tour system.

**Come si ricompone.**

1. **Il poller vive su `atc.it.ivao.aero`**: `BackgroundService` + cron Plesk su
   `/internal/tick`, la stessa logica di identità provata qui
   (`ivao_session_id`, `started_at = createdAt`, nessuna potatura).
2. **Espone `GET /sessions?from=&to=[&prefix=]`**, la stessa forma di oggi, ma
   **autenticata** con un token di servizio (§11: il principio vale anche fra due
   nostre applicazioni).
3. **Il tour system ingerisce nella propria copia** `atc_session_archive` in F0.
   La validazione non interroga mai l'altro sito in linea.

**Perché lì e non dentro il tour system.** È l'unico componente i cui dati non si
ricostruiscono: legarlo al ciclo di vita dell'applicazione più grande vuol dire
fermarlo a ogni rilascio, migrazione o guasto di quella. Su `atc.it.ivao.aero`
sopravvive a qualunque cosa succeda al tour system, e l'ingestione di F0 non
cambia forma — cambia la base URL.

**Il 2026 non si migra.** La prima stagione che usa l'archivio è **gennaio 2027**:
del 2026 non serve niente, né per l'Online Day né per il check 12. Quindi niente
travaso, e **niente urgenza sulla patch del Worker**: la potatura a 90 giorni non
toglie nulla di utile e il validatore standalone, che guarda solo voli recenti,
continua a funzionare finché non lo si ripunta al nuovo endpoint. Il valore della
patch, da qui in avanti, è di essere la **specifica** del poller da riscrivere in
C#: i tre difetti corretti sono i tre difetti da non rifare.

**La scadenza si sposta, e diventa più severa.** La continuità non si recupera:
se il poller parte a gennaio 2027, a gennaio 2027 l'archivio è vuoto. Deve essere
**in produzione entro novembre 2026** e osservato per un paio di mesi. Non
dipende dal tour system: può salire prima che di F0 esista una riga.

**Due cose da costruire insieme al poller**, perché l'unico guasto che conta è
quello silenzioso:

- un **battito** — ultimo poll riuscito e fallimenti consecutivi in tabella, con
  un avviso se supera qualche minuto;
- un **rapporto dei buchi** — intervalli senza campioni, guardato una volta a
  settimana. Un archivio fermo per tre settimane, scoperto a gennaio, non si
  rimedia più.

**Da verificare per prima cosa (E7): che il Plesk raggiunga `api.ivao.aero`.** Né
il container né il PC di sviluppo ci arrivano. Se non ci arrivasse, ADR-029 cade:
il Worker resta su Cloudflare e va spostato su un account di ruolo.
