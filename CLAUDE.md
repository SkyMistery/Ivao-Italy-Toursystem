# Tour System IVAO Italy — orientamento

Sistema **ufficiale della divisione italiana** per i tour, l'Online Day, gli eventi e gli award.
Sostituisce l'uso del back-office di HQ (`tours.th.ivao.aero`) per i tour divisionali.
Gira su `tours.it.ivao.aero`, **.NET 10 + Blazor Server + EF Core + MariaDB 11.4** sul Plesk
della divisione. Proposta **approvata dalla direzione il 28/08/2026**.

**A che punto siamo:** F0 completa tranne il deploy, F1 completa. 121 test verdi.
Il repository è sotto git dal 28/08/2026.

## Dove sta la verità

| File | Che cos'è | Regola |
|---|---|---|
| `db/schema.sql` | **Lo schema.** 72 tabelle, 102 FK, 213 indici, 88 CHECK, 8 colonne generate | Se diverge dalla prosa, **vince il file**: è l'unico dei due che il server sa rifiutare |
| `db/evoluzioni/` | Script numerati per i database già creati | Ogni modifica allo schema ne aggiunge uno, **e** aggiorna `schema.sql` |
| `db/invarianti.test.sql` | 40 violazioni che il server respinge | Ogni invariante nuovo si aggiunge qui, e deve **fallire** se lo si rompe |
| `doc/ADR.md` | **51 decisioni**, con il perché e cosa le rimetterebbe in discussione | Si legge prima di cambiare idea su qualcosa |
| `doc/ARCHITETTURA.md` | Il progetto tecnico (176 KB) | Non si dà da leggere a nessuno; si consulta per sezione |
| `doc/VERIFICHE.md` | Otto misure sul campo, con il metodo per rifarle | Le misure vanno qui, non nell'ADR |
| `doc/PROPOSTA.md` | Le 5 pagine per la direzione | È il contratto: dice cosa abbiamo promesso |
| `doc/RULESET_PROPOSTA_IT.md` · `doc/REGOLAMENTO_OD.md` | Regole GR/RR/IR · regolamento OD | |
| `data/hq/` | Estrazione dal pannello HQ del 28/08 | I numeri veri, 18 regolamenti, 12 template |
| `authoring/` | Modello XLSX 2027 + generatore Python | Il formato di scambio con i tour manager (ADR-026, ADR-050) |

## Dove sta il codice

```
IvaoTourSystem.slnx
├── src/TourSystem.Domain/          entità, mappate a mano sullo schema (niente migrazioni EF)
├── src/TourSystem.Application/     casi d'uso, interprete del file di stagione, GCD, ruoli, i18n
├── src/TourSystem.Validation/      motore livello A — vuoto, arriva con F3
├── src/TourSystem.Infrastructure/  EF Core, client API IVAO, import/export, audit
├── src/TourSystem.Web/             Blazor Web App: login OIDC, back-office staff
├── src/TourSystem.Contracts/       DTO del contratto agent — vuoto, arriva con F3b
└── tests/                          51 unitari + 70 di integrazione su MariaDB vera
```

**Cosa funziona già:** login IVAO con i ruoli derivati dalle cariche · audit · i18n IT/EN ·
catalogo aeroporti e piste · importazione XLSX con anteprima delle differenze · form di modifica
della leg · clonazione della stagione · workflow di pubblicazione con i controlli di §11bis.

## Come si fa girare

```bash
docker compose up -d                                    # MariaDB 11.4, porta 3307
dotnet run --project "src/TourSystem.Web" --urls "https://localhost:7009"
dotnet test tests/TourSystem.UnitTests/TourSystem.UnitTests.csproj
dotnet test tests/TourSystem.IntegrationTests/TourSystem.IntegrationTests.csproj   # vuole il container
```

Le credenziali IVAO stanno in `dotnet user-secrets` sul progetto Web (`Ivao:ClientId`,
`Ivao:ClientSecret`), **mai nel repository**. Quelle attuali sono temporanee e vanno sostituite.
I due test che parlano con l'API vera si saltano da soli se in ambiente mancano
`TOURSYSTEM_IVAO_CLIENT_ID` e `TOURSYSTEM_IVAO_CLIENT_SECRET`.

## Come si lavora qui — quattro abitudini che il progetto si è dato

1. **Se il server può rifiutarlo, lo rifiuta il server.** Non controlli applicativi dove un
   CHECK o una FK composita bastano. Lo schema usa spesso colonne generate STORED per le unicità
   parziali, e FK composite verso `(id, colonna)` per vincolare una riga a un *tipo* di riga
   padre. ⚠️ Una colonna generata **non può riferire una `AUTO_INCREMENT`** (`ERROR 1901`).
2. **I numeri del regolamento sono parametri, non costanti** (ADR-027) — con un default di
   divisione, sovrascrivibile dal tour, e **da pubblicare** quando si scosta.
3. **Ogni decisione va nell'ADR con il perché**, comprese quelle di non fare qualcosa. Il
   documento è già stato rifatto una volta perché accresceva e non toglieva mai: **ogni aggiunta
   ne sposti un'altra**. ⚠️ *Debito aperto: sette schede aggiunte (045-051) senza toglierne
   nessuna.*
4. **Provare, non supporre.** Otto verifiche sul campo hanno ribaltato tre scelte di
   progetto. Lo schema si carica su MariaDB vera prima di dire che funziona, e il codice che
   parla con IVAO si prova contro IVAO.

## Le otto regole che il database NON impone

Stanno in `ARCHITETTURA.md` §11bis. **Sono implementate** in
`SeasonPlanInterpreter` (import) e `TourPublicationChecker` (pubblicazione): le regole 1, 2, 3, 5
e 7 bloccano, la 8 non è verificabile e si mostra come elenco dei parametri scostati.
Le 4 e 6 restano da fare, e riguardano l'archiviazione delle stagioni e le attività (F4).

## Trappole trovate sul campo — costano mezza giornata a riscoprirle

- **L'API IVAO non risponde uguale due volte.** Gli stessi campi tornano `null` in una chiamata
  e `""` in quella dopo: ogni numero opzionale passa da convertitori tolleranti (ADR-049).
- **Il nonce OIDC non sopravvive.** Il codice di autorizzazione è un JWT che non lo trasporta:
  la validazione va disattivata, PKCE resta (ADR-046).
- **Pomelo è fermo a EF Core 9.** Lo stack EF è pinnato a 9.x su runtime .NET 10 (ADR-045).
- **Un `DbCommand` scritto a mano non entra nella transazione di EF.** MySqlConnector lo rifiuta:
  va passata esplicitamente a ogni comando.
- **In Blazor Server un servizio *scoped* vive quanto il circuito**, cioè ore. Le pagine aprono
  uno scope per operazione, mai iniettano un `DbContext`.
- **Nel file di stagione, una riga che comincia con `#` è un commento** — esempi e note. Senza
  quella convenzione il modello vuoto produceva ventiquattro tour fatti di note.

## Che cosa manca

**Per chiudere F0:** il **deploy** su `tours.it.ivao.aero`. Non ancora possibile.

**Prima del seed di F1**, lavoro sui dati: flotte da prosa a codici ICAO, quattro regolamenti e
quattro template da tradurre, `FL660` da decidere, GR4 da riscrivere come default.

**Poi:** F2 PIREP e coda · F3 validazione livello A · F4 portale e Online Day · F5 eventi e
award · F6 consolidamento · F7 Discord (webhook) · F8 Pilot Life (rinviata).
Fuori fase e **prima di tutto**: il poller ATC su `atc.it.ivao.aero` (ADR-029), in produzione
entro novembre 2026.

**Debiti minori:** i token di Atmosphere non sono ancora integrati (serve una pipeline che non
li forki nel repository, ADR-005); il CSS è dichiaratamente di servizio; la tabella `pirep` non
è mappata e i due punti che la interrogano usano SQL diretto, in attesa di F2.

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
