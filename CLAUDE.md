# Tour System IVAO Italy — orientamento

Sistema **ufficiale della divisione italiana** per i tour, l'Online Day, gli eventi e gli award.
Sostituisce l'uso del back-office di HQ (`tours.th.ivao.aero`) per i tour divisionali.
Gira su `tours.it.ivao.aero`, **.NET 10 + Blazor Server + EF Core + MariaDB 11.4** sul Plesk
della divisione. Proposta **approvata dalla direzione il 28/08/2026**. Non c'è ancora codice.

## Dove sta la verità

| File | Che cos'è | Regola |
|---|---|---|
| `db/schema.sql` | **Lo schema.** 71 tabelle, eseguibile e verificato | Se diverge dalla prosa, **vince il file**: è l'unico dei due che il server sa rifiutare |
| `db/invarianti.test.sql` | 40 violazioni che il server respinge, 85 casi che passano | Ogni invariante nuovo si aggiunge qui, e deve **fallire** se lo si rompe |
| `doc/ADR.md` | **44 decisioni**, con il perché e cosa le rimetterebbe in discussione | Si legge prima di cambiare idea su qualcosa |
| `doc/ARCHITETTURA.md` | Il progetto tecnico (166 KB) | Non si dà da leggere a nessuno; si consulta per sezione |
| `doc/PROPOSTA.md` | Le 5 pagine per la direzione | È il contratto: dice cosa abbiamo promesso |
| `doc/REGOLAMENTO_OD.md` | Regolamento dell'Online Day, IT/EN | Bozza per il FOD |
| `doc/RULESET_PROPOSTA_IT.md` | Le regole GR/RR/IR e le 15 decisioni sui valori | |
| `data/hq/` | Estrazione dal pannello HQ del 28/08 | I numeri veri, 18 regolamenti, 12 template |
| `authoring/` | Modello XLSX della stagione 2027 + generatore | Il formato di scambio con i tour manager |

## Come si lavora qui — quattro abitudini che il progetto si è dato

1. **Se il server può rifiutarlo, lo rifiuta il server.** Non controlli applicativi dove un
   CHECK o una FK composita bastano. Lo schema usa spesso colonne generate STORED per le unicità
   parziali, e FK composite verso `(id, colonna)` per vincolare una riga a un *tipo* di riga
   padre. ⚠️ Una colonna generata **non può riferire una `AUTO_INCREMENT`** (`ERROR 1901`).
2. **I numeri del regolamento sono parametri, non costanti** (ADR-027) — con un default di
   divisione, sovrascrivibile dal tour, e **da pubblicare** quando si scosta.
3. **Ogni decisione va nell'ADR con il perché**, comprese quelle di non fare qualcosa. Il
   documento è già stato rifatto una volta perché accresceva e non toglieva mai: **ogni aggiunta
   ne sposti un'altra**.
4. **Provare, non supporre.** Sei verifiche sul campo hanno ribaltato tre scelte di progetto.
   Lo schema si carica su MariaDB vera prima di dire che funziona.

## Le otto regole che il database NON impone
Stanno in `ARCHITETTURA.md` §11bis e vivono nel **workflow di pubblicazione**. Sono l'elenco più
facile da dimenticare del progetto, e ognuna produce dati coerenti per il database e sbagliati
per le persone.

## Da dove si comincia

**F0 — Fondamenta (2-3 settimane).** Soluzione .NET, EF Core sullo schema esistente, login IVAO
OIDC (authorization code + PKCE, discovery su `api.ivao.aero/.well-known/openid-configuration`),
**ruoli derivati dalle cariche IVAO**, configurazione di divisione, i18n con inglese obbligatorio,
audit, client API IVAO, cache aeroporti, deploy.
Più l'**ingestione dell'archivio ATC** da `atc.it.ivao.aero`, dove il poller va online il
1° settembre 2026.

Poi: F1 authoring (import XLSX, **niente griglia**) · F2 PIREP e coda · F3 validazione livello A ·
F4 portale e Online Day · F5 eventi e award · F6 consolidamento · F7 Discord (webhook) ·
F8 Pilot Life (rinviata).

**Prima del seed di F1**, lavoro sui dati: flotte da prosa a codici ICAO, quattro regolamenti e
quattro template da tradurre, `FL660` da decidere, GR4 da riscrivere come default.

## Cosa NON riproporre
Sono state valutate e respinte: **pre-check del piano prima del volo** (fuori perimetro),
**modulo di contestazione nel portale** (si contesta per mail, ADR-034), **Discord
bidirezionale** (solo webhook in uscita, ADR-040), **prova di ripristino del backup**,
**griglia di editing delle leg** (ADR-028), gamification e classifiche pubbliche.

## Due cose da tenere a mente sul contesto
- Il progetto è **mille ore su una persona sola**, con ~150 ore l'anno di esercizio. Il rischio
  non è tecnico, è di tenuta: le funzioni nuove si aggiungono dopo che il sistema fa il lavoro
  per cui è stato approvato.
- **Il container e il PC non raggiungono `api.ivao.aero` né `tours.th.ivao.aero`.** Ci si arriva
  solo dal browser dell'utente. Il Plesk della divisione invece sì, via API **v2**.
