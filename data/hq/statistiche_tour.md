# Numeri veri dei tour italiani — pannello HQ

> Estratti il 28/08/2026 da `?page=touren` (Tour overview) e `?page=touren&do=tour_edit`.
> **È il numero chiesto alla direzione con la §6.3 della proposta** (ADR-031).
> I totali sono cumulativi sulla vita di ciascun tour: i tour «2026» sono partiti a gennaio,
> quindi coprono **otto mesi**.

## Tour attivi

| ID | Tour | Leg del tour | Piloti | Riportate | Accettate | Rigettate | Da modificare | In attesa | Max leg/giorno | Attesa media (min) |
|---|---|---|---|---|---|---|---|---|---|---|
| 3469 | Ryanair Summer 2026 | 20 | 32 | 476 | 460 | 9 | 0 | 7 | 2 | 2.700 |
| 3249 | Bizjet 2026 | 26 | 10 | 101 | 92 | 7 | 0 | 2 | 3 | 3.068 |
| 3247 | Turboprop 2026 | 32 | 32 | 404 | 370 | 22 | 0 | 12 | 3 | 12.076 |
| 3208 | Vintage Jet 2026 - Itavia | 34 | 4 | 41 | 40 | 1 | 0 | 0 | 4 | 5.210 |
| 3204 | Lufthansa Group 2026 | 32 | 47 | 890 | 851 | 27 | 2 | 10 | 4 | 4.801 |
| 3203 | Cargo 2026 | 32 | 32 | 648 | 619 | 21 | 0 | 8 | 3 | 6.077 |
| 3202 | Dangerous Airports 2026 | 30 | 55 | 729 | 642 | **82** | 0 | 5 | 3 | 9.450 |
| 3193 | VFR 2026 | 24 | 57 | 699 | 630 | 59 | 0 | 10 | 3 | 7.772 |
| 3192 | Airline 2026 - NEOS | 28 | 19 | 219 | 207 | 11 | 0 | 1 | 4 | 5.500 |
| 3183 | IFR 2026 | 28 | 61 | 1.097 | 1.047 | 36 | 0 | 14 | 3 | 6.020 |
| 3178 | Airline 2026 - Volotea | 28 | 57 | 1.042 | 972 | 61 | 0 | 9 | 4 | 5.656 |
| 2840 | Long Haul ITA 2025/2026 | 25 | 22 | 219 | 208 | 6 | 0 | 5 | 3 | 6.601 |
| 1859 | Newbie Tour | 7 | 46 | 206 | 178 | 28 | 0 | 0 | 2 | 9.670 |
| 417 | SO EDUCATIONAL | 14 | 33 | 204 | 197 | 7 | 0 | 0 | *unlimited* | 19.523 |
| | **Totale tour** | | | **6.975** | 6.513 | **377** | 2 | 83 | | |

## Reporting per altri award

| Award | «Leg» | Utenti | Riportate | Accettate | Rigettate | In attesa | Attesa media (min) |
|---|---|---|---|---|---|---|---|
| Online Day 2026/2027 | 60 | 168 | 1.308 | 1.275 | 31 | 2 | 11.765 |
| Eventi (ATC) | 50 | 87 | 431 | 377 | 54 | 0 | 5.436 |
| Eventi (PILOT) | 60 | 428 | 1.422 | 1.252 | 170 | 0 | 5.810 |
| Training/Exam Support | 80 | 260 | 3.511 | 3.387 | 115 | 9 | 4.058 |
| | | | **6.672** | 6.291 | **370** | 11 | |

## Tour inattivi (storico)
SO Fighter Jets 73 · SO Warbirds 22 · SO Helicopters 84 · SO IFR Transport 91 → **270**

---

# Cosa dicono questi numeri

**Il carico reale.** In otto mesi del 2026: **6.975 leg di tour + 6.672 report di award =
13.647 validazioni**. Proiettato sull'anno: **~10.500 leg di tour** e **~10.000 report di award**,
cioè **circa 20.000 validazioni l'anno**.

→ La stima della proposta (10.000-24.000 leg/anno, 830-2.000 ore) **regge**, ed è centrata:
a 5 minuti l'una sono **~1.700 ore l'anno** distribuite su sette validatori — 4,7 ore a settimana
ciascuno. Il §1 della proposta si può ora riscrivere con un numero misurato invece che stimato.

**Il tasso di rigetto è più basso del previsto**: 377 su 6.975 = **5,4%** sui tour, 370 su 6.672
= **5,5%** sugli award. Il *Dangerous Airports* da solo fa **82 rigetti su 729 (11,2%)** e il
*VFR* 59 su 699 (8,4%): sono i due tour dove la validazione automatica rende di più.

**L'attesa è il problema che nessuno ha mai misurato.** «Average validation time» è la latenza,
non il lavoro: va da **45 ore** (Ryanair) a **8,4 giorni** (Turboprop) fino a **13,6 giorni**
(SO Educational). La media pesata sui tour attivi è intorno ai **cinque giorni**. È il numero che
il pilota sente, ed è quello che la coda con lease e il rapporto automatico attaccano per primi.

**`to be modified` non si usa**: 2 casi su 6.975. Lo stato esiste ma è morto — utile saperlo
prima di progettarci sopra una schermata.

**Il tetto giornaliero oggi è solo per tour**, e vale 2, 3, 4 o *unlimited*. Con quattordici tour
attivi un pilota può legittimamente riportare **decine di leg in un giorno**: non esiste alcun
tetto complessivo di divisione. È la conferma sul campo del rilievo di ADR-023 — e la stessa
ragione per cui i tetti per subtour (ADR-032) vanno guardati con attenzione.
