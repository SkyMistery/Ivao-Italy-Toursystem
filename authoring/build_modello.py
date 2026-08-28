from openpyxl import Workbook
from openpyxl.styles import Font, PatternFill, Alignment, Border, Side
from openpyxl.worksheet.datavalidation import DataValidation
from openpyxl.utils import get_column_letter
from openpyxl.comments import Comment

FONT = "Arial"
H_FILL = PatternFill("solid", fgColor="0D2C99")          # atmos-700 di Atmosphere
H_FONT = Font(name=FONT, bold=True, color="FFFFFF", size=10)
IN_FILL = PatternFill("solid", fgColor="FFF7CC")         # celle da compilare
EX_FONT = Font(name=FONT, italic=True, color="606282", size=10)
BODY    = Font(name=FONT, size=10)
TITLE   = Font(name=FONT, bold=True, size=13, color="0D2C99")
NOTE    = Font(name=FONT, size=9, color="606282")
THIN    = Side(style="thin", color="D2D3E0")
BOX     = Border(left=THIN, right=THIN, top=THIN, bottom=THIN)

wb = Workbook()

def sheet(name, title, intro, headers, widths, example, notes=None):
    ws = wb.create_sheet(name)
    ws["A1"] = title; ws["A1"].font = TITLE
    ws["A2"] = intro; ws["A2"].font = NOTE
    r = 4
    for c, h in enumerate(headers, 1):
        cell = ws.cell(row=r, column=c, value=h)
        cell.font = H_FONT; cell.fill = H_FILL; cell.border = BOX
        cell.alignment = Alignment(vertical="center", wrap_text=True)
    ws.row_dimensions[r].height = 30
    for c, v in enumerate(example, 1):
        cell = ws.cell(row=r+1, column=c, value=v)
        cell.font = EX_FONT; cell.border = BOX
    for rr in range(r+2, r+2+40):
        for c in range(1, len(headers)+1):
            cell = ws.cell(row=rr, column=c)
            cell.fill = IN_FILL; cell.border = BOX; cell.font = BODY
    for c, w in enumerate(widths, 1):
        ws.column_dimensions[get_column_letter(c)].width = w
    ws.freeze_panes = ws.cell(row=r+1, column=1)
    if notes:
        for i, n in enumerate(notes):
            cell = ws.cell(row=r+2+42+i, column=1, value=n)
            cell.font = NOTE
    return ws, r

def dv(ws, col, first, last, values, prompt):
    d = DataValidation(type="list", formula1='"%s"' % ",".join(values),
                       allow_blank=True, showDropDown=False)
    d.prompt = prompt; d.promptTitle = "Valori ammessi"
    ws.add_data_validation(d)
    d.add(f"{col}{first}:{col}{last}")

# ── Istruzioni ───────────────────────────────────────────────────────────────
ws = wb.active; ws.title = "Istruzioni"
ws["A1"] = "Stagione 2027 — modello di compilazione"; ws["A1"].font = Font(name=FONT, bold=True, size=16, color="0D2C99")
righe = [
 "",
 "Questo file è il formato di scambio fra chi scrive i tour e l'importatore del Tour System.",
 "Compila i fogli nell'ordine in cui sono: Stagione → Tour → Leg → (facoltativi) Rotazioni, Manovre, Regole.",
 "",
 "COME LEGGERLO",
 "   · la riga in corsivo grigio sotto l'intestazione è un ESEMPIO: non cancellarla, l'importatore la salta.",
 "   · le celle su fondo giallo sono quelle da compilare.",
 "   · le colonne con l'elenco a discesa accettano solo i valori indicati.",
 "   · una colonna lasciata vuota significa «usa il valore di default», mai «zero».",
 "",
 "REGOLE DI COMPILAZIONE",
 "   · tour_slug è la chiave che lega i fogli fra loro: scrivilo identico ovunque (minuscolo, senza spazi).",
 "   · gli ICAO sono a 4 lettere maiuscole. L'importatore rifiuta un aeroporto che non esiste.",
 "   · le date sono ISO: 2027-03-15. Gli orari sono UTC.",
 "   · gli elenchi dentro una cella si separano con la virgola: A32N,B738,E195",
 "",
 "COSA CONTROLLA L'IMPORTATORE, RIGA PER RIGA",
 "   · l'ICAO esiste davvero (contro il database aeroporti)",
 "   · la distanza della tratta, calcolata e riempita da lui: non scriverla",
 "   · se il tour è «linked», che l'arrivo di ogni leg sia la partenza della successiva",
 "   · se il tour usa le rotazioni e ha degli hub, che ogni rotazione parta da un hub e ci torni",
 "   · che non ci siano numeri di leg duplicati, né finestre fuori dal periodo del tour",
 "   · che i tipi di aeromobile esistano",
 "",
 "Gli errori arrivano con il numero di riga: si correggono qui e si ricarica. Non serve avere tutto",
 "giusto al primo colpo — il file è la bozza di lavoro, non un modulo da consegnare.",
 "",
 "DOMANDE APERTE, da decidere prima di pubblicare (non bloccano la compilazione)",
 "   · severità di default per motivo di reject",
 "   · soglie e award del ciclo Online Day 2026-2027",
 "   · le cinque discrepanze numeriche fra il regolamento HQ e il validatore (vedi RULESET_PROPOSTA_IT.md)",
]
for i, t in enumerate(righe, start=2):
    c = ws.cell(row=i, column=1, value=t)
    c.font = Font(name=FONT, bold=t.isupper() and len(t) > 3, size=10,
                  color="0D2C99" if (t.isupper() and len(t) > 3) else "21212E")
ws.column_dimensions["A"].width = 110

# ── Stagione ─────────────────────────────────────────────────────────────────
ws2 = wb.create_sheet("Stagione")
ws2["A1"] = "Stagione"; ws2["A1"].font = TITLE
ws2["A2"] = "Una sola riga. Definisce il contenitore dei tour."; ws2["A2"].font = NOTE
campi = [("division_code", "IT", "codice divisione"),
         ("year", 2027, "anno della stagione"),
         ("name", "Stagione 2027", "nome mostrato"),
         ("report_deadline_days", 7, "RR1 — giorni per riportare una leg"),
         ("report_deadline_mode", "warn", "warn = avvisa · block = rifiuta"),
         ("daily_limit_division", 10, "tetto leg/giorno su TUTTI i tour insieme"),
         ("day_boundary", "utc", "utc · local — come si conta «il giorno»"),
         ("reject_grace_minutes", 720, "§7.2.2 — tolleranza dopo un reject")]
for i, (k, v, d) in enumerate(campi, start=4):
    a = ws2.cell(row=i, column=1, value=k); a.font = Font(name=FONT, bold=True, size=10); a.border = BOX
    b = ws2.cell(row=i, column=2, value=v); b.font = BODY; b.fill = IN_FILL; b.border = BOX
    c = ws2.cell(row=i, column=3, value=d); c.font = NOTE
ws2.column_dimensions["A"].width = 24; ws2.column_dimensions["B"].width = 18; ws2.column_dimensions["C"].width = 60
dv(ws2, "B", 8, 8, ["warn", "block"], "warn oppure block")
dv(ws2, "B", 10, 10, ["utc", "local"], "utc oppure local")

# ── Tour ─────────────────────────────────────────────────────────────────────
tour_headers = [
 "tour_slug", "parent_tour_slug", "required_subtours", "name", "category", "starts_on", "ends_on",
 "generation_mode", "leg_order", "leg_chaining", "hubs", "completion_mode", "required_legs", "required_nm",
 "rotation_mode", "rotation_partial", "daily_limit_tour",
 "allow_diversion", "diversion_max_gap_hours",
 "flight_rules", "callsign_pattern", "default_aircraft", "allowed_wtc",
 "max_altitude_ft", "points_per_leg", "award_name", "description", "notes",
]
tour_widths = [18, 18, 12, 30, 14, 12, 12, 16, 14, 14, 18, 16, 13, 13, 14, 15, 15, 16, 24, 12, 20, 22, 12, 14, 13, 26, 40, 34]
tour_example = [
 "dangerous-2027", "", "", "Dangerous Airports 2027", "tour", "2027-01-01", "2027-12-31",
 "authored", "free", "free", "", "all", "", "", "off", "", 4, "si", 168,
 "ifr", "IVAO####", "A32N,B738,DH8D", "L,M", "", 10, "Dangerous Airports 2027",
 "Dodici scali difficili, uno al mese.", "regolamento individuale nel foglio Regole",
]
tour_notes = [
 "parent_tour_slug  vuoto per un tour normale. Compilato = questa riga è un SUBTOUR del tour indicato (es. lowcost-fr con padre lowcost).",
 "required_subtours  si compila SOLO sulla riga del tour padre: quanti subtour servono per il suo award. Il padre non ha leg proprie.",
 "leg_order      sequential = le leg vanno volate in ordine · free = in qualsiasi ordine",
 "leg_chaining   linked = l'arrivo della leg N è la partenza della N+1 · free = nessun vincolo · hub = free ma ogni leg parte o arriva in un hub",
 "hubs           elenco ICAO separati da virgola, serve solo se leg_chaining = hub o se rotation_mode è acceso",
 "generation_mode  authored = le rotazioni le scrivi tu · pilot_life = le leg sono un POOL senza ordine e le rotazioni le propone il sistema (ADR-043). Con pilot_life leg_order deve essere free.",
 "completion_mode all = servono tutte le leg · count = ne bastano «required_legs» · distance = servono «required_nm» miglia · points = soglia di punti in required_legs",
 "required_nm     solo con completion_mode = distance: miglia da accumulare. Si contano le GCD fra i due aeroporti della leg, NON le miglia effettivamente volate.",
 "rotation_mode  off = si vola per leg · on = si vola solo per rotazioni intere (una rotazione = i voli di una giornata)",
 "rotation_partial  se rotation_mode = on: no = la rotazione conta solo se completata tutta · yes = valgono anche le singole leg",
 "daily_limit_tour  tetto di leg al giorno su QUESTO tour. Vuoto = nessun tetto oltre a quello di stagione.",
 "allow_diversion  si = il pilota che dirotta puo completare la leg ripartendo dall'aeroporto di dirottamento (ADR-042). no = la leg va rivolata.",
 "diversion_max_gap_hours  quanto tempo puo passare fra l'atterraggio di dirottamento e la ripartenza. 168 = sette giorni (default).",
 "flight_rules   ifr · vfr · any",
 "callsign_pattern  # = una cifra, ? = una lettera. Vuoto = nessun vincolo. Es. IVAO#### oppure ??###",
 "allowed_wtc    L,M,H,J separati da virgola. Vuoto = tutti.",
 "points_per_leg valore di default; una leg può sovrascriverlo nella sua riga.",
 "award_name     nome esatto dell'award da assegnare a fine tour. L'assegnazione resta manuale: parte solo una mail.",
]
ws_t, r_t = sheet("Tour", "Tour della stagione",
                  "Una riga per tour. tour_slug è la chiave usata dal foglio Leg. Un subtour è una riga come le altre, con parent_tour_slug compilato.",
                  tour_headers, tour_widths, tour_example, tour_notes)
dv(ws_t, "C", r_t+2, r_t+41, ["tour", "event", "online_day"], "tour · event · online_day")
dv(ws_t, "F", r_t+2, r_t+41, ["sequential", "free"], "sequential · free")
dv(ws_t, "G", r_t+2, r_t+41, ["linked", "free", "hub"], "linked · free · hub")
dv(ws_t, "I", r_t+2, r_t+41, ["all", "count", "points"], "all · count · points")
dv(ws_t, "K", r_t+2, r_t+41, ["off", "on"], "off · on")
dv(ws_t, "L", r_t+2, r_t+41, ["no", "yes"], "no · yes")
dv(ws_t, "N", r_t+2, r_t+41, ["ifr", "vfr", "any"], "ifr · vfr · any")

# ── Leg ──────────────────────────────────────────────────────────────────────
leg_headers = [
 "tour_slug", "leg_no", "rotation_code", "seq_in_rotation", "title",
 "dep_icao", "arr_icao", "alternate_icao", "prescribed_route",
 "window_from", "window_to", "points", "aircraft", "flight_rules",
 "min_flight_time_min", "max_flight_time_min", "manoeuvres", "notes",
]
leg_widths = [18, 8, 15, 15, 30, 10, 10, 14, 46, 12, 12, 8, 22, 12, 18, 18, 26, 40]
leg_example = [
 "dangerous-2027", 1, "", "", "Gennaio — Courchevel",
 "LIME", "LFLJ", "LFLB", "", "2027-01-01", "2027-01-31", 10, "DH8D,C208", "ifr",
 "", "", "TGL", "avvicinamento a vista obbligatorio",
]
leg_notes = [
 "leg_no          progressivo dentro il tour, senza buchi. Con leg_order = sequential è anche l'ordine di volo.",
 "rotation_code   solo se il tour ha rotation_mode = on. Le leg con lo stesso codice formano una rotazione.",
 "seq_in_rotation ordine dentro la rotazione (1, 2, 3…).",
 "alternate_icao  se il regolamento del tour impone un alternato specifico. Vuoto = libero.",
 "prescribed_route rotta obbligatoria come stringa di FPL. Vuoto = rotta libera.",
 "window_from / window_to  finestra in cui la leg è volabile. Vuote = tutto il periodo del tour.",
 "points          sovrascrive points_per_leg del tour. Vuoto = eredita.",
 "aircraft        elenco di tipi ICAO ammessi su questa leg. Vuoto = eredita default_aircraft del tour.",
 "manoeuvres      codici separati da virgola delle manovre obbligatorie, definiti nel foglio Manovre (es. TGL, GO_AROUND, ILS_CIRCLE).",
 "distance_nm     NON è una colonna: la calcola l'importatore dalla GCD e la usa per stimare la durata.",
]
ws_l, r_l = sheet("Leg", "Leg dei tour",
                  "Una riga per leg. tour_slug deve esistere nel foglio Tour. Non scrivere la distanza: la calcola l'importatore.",
                  leg_headers, leg_widths, leg_example, leg_notes)
dv(ws_l, "N", r_l+2, r_l+41, ["ifr", "vfr", "any"], "ifr · vfr · any")

# ── Rotazioni ────────────────────────────────────────────────────────────────
rot_headers = ["tour_slug", "rotation_code", "name", "hub_icao", "same_day", "min_legs", "notes"]
rot_widths  = [18, 15, 30, 10, 12, 10, 50]
rot_example = ["cargo-2027", "R1", "Milano — giro del nord", "LIMC", "yes", 3,
               "deve partire e tornare a LIMC nella stessa giornata UTC"]
rot_notes = [
 "Foglio FACOLTATIVO: serve solo ai tour con rotation_mode = on, e solo per dare un nome e dei vincoli alla rotazione.",
 "Se lo lasci vuoto, le rotazioni vengono comunque dedotte dai rotation_code scritti nel foglio Leg.",
 "same_day  yes = tutte le leg della rotazione nella stessa giornata · no = nessun vincolo temporale",
 "min_legs  quante leg servono perché la rotazione conti, se rotation_partial = yes. Vuoto = tutte.",
]
ws_r, r_r = sheet("Rotazioni", "Rotazioni",
                  "Facoltativo. Un gruppo di leg che si suppone il pilota voli in una giornata.",
                  rot_headers, rot_widths, rot_example, rot_notes)
dv(ws_r, "E", r_r+2, r_r+41, ["yes", "no"], "yes · no")

# ── Manovre ──────────────────────────────────────────────────────────────────
man_headers = ["code", "name", "description", "detection", "on_missing"]
man_widths  = [16, 28, 60, 16, 14]
man_example = ["TGL", "Touch and go", "Contatto con la pista e ripartenza senza fermarsi",
               "auto+ack", "warn"]
man_notes = [
 "Foglio FACOLTATIVO: definisce i codici usati nella colonna «manoeuvres» del foglio Leg.",
 "detection  auto = la rileva il validatore dalla traccia · ack = la dichiara il pilota nel PIREP · auto+ack = entrambe, e se non coincidono passa a mano al validatore",
 "on_missing warn = segnalazione · fail = leg rigettata · manual = decide il validatore",
 "Nota tecnica: con un campionamento del tracker di ~10 s un touch-and-go lascia 1-2 punti, quindi non può mai essere",
 "l'unico motivo di un fail: va sempre incrociato con il profilo verticale. Per questo il default di TGL è warn.",
]
ws_m, r_m = sheet("Manovre", "Manovre obbligatorie",
                  "Facoltativo. Le manovre che una leg può richiedere (TGL, riattaccata, ILS su pista specifica…).",
                  man_headers, man_widths, man_example, man_notes)
dv(ws_m, "D", r_m+2, r_m+41, ["auto", "ack", "auto+ack"], "auto · ack · auto+ack")
dv(ws_m, "E", r_m+2, r_m+41, ["warn", "fail", "manual"], "warn · fail · manual")

# ── Regole ───────────────────────────────────────────────────────────────────
reg_headers = ["scope", "tour_slug", "check_code", "enabled", "on_fail", "parameter", "value", "notes"]
reg_widths  = [12, 18, 22, 10, 12, 24, 16, 50]
reg_example = ["tour", "dangerous-2027", "CHK_MAX_ALT", "yes", "warn", "max_altitude_ft", "18000",
               "il tour si vola basso, sopra FL180 è solo un avviso"]
reg_notes = [
 "Foglio FACOLTATIVO: serve solo a scostarsi dalle regole generali della divisione.",
 "scope  division = vale su tutto · tour = vale solo sul tour indicato in tour_slug",
 "Le regole generali (GR1-GR17, RR1-RR5) restano quelle del regolamento divisionale: qui si scrivono solo le eccezioni.",
 "Una riga per parametro. Se un check va solo spento, basta enabled = no e le colonne parameter/value vuote.",
 "L'elenco dei check_code disponibili è in RULESET_PROPOSTA_IT.md; l'importatore rifiuta un codice che non conosce.",
]
ws_g, r_g = sheet("Regole", "Eccezioni al regolamento",
                  "Facoltativo. Solo gli scostamenti dalle regole generali: quello che non scrivi qui resta come da regolamento divisionale.",
                  reg_headers, reg_widths, reg_example, reg_notes)
dv(ws_g, "A", r_g+2, r_g+41, ["division", "tour"], "division · tour")
dv(ws_g, "D", r_g+2, r_g+41, ["yes", "no"], "yes · no")
dv(ws_g, "E", r_g+2, r_g+41, ["warn", "fail", "manual"], "warn · fail · manual")

import os
wb.save(os.path.join(os.path.dirname(os.path.abspath(__file__)), "Stagione_2027_modello.xlsx"))
print("ok")
