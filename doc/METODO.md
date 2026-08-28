# Come non ricascarci

> IVAO Italy Tour System · scritto il 28 agosto 2026, dopo la revisione di F0 e F1
> Tre regole, un cancello e una domanda. Non è un manuale di stile: è la difesa
> contro **l'unico difetto che questo progetto produce davvero**.

---

## 1. Il difetto ha un nome, e non è «codice scritto male»

Il codice di F0 e F1 non è scritto male. Zero `TODO`, zero `catch` vuoti,
`TreatWarningsAsErrors` acceso, nessun commento che spiega *cosa* fa una riga,
e `ModelMatchesSchemaTests` è più di quanto abbia la media dei progetti veri.

Il difetto è un altro, ed è più difficile da vedere proprio perché il resto è
buono:

> **La prosa corre più veloce del codice.** Si scrive un commento che descrive
> un comportamento, il commento è convincente, e il comportamento non c'è. Da
> quel momento nessuno lo rilegge con sospetto — perché è scritto bene.

Non è pigrizia. È aritmetica: i nove commit di F1 valgono novemila righe, fino a
**1601 in un commit solo**. Una persona sola non rilegge criticamente milleseicento
righe appena scritte. Tutto il resto discende da qui.

---

## 2. Le prove, perché un documento di metodo senza prove è esattamente il difetto che descrive

Sette cose trovate il 28/08/2026, tutte in codice che sembrava a posto. Le prime
cinque le ha trovate un test nuovo:

| Dove | La prosa diceva | Il codice faceva |
|---|---|---|
| `TourPublisher` | «il secondo staff che approva è una persona diversa da chi ha scritto il tour» | niente: nessun confronto, `reviewed_by` mai scritta, `draft → published` in un gesto |
| `AuthoringVocabulary` | «i valori ammessi, presi dai CHECK dello schema — non reinventati qui» | quattro copie degli stessi elenchi, nessuna verifica che coincidessero |
| `SeasonPlanInterpreter` | «gli stessi due vincoli che il database impone con un CHECK» | uno dei due CHECK **non esiste**, e la regola rendeva **un contenitore impossibile da importare** |
| `LenientNumberConverters` | «ciò che non si sa leggere diventa `null`» | `"1e400"` diventava `∞`, e un array faceva **fallire l'intera deserializzazione** |
| `CLAUDE.md` | «ogni invariante nuovo si aggiunge qui, e deve fallire se lo si rompe» | nessuno lo eseguiva se non a mano, e il conto lo faceva una persona |

Le ultime tre sono state trovate **dal primo test che le guardava**. Non erano
sottili: erano invisibili perché nessuna macchina le aveva mai lette.

E poi il cancello si è acceso, e alla **prima esecuzione** ne ha trovate altre due
— che sono le più istruttive di tutte, perché non erano invisibili: erano
**verdi**.

| Dove | Sulla mia macchina | Dove il sistema vive |
|---|---|---|
| `SupportedLanguages` | «una lingua inventata viene scartata» — vero su Windows | su Linux .NET usa ICU, che una cultura inventata **la fabbrica**: `zz-QQ-nonexiste` passava. Il Plesk è Linux |
| Dodici test di integrazione | verdi, perché `airport_cache` era piena da mesi | su un database appena creato è vuota, e ogni ICAO risulta fuori catalogo |

Il difetto della cultura è il caso limite della tesi di questo documento: **il
test non era assente, era verde nel posto sbagliato**. Nessuna quantità di
riletture attente lo avrebbe trovato su Windows. Il secondo è la stessa cosa
sull'altro asse: un test che dipende da uno stato che nessuno ha messo lì
apposta non prova quello che dice di provare — prova che la tua macchina è la
tua macchina.

---

## 3. Le tre regole

Ognuna ha un esecutore. Una regola senza esecutore è, di nuovo, prosa.

### Regola 1 — Un commento che descrive un *comportamento* o ha un test, o si cancella

I commenti di questo progetto portano conoscenza guadagnata sul campo, ed è la
sua qualità migliore. Ma vanno distinti due tipi:

- **Un commento che spiega un *perché*** — «la versione è dichiarata e non
  rilevata perché AutoDetect aprirebbe una connessione all'avvio» — sta benissimo
  da solo. Non promette niente.
- **Un commento che descrive un *comportamento*** — «chi approva è una persona
  diversa», «i valori sono presi dai CHECK», «ciò che non si legge diventa null» —
  è una **promessa**. Vuole un test che porti il suo nome, oppure va tolto.

Il segnale è la grammatica: verbo al presente indicativo con il sistema come
soggetto. «Il sistema rifiuta», «i valori sono», «l'importazione non cancella
mai». Ogni volta che si scrive una frase così, la domanda successiva è: *dov'è il
test che si chiama come questa frase?*

**Esecutore**: nessuna macchina. È l'unica regola che resta a chi scrive — e per
questo è la prima.

### Regola 2 — Se lo stesso valore vive in due posti, una macchina deve confrontarli

Quattro copie di `completion_mode` non sono un problema di eleganza: sono un
disallineamento che aspetta. Il rimedio non è togliere le copie — a volte servono
davvero — ma **rendere rumorosa la divergenza**.

Il repository ha già tre esempi di questa tecnica, e vanno imitati invece che
reinventati:

| Test | Confronta |
|---|---|
| `ModelMatchesSchemaTests` | il modello EF e le colonne vere, nei due versi |
| `VocabularyMatchesSchemaTests` | gli elenchi del codice e i `CHECK … IN (…)` del server |
| `Regole11bisTests` | l'interprete del file e il controllo di pubblicazione, sulla stessa violazione |

**Esecutore**: i test stessi, in CI.

### Regola 3 — Il commit dev'essere piccolo abbastanza da rileggerlo davvero

Non è cerimonia, è la causa meccanica di tutto il resto. In pratica: **il test
prima**, così il commit che aggiunge comportamento resta corto e il commit che
aggiunge la prova si legge da solo.

Un ordine di grandezza utile: se il `git diff --stat` di quello che sta per
entrare supera le **trecento righe di codice nuovo**, non lo si sta rileggendo,
lo si sta guardando.

**Esecutore**: nessuno. Ma il diff lo si vede, ed è un numero.

---

## 4. Il cancello

Le quattro abitudini di `CLAUDE.md` erano riti manuali. Un rito, con centocinquanta
ore l'anno di esercizio su una persona sola, prima o poi si salta. Ora sono in
[`.github/workflows/ci.yml`](../.github/workflows/ci.yml), e sono tre passi:

1. lo **schema si carica** su MariaDB 11.4 — la versione del Plesk, non «una recente»;
2. le **40 violazioni** le respinge il server, e sono ancora 40
   ([`db/prova-invarianti.sh`](../db/prova-invarianti.sh), che gira anche in locale);
3. il codice **compila senza un warning** e **tutti i test passano**.

Due note che valgono quanto i tre passi:

- **`prova-invarianti.sh` conta un numero atteso, non un minimo.** Se scende, un
  vincolo che il server imponeva non lo impone più. Se sale, qualcuno ha aggiunto
  un caso senza dichiararlo. Entrambe sono notizie.
- **I test di integrazione non girano in parallelo.** Parlano tutti con la stessa
  MariaDB e andavano in deadlock a intermittenza. «A intermittenza» è la parola
  che rende inutile una suite: un rosso che si spegne rilanciando insegna a
  rilanciare, non a guardare.

---

## 5. La domanda di fine fase

Non c'è un revisore. Al suo posto, una domanda sola, da farsi quando una fase si
chiude e prima di dichiararla fatta:

> **Che cosa, in quello che ho appena scritto, è vero solo perché è scritto?**

Si cerca in quattro posti, che sono i quattro dove il difetto si è già presentato:

1. **Colonne mai scritte.** `grep` del nome della colonna in `src/`: se compare
   solo nell'entità e nella configurazione EF, nessuno la valorizza.
   *(È così che è saltata fuori `reviewed_by`.)*
2. **Elenchi di valori che non hanno un confronto.** Ogni nuovo `IN (…)` nello
   schema vuole una riga in `VocabularyMatchesSchemaTests`.
3. **Codice nato da una trappola.** Ogni volta che una mezza giornata si è persa
   su un comportamento imprevisto — l'API che risponde diversa, il nonce, Pomelo —
   la lezione è finita in un ADR e in un commento. **La prosa non fallisce.**
   Quel codice è quello che vuole il test più corto e più prezioso.
4. **La prosa in indicativo presente.** Vedi Regola 1.

---

## 6. Che cosa questo documento non è

Non è un invito a scrivere meno commenti: i commenti di questo progetto sono la
sua memoria, e senza di loro fra due anni non si capirebbe più perché il nonce è
spento. È un invito a **separare le due cose che stanno nella stessa riga**: il
perché, che vive di prosa, e il comportamento, che vive di test.

E non è una lista di controllo da spuntare a ogni commit. È tre regole, tre passi
di CI e una domanda all'anno — cioè quello che una persona sola può davvero
sostenere. Un metodo più severo di così non verrebbe seguito, e un metodo che non
si segue è esattamente il tipo di cosa che questo documento esiste per evitare.

---

## Dove guardare per prima cosa in F2

F2 è dove il difetto smette di essere teorico. PIREP, coda, lease, dossier
disciplinare: un commento che promette un'imparzialità che il codice non impone,
lì, diventa un pilota rigettato da chi non poteva rigettarlo.

Qui però il progetto è già coperto meglio che sui tour, ed è istruttivo capire
perché. Il divieto di autovalidazione **è nello schema** e non nell'applicazione
(`assigned_to_vid <> pilot_vid`, provato in `invarianti.test.sql`, casi 26-28):
è la prima abitudine di `CLAUDE.md` — *se il server può rifiutarlo, lo rifiuta il
server* — ed è esattamente la ragione per cui su `TourPublisher`, dove la stessa
regola viveva **solo in un commento**, è rimasta finta per settimane. Un vincolo
nel database non può diventare prosa. Un commento sì.

Le due cose da fare in F2, quindi, non sono «implementare la regola» ma:

1. **non scoprirla schiantandosi**. La coda deve *nascondere* al validatore i
   propri PIREP; se ci arriva e prende un errore 4025, la regola c'è ma
   l'esperienza è rotta — ed è lo stesso motivo per cui la schermata di
   pubblicazione nasconde il pulsante ([ADR-033](./ADR.md)).
2. **non aggirarla senza accorgersene**. Ogni percorso nuovo che decide un PIREP
   — override dell'Online Day, riapertura, rettifica di B2 — deve passare per le
   stesse colonne, o il vincolo guarda da un'altra parte mentre la decisione
   entra da una porta che non conosce.
