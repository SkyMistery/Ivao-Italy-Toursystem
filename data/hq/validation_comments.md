# Template di validazione — pannello admin HQ (IT)

> Estratti il 28/08/2026 da `tours.th.ivao.aero/admin/?page=touren&do=valitexte`.
> Sono la formulazione **già collaudata** dei messaggi al pilota: diventano i testi IT/EN dei
> reason code del nuovo sistema senza riscriverli (ADR-031).
> 12 attivi + 1 disattivato.

## Attivi

| ID | Nome | Italiano | English |
|---|---|---|---|
| 30 | Speed | Ciao, non hai rispettato il limite di velocità di 250kts sotto FL100. | Hello, you have infringed the 250kts speed limit below FL100. |
| 124 | to be modified | Rimanda il pirep con i dati corretti (verifica callsign, orari, data). | Send back this pirep with correct data (check callsign, times, date). |
| 132 | 3 minutes | Ciao, ricorda che per un corretto tracciamento del volo è necessario restare al parcheggio per almeno 3 minuti prima del decollo e dopo l'atterraggio (vedi regolamento). | Hi, please remind that we require you to remain at the stand for at least 3 minutes before taxing for departure and after the arrival (see our tour rules). |
| 270 | SID/STAR Germany | In Germania SID e STAR per i loro aeroporti devono essere pre-pianificate ed inserite nel piano di volo come richiesto nel loro AIP. | *(solo IT)* |
| 277 | EVENTI - Assenza Titolo evento nel pirep | Ciao, prossimi pirep ricorda di inserire nei commenti il riferimento al nome dell'evento a cui hai partecipato, grazie. | *(solo IT)* |
| 280 | Validazione IFPS (primo messaggio) | Ciao, come ogni tour IFR di divisione viene richiesto (come da regolamento) un piano di volo valido, completo e validato su Eurocontrol (senza alcun errore come risultato). | Hello, your flight plan results to have NOT been properly validated onto Eurocontrol (NOP Portal). See our tour rules for all IFR flights. |
| 290 | OD - Fuori Fascia Oraria | Gli OnlineDay hanno un orario indicato: dalle 21 locali alle 23 locali. Per il conteggio dei punti questi orari vanno rispettati per decollare e/o atterrare negli aeroporti dell'evento. | OnlineDay have an exact time frame (21 to 23 local time). To be entitled to collect the points you shall land/take off within such time frame. |
| 297 | Mancanza REG/ | Quando voli con un callsign che differisce dalle marche/registrazione del velivolo, queste vanno obbligatoriamente inserite nel campo 18 con la dicitura REG/xxx. | When you fly with a callsign which does NOT correspond to the aircraft registration you shall declare this registration in the 18th field of the fpl with the standard format "REG/xxxx". |
| 367 | Supporto Training/Esami | Complimenti, hai appena raggiunto il livello XXXXX per il supporto ai nostri training ed esami. | *(solo IT)* |
| 396 | OD - Ora minima di volo | Viene sempre richiesta almeno 1 (UNA) ora di volo/controllo effettiva per il punto OnlineDay. | Is always mandatory to perform at least 1 (ONE) hour of flight time for the OnlineDay point. |
| 472 | Procedure | Ciao, presta attenzione al regolamento: RR5. Obbligo di riporto delle procedure IFR. Per tutti i voli con piano di volo IFR, Y o Z, il pilota è tenuto a indicare obbligatoriamente le procedure (SID, STAR e Avvicinamento) effettivamente utilizzate per la parte IFR del volo nei commenti del PIREP. | Hello, please pay attention to the rules: RR5. Requirement to report IFR procedures. For all flights filed under an IFR, Y, or Z flight plan, the pilot is required to report the procedures (SID, STAR, and Approach) actually used for the IFR portion of the flight. |
| 475 | LCY Steep Approach | Ciao, l'aeromobile che hai utilizzato non è certificato "Steep Approach", per questa leg è richiesto l'utilizzo di un aeromobile adatto poichè London City ha un Glide Slope di 5.5 Gradi. | Hello, the aircraft you used is not certified for "Steep Approach." For this leg, a suitable aircraft is required because London City has a 5.5 degree glide slope. |

## Disattivati

| ID | Nome | Italiano |
|---|---|---|
| 314 | Chiusura Tour | Avviso: questo tour si concluderà il 31 Dicembre (come indicato nella home del tour ed in ogni tratta). Pertanto lo stesso dovrà essere completato con tutti i voli e pirep inviati entro il 31 Dicembre. Non è possibile proseguirlo dal 1 Gennaio. |

## Note per la mappatura sui reason code

- **Quattro non hanno il testo inglese** (270, 277, 367, 314). Nel nuovo sistema l'inglese è
  obbligatorio e non disattivabile: vanno tradotti.
- **124 «to be modified» non è un motivo, è uno stato**: nel nuovo sistema corrisponde alla
  transizione `to_modify`, non a un reason code.
- **367 contiene un segnaposto (`XXXXX`) compilato a mano**: nel nuovo sistema è un parametro
  del testo, non una stringa da riscrivere ogni volta.
- **290 e 396 sono le due regole dell'Online Day** già scritte al pilota: fascia 21-23 locali,
  almeno un'ora di volo o controllo. Coincidono con ADR-035.
- **472 cita esplicitamente RR5**: è il modello di come un reason code va agganciato a un
  requisito pubblicato.
