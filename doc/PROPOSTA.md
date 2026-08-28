# Tour System divisionale — proposta alla direzione

> IVAO Italy · 27 agosto 2026 · 5 pagine · **approvata il 28 agosto 2026** (esito in §6)
> Documento di decisione. Il progetto tecnico è in [`ARCHITETTURA.md`](./ARCHITETTURA.md),
> le scelte già prese in [`ADR.md`](./ADR.md).

## In breve

La divisione gestisce i propri tour con il back-office di HQ, che non è stato
pensato per questo: le note disciplinari dei piloti vivono in **un unico campo
di testo libero**, la validazione dei voli si fa a mano una per una, e i tour
dell'anno dopo si scrivono trenta form alla volta.

Costa, secondo la stima più prudente che siamo riusciti a costruire, fra
**830 e 2.000 ore all'anno** ai sette validatori italiani.

Proponiamo di sostituirlo con un'applicazione divisionale su
`tours.it.ivao.aero`, che tiene lo stesso lavoro con un terzo del tempo, e che
esiste già per metà: il validatore automatico funziona da mesi e l'archivio
delle sessioni ATC raccoglie dati dal 2 giugno.

Costruirla costa **circa mille ore**, distribuite su fasi che entrano in
servizio una alla volta. Il rientro è **fra uno e due anni**, e dal primo
rilascio in poi ogni fase toglie lavoro invece di aggiungerne.

**Alla direzione chiediamo un sì di principio e cinque decisioni** (§6). Non
chiediamo budget: non c'è nulla da comprare.

---

## 1. Il problema, in numeri

**Il costo umano.** Validare una leg richiede circa **5 minuti**. Il numero
delle leg italiane non è più una stima: **è stato estratto dal pannello admin il
28 agosto 2026**. Nei primi otto mesi del 2026 la divisione ha validato **6.975
leg di tour e 6.672 report per gli altri award**, cioè **13.647 validazioni**.
Proiettato sull'anno intero: **circa 20.000 validazioni**, che a cinque minuti
l'una fanno **circa 1.700 ore all'anno** — **4,7 ore alla settimana per ciascuno
dei sette validatori**, tutto l'anno.

> La stima che avevamo fatto prima di guardare (10.000-24.000 leg, 830-2.000 ore)
> era corretta, e il numero vero le sta in mezzo. La differenza è che ora non
> stiamo chiedendo di credere a una proiezione.

**Un numero che non ci aspettavamo, e che conta.** Il tempo che passa fra il
report del pilota e la sua validazione va da **45 ore** sul tour più seguito a
**otto giorni** sul Turboprop, fino a **tredici** su SO Educational. È la latenza,
non il lavoro: nessuno la misurava, ed è la cosa che il pilota sente per prima.

**Il costo nascosto.** Il campo `User-Info` accumula righe scritte a mano dal
2023 — su un singolo pilota abbiamo contato oltre ottanta righe in quattro anni.
Da lì discende tutto il resto: nessun conteggio automatico dei warning, nessuno
storico degli award se non come frase, nessuna statistica per motivo, nessuna
ricerca. E, meno comodo da dire: **giudizi soggettivi su persone identificabili,
conservati a tempo indeterminato in un campo di testo**, che è un problema di
tutela dei dati prima ancora che di ordine.

**Il costo per i piloti.** Nei 96 record disciplinari 2023-2026 che abbiamo
esaminato, le cause di reject sono poche e ripetute: IFPS (28), livelli
semicircolari (17), SID/STAR (12), piano di volo malformato (8), 250 kt (7).
Sono **quasi tutte verificabili prima del volo, o subito dopo in automatico**.
Oggi il pilota lo scopre giorni dopo, da una mail.

E c'è una cosa che la divisione dovrebbe sapere: fra le regole che HQ applica e
quelle che il nostro validatore controlla ci sono **cinque discrepanze** — la
tolleranza sugli orari è ±15 minuti per HQ e 30 per noi, la velocità sotto FL100
265 kt contro 260, e la «regola dei tre minuti» di HQ, misurata sulle prime e
ultime tre tracce del tracker, **copre trenta secondi dei centottanta che il
regolamento scrive**. Non sono errori nostri: sono il segno che le regole
esistono in tre posti diversi e nessuno le tiene allineate.

---

## 2. Cosa proponiamo

Un'applicazione web **divisionale** che copre il ciclo di vita dei tour della
divisione: si scrivono nel tool, i piloti riportano i voli senza ricopiare
niente, la validazione arriva con un'analisi automatica già fatta, l'Online Day
si conta da solo, gli award si propongono da soli.

**Non** sostituisce il sistema di HQ per i tour HQ. I tour divisionali sono
gestiti separatamente — è la struttura organizzativa di IVAO — ed è questo che
rende il progetto realizzabile senza dipendere dal Tours Department centrale.

Gira su una **VM dell'infrastruttura IVAO** al dominio `tours.it.ivao.aero`.
Ne segue un punto che vale la pena mettere per iscritto: **il titolare del
trattamento dei dati resta IVAO**, come oggi. Il progetto cambia lo strumento
con cui la divisione tratta i dati dei membri, non chi ne risponde.

**Fuori perimetro, per scelta:** l'assegnazione automatica degli award (la
policy IVAO non la consente — il sistema si ferma alla proposta e alla mail),
la sostituzione del tracker, e la validazione preventiva della rotta per il
pilota, che è compito suo e per cui esistono già SimBrief e IFPUV.

---

## 3. Cosa cambia, per chi

**Per il pilota.** Il volo lo propone il sistema, preso dal tracker: niente più
orari ricopiati a mano. Il modulo di report è strutturato — SID, STAR,
avvicinamento, ATC contattati, disconnessioni — invece di un campo note. E il
feedback su un reject arriva **nella sua lingua**, agganciato a un requisito
pubblicato, non a una frase.

Va detta anche la parte scomoda: il modulo nuovo chiede **più** di quello di
oggi, e i controlli automatici aumentano. Per questo proponiamo che tutti i
check nuovi partano in *informativa* per una stagione (§6.5).

**Per il validatore.** Una coda con un solo validatore per volta su una leg —
oggi due persone possono lavorare sullo stesso volo senza saperlo. Un'analisi
automatica già pronta all'apertura. Un dossier del pilota che si legge, invece
di ottanta righe da scorrere. E i motivi si scelgono da un elenco, con la nota
libera che resta per i casi fuori schema.

Il tempo per leg che stimiamo è **2 minuti invece di 5**. Su 10.000-24.000 leg
sono **500-1.200 ore all'anno** che tornano indietro.

**Per il tour manager.** La stagione successiva si clona da quella corrente. Le
leg si importano da un foglio Excel — il modello di compilazione è già pronto —
con la validazione riga per riga, invece di trenta form.

**Per la direzione.** Numeri: quante leg, quanti reject e per quale motivo,
quanto sta fermo in coda. Oggi nessuno di questi numeri esiste.

---

## 4. Cosa costa, e quando rende

Circa **mille ore di costruzione**, 21-27 settimane di lavoro di una persona nei
ritagli. Nessun costo di licenza, nessun servizio a pagamento, nessun hardware:
gira su infrastruttura che la divisione ha già.

Le fasi entrano in servizio una alla volta, e ognuna vale da sola:

| | Cosa entra in servizio | Quanto |
|---|---|---|
| **F0** | Fondamenta, login IVAO, ingestione dell'archivio ATC | 2-3 sett |
| **F1** | Authoring: la stagione 2027 si prepara qui | 2-3 sett |
| **F2** | PIREP e coda di validazione: il campo `User-Info` è morto | 3-4 sett |
| **F3** | Validazione automatica su ogni PIREP | 2 sett + 4-6 rinviabili |
| **F4** | Portale pilota e **Online Day che si conta da solo** | 3 sett |
| **F5** | Eventi e award | 3-4 sett + 1 di migrazione |
| **F6** | Consolidamento, forkabile da un'altra divisione | 2-3 sett |

Il rientro è **fra uno e due anni**: 500-1.200 ore l'anno liberate contro mille
di costruzione.

Va aggiunto il costo di **esercizio**, che ora è quantificato: **150-170 ore
l'anno**, così composte.

| Voce | Ore/anno |
|---|---|
| Presidio ordinario: archivio, code, anomalie (~1 h a settimana) | 50 |
| Rilasci e aggiornamenti (.NET, MariaDB, dipendenze), ~1 al mese | 25 |
| Lavoro stagionale: clonazione, ruleset, chiusura ciclo OD, award | 20 |
| Incidenti (~6 l'anno, 3 ore l'uno) | 20 |
| Supporto e formazione a validatori e tour manager | 20 |
| **Inseguire i cambiamenti di IVAO** (OIDC, API v2, whazzup, catalogo award) | 20 |

L'ultima voce conta più delle altre perché **è l'unica che non dipende da noi**:
il sistema poggia su quattro contratti esterni che nessuno ci garantisce, cambiano
di rado, e quando cambiano il lavoro non è né negoziabile né rinviabile. Nel 2026
ci siamo già trovati con un endpoint award non documentato e un `docs` che
risponde 403.

Il margine regge senza discussione — 150 spese contro 500-1.200 risparmiate — ma
quello che il numero dice davvero è un'altra cosa: **tre ore alla settimana, per
sempre, su una persona sola**. È un rischio più serio delle mille ore di
costruzione, perché la costruzione a un certo punto finisce e questo no. Da qui
vengono due conseguenze, in [`ADR.md`](./ADR.md) (ADR-030): la richiesta di un
secondo nome, e il fatto che **F6 non sia consolidamento facoltativo**.

**Il rischio vero non è tecnico, è di tenuta:** un progetto da mille ore portato
avanti nei ritagli da una persona sola si può arenare. La risposta è la
struttura a fasi — se si ferma dopo F1, la divisione ha comunque guadagnato
l'authoring dei tour; se si ferma dopo F2, ha guadagnato la coda e il dossier.

---

## 5. Cosa esiste già

Questa non è una proposta a foglio bianco.

- Il **validatore automatico** funziona da mesi e ha sedici controlli.
- L'**archivio delle sessioni ATC** raccoglie dati **dal 2 giugno**, e il 27
  agosto lo abbiamo trovato vivo e in funzione. Serve per l'Online Day e per la
  copertura ATC: sono dati che, non raccolti, non si recuperano più.
- Lo **schema del database** esiste, si carica su MariaDB senza errori, e le sue
  regole sono provate da un file di test.
- Il **regolamento** GR/RR/IR è stato estratto e confrontato con il validatore.
- Sono state fatte **sei verifiche sul campo** prima di scrivere una riga di
  codice dell'applicazione — fra cui la misura della risoluzione del tracker
  (dieci secondi, su quasi quindicimila punti di traccia reali) e la scoperta
  che l'infrastruttura non ospita Python, che ha cambiato il piano.

---

## 6. Cosa chiediamo alla direzione

> ### Esito — 28 agosto 2026: **approvata**
>
> - **6.1 Sì di principio** — **concesso.** Il sistema è lo strumento divisionale
>   per i tour divisionali.
> - **6.2 Credenziali di ruolo** — **concesso**, e in gran parte già così: OIDC,
>   VM e posta sono legati all'organizzazione. **Fa eccezione l'archivio ATC**,
>   che come servizio della divisione non esiste; la direzione osserva che
>   costruirlo dentro il sito costa poco. → **ADR-029**: il polling diventa un
>   servizio interno del tour system.
> - **6.3 Il numero delle leg** — **concesso.** Da estrarre da *Statistics* e da
>   riportare alla direzione (ADR-031).
> - **6.4 I parametri** — **accettati come dataset iniziale.** Le quindici scelte
>   di [`RULESET_PROPOSTA_IT.md`](./RULESET_PROPOSTA_IT.md) partono così e la prima
>   stagione le mette alla prova (ADR-031).
> - **6.5 Stagione di rodaggio** — **concessa.** I controlli nuovi partono in
>   informativa.
> - **6.6 Statistiche per validatore** — **non accolta come proposta.** Restano
>   visibili **anche ai tour manager**, com'è già oggi. La ragione è la continuità
>   con il sistema attuale; il rilievo della revisione (misurare volontari e
>   mostrarlo cambia il rapporto con lo strumento) non è annullato dalla
>   decisione, e va sorvegliato: se in prima stagione un validatore rallenta o
>   smette, questa è la prima cosa da guardare.
>
> **Resta da chiedere al prossimo giro** (ADR-030): un **secondo manutentore**.
> Le credenziali di ruolo evitano che il sistema muoia con un'iscrizione; non
> evitano che si fermi con una persona.

**6.1 — Un sì di principio.** Che il sistema sia lo strumento ufficiale della
divisione per i tour divisionali, su `tours.it.ivao.aero`. Senza questo, mille
ore non si iniziano.

**6.2 — Credenziali di ruolo, non personali.** L'accesso OIDC, la VM, la posta,
l'archivio ATC: se sono legati all'account di una persona, il sistema muore con
la sua iscrizione. Serve un'utenza divisionale con un secondo detentore. Costa
un'ora e va fatto **prima**, non dopo.

**6.3 — Il numero delle leg italiane** dalla pagina *Statistics*. È il numero su
cui poggia tutta la §1. → **Concesso ed estratto il 28/08/2026**: i dati sono in
`data/hq/statistiche_tour.md` e la §1 è stata riscritta su misure, non su stime.

**6.4 — Chi decide le cinque discrepanze fra HQ e il nostro validatore** (§1) e
i parametri ancora vuoti. La nostra proposta è che le decida il FOD e che
finiscano scritte in un regolamento pubblicato, non in un file di
configurazione. Sono quindici decisioni, elencate in
[`RULESET_PROPOSTA_IT.md`](./RULESET_PROPOSTA_IT.md).

**6.5 — Una stagione di rodaggio.** Che i controlli nuovi partano in
*informativa*: segnalano al validatore, non fanno fallire il volo. Altrimenti il
giorno uno i piloti si trovano un sistema più severo di quello di ieri, e la
migrazione viene letta come un giro di vite.

**6.6 — Le statistiche per validatore restano al validatore**, almeno per la
prima stagione. Il sistema le può produrre; la domanda è chi le vede. Misurare
il lavoro di volontari e mostrarlo agli altri cambia il rapporto con lo
strumento, e non in meglio.

---

## 7. Se la risposta è no

Il validatore automatico continua a funzionare e l'archivio ATC continua a
raccogliere. Le cinque discrepanze fra HQ e il validatore restano, e vale la
pena sanarle comunque. Il campo `User-Info` continua a crescere.
