# Regolamento generale dei tour — pannello admin HQ (IT)

> Estratto il 28/08/2026 da `tours.th.ivao.aero/admin/?page=touren&do=general_edit`.
> Stato nel pannello: **General Tour Rules (English)** attivo · **(3rd language) = italiano**
> attivo · **(German)** disattivato · **Validation-Info** attivo (contenuto a parte).
> ⚠️ **General Award Reporting Rules: disattivate in tutte e tre le lingue** — vedi §Rilievi.

## REGOLE E CONDIZIONI GENERALI (GR)

| # | Titolo | Contenuto (sintesi normativa, testo integrale sotto) |
|---|---|---|
| GR1 | Modalità tempo reale | 1x sim rate. Nessun'altra modalità permessa |
| GR2 | Volare online su IVAO | Volo interamente online sul network |
| GR3 | Meteo reale | Integrato o da terze parti. Meteo statico/pre-set non accettato |
| GR4 | Tratte in ordine | Nell'ordine indicato dal tour |
| GR5 | Tempi minimi al parcheggio | **3 minuti** fermi dopo la connessione, prima del push; **3 minuti** fermi all'arrivo prima di disconnettersi |
| GR6 | Disconnessione fra le tratte | Obbligatorio disconnettersi prima e dopo ogni tratta |
| GR7 | Disconnessione in volo | Involontaria ammessa fino a **15 minuti**, con orari UTC e spiegazione nei Remarks |
| GR8 | Carte a bordo | Carte adeguate per ogni tratta |
| GR9 | FPL corretto prima del decollo | ICAO, regole di volo, dati aeromobile corretti al decollo. Modifiche dopo il decollo non considerate. Equipaggiamenti e PBN corretti |
| GR10 | Rotta valida | Niente DCT / DCT GPS / VFR DCT salvo Free Route. Livelli semicircolari per ogni segmento d'aerovia. Rotta adeguata alle performance |
| GR11 | FPL validato | Validazione su NOP Eurocontrol con esito **"No Errors"**. Eurocontrol **non** verifica i semicircolari: restano a carico del pilota |
| GR12 | Alternato | Almeno un alternato reale. **ZZZZ non accettato**. ICAO non certificati appaiono come campo vuoto e non sono accettati |
| GR13 | Aeromobile adatto | Fra quelli permessi dal tour, in grado di operare in sicurezza su ogni aeroporto |
| GR14 | Velocità sotto 10.000 ft | **250 KIAS** sotto FL100 salvo autorizzazione ATC, da riportare come `High speed approved by LIXX_APP` |
| GR15 | Unicom 122.800 | Monitorare e riportare le intenzioni se non c'è ATC |
| GR16 | Controllori online | L'ATC non è necessario per la validazione, **ma se è online va contattato** attraversandone lo spazio aereo |
| GR17 | Regole individuali | Rispettare il Regolamento Individuale del Tour, pubblicato di volta in volta |

## REGOLE DEL REPORT (RR)

| # | Titolo | Contenuto |
|---|---|---|
| RR1 | Giorni per il report | Entro **7 giorni** dal volo |
| RR2 | Orari | **UTC**, e sono gli orari **effettivi di decollo e atterraggio**, non quelli di connessione/disconnessione |
| RR3 | Data e callsign | Esatti |
| RR4 | Remarks | Non riportare dati già nel piano di volo o ripetitivi. Solo i casi previsti dal regolamento o rilevanti per la validazione |
| RR5 | Procedure IFR | Per FPL IFR, Y o Z: **SID, STAR e Avvicinamento effettivamente usati**, obbligatori nei commenti del PIREP |

## Rilievi per il nuovo sistema

1. **Il regolamento degli award non esiste.** «General Award Reporting Rules» è **disattivato in
   tutte e tre le lingue**: non c'è un regolamento pubblicato dell'Online Day, degli Eventi o del
   Training/Exam Support. Le uniche regole scritte dell'OD sono dentro **due template di
   validazione** (290: fascia 21-23 locali · 396: almeno un'ora di volo o controllo), cioè in un
   messaggio al pilota, non in una norma. Eppure sull'OD ci sono **31 leg rigettate**.
   → Contraddice il principio «ogni reject agganciato a un requisito pubblicato», ed è il primo
   testo da scrivere, non da estrarre.
2. **GR4 «le tratte devono essere volate in ordine» è generale**, ma quasi tutti i tour 2026 sono
   in ordine libero. Nel nuovo modello l'ordine è una proprietà del tour (§5.2): il generale dice
   una cosa, i tour ne fanno un'altra. Va sanato scrivendo il default a livello di ruleset.
3. **GR7 = 15 minuti** di disconnessione: conferma la discrepanza già nota con i 30 del
   validatore, e con i 20/25 di Cargo e Ryanair (ADR-027).
4. **GR14 = 250 KIAS**: il numero del regolamento. Le tolleranze del validatore (260) e di HQ
   (265) sono margini di implementazione, non la regola.
5. **GR5 = 3 minuti**, e resta il rilievo di E2: la regola HQ misurata sulle prime e ultime tre
   tracce copre ~30 secondi dei 180 scritti.
6. **GR16 non è verificabile come sembra** (già noto): richiede di aver *contattato* l'ATC, non
   che l'ATC fosse online.
7. **GR11 dichiara esplicitamente** che Eurocontrol non copre i semicircolari — è la giustificazione
   scritta del perché il check 8 esiste separatamente dal check 6.
