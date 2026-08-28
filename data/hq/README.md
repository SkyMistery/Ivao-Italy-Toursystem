# Estrazione dal pannello HQ — 28 agosto 2026

Quattro file, estratti dal pannello admin di `tours.th.ivao.aero` prima di F1.
Sono **le regole che i piloti italiani hanno vissuto finora**: l'unica parte del
progetto che non si può dedurre da nient'altro. La decisione di estrarle invece di
ricostruirle a memoria è in [ADR-031](../../doc/ADR.md).

| File | Cosa contiene |
|---|---|
| `statistiche_tour.md` | I numeri veri, tour per tour: ~20.000 validazioni l'anno, ~1.700 ore |
| `general_tour_rules.md` | GR1-GR17 e RR1-RR5 |
| `tour_rules_individuali.md` | **18 regolamenti**: quattordici tour attivi più quattro Special Ops inattivi |
| `validation_comments.md` | I **12 template** di validazione attivi, più uno disattivato |

I regolamenti attesi erano 11 e i tour manager ne ricordavano quattordici: sono 18.
È il primo motivo per cui l'estrazione andava fatta e non ricostruita.

---

## Cinque cose che l'estrazione ha trovato, e che nessuno si aspettava

Non sono decisioni: sono **fatti sui dati**, e stanno qui accanto ai dati che
descrivono. Il lavoro che ne discende è tracciato in `CLAUDE.md`, sotto «Che cosa
manca».

**1. Il regolamento dell'Online Day non esiste.** «General Award Reporting Rules»
è **disattivato in tutte e tre le lingue**. Le uniche regole scritte dell'OD
stanno dentro due *template di validazione* (290 e 396) — cioè in un messaggio al
pilota, non in una norma — mentre sull'OD ci sono **31 leg rigettate**.
→ Scritto il 28/08/2026: [`REGOLAMENTO_OD.md`](../../doc/REGOLAMENTO_OD.md),
OD1-OD12 in italiano e inglese. È una **bozza per il FOD**: tre scelte sono
dell'autore e vanno confermate (un punto per occorrenza; trenta giorni per
contestare; il Regolamento Generale dei Tour non si applica), e due cose vanno
fornite — le soglie di punti del ciclo e l'indirizzo a cui si contesta.

**2. Il regolamento pubblicato e la configurazione divergono in due punti.**
È la conferma empirica di [ADR-027](../../doc/ADR.md), e lì è registrata.

**3. `FL660` come quota massima su undici tour su quattordici è una regola vuota:**
nessun aeromobile di quei tour ci arriva. Va sostituita con un valore vero o tolta.

**4. Una regola che il modello non sa esprimere.** La *lista nera* di callsign del
Vintage Jet Tour — quattro voli Itavia con incidenti mortali, vietati su IVAO.
`leg_callsign_rule` esprimeva il permesso, non il divieto.
→ Risolto nello schema: `mode IN ('allow','deny')` su `leg_callsign_rule` e
`tour_callsign_rule`.

**5. `to be modified` è di fatto morto:** 2 casi su 6.975. È il terzo esito della
validazione, ed è quello che nessuno usa — vedi il rilievo B1 di
[`REVISIONE.md`](../../doc/REVISIONE.md), che chiede come se ne esce.
