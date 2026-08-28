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
    # La riga di esempio comincia con '#': e' la convenzione con cui
    # l'importatore la riconosce e la salta, e resta visibile a chi compila.
    for c, v in enumerate(example, 1):
        if c == 1 and isinstance(v, str) and v and not v.startswith("#"):
            v = "#" + v
        cell = ws.cell(row=r+1, column=c, value=v)
        cell.font = EX_FONT; cell.border = BOX
    for rr in range(r+2, r+2+40):
        for c in range(1, len(headers)+1):
            cell = ws.cell(row=rr, column=c)
            cell.fill = IN_FILL; cell.border = BOX; cell.font = BODY
    for c, w in enumerate(widths, 1):
        ws.column_dimensions[get_column_letter(c)].width = w
    ws.freeze_panes = ws.cell(row=r+1, column=1)
    # Anche le note cominciano con '#': stanno nella stessa colonna dei dati, e
    # senza un marcatore l'importatore le leggerebbe come righe da importare.
    if notes:
        for i, n in enumerate(notes):
            cell = ws.cell(row=r+2+42+i, column=1, value="# " + n)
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
# I parametri di divisione (tetto giornaliero complessivo, confine del giorno)
# NON stanno qui: sono configurazione di divisione, non della stagione. Quelli
# per tour (scadenza del report, tolleranza dopo un reject) stanno sul tour.
campi = [("division_code", "IT", "codice divisione"),
         ("year", 2027, "anno della stagione"),
         ("name", "Stagione 2027", "nome mostrato")]
for i, (k, v, d) in enumerate(campi, start=4):
    a = ws2.cell(row=i, column=1, value=k); a.font = Font(name=FONT, bold=True, size=10); a.border = BOX
    b = ws2.cell(row=i, column=2, value=v); b.font = BODY; b.fill = IN_FILL; b.border = BOX
    c = ws2.cell(row=i, column=3, value=d); c.font = NOTE
ws2.column_dimensions["A"].width = 24; ws2.column_dimensions["B"].width = 18; ws2.column_dimensions["C"].width = 60

# ── Tour ─────────────────────────────────────────────────────────────────────
tour_headers = [
 "tour_slug", "parent_tour_slug", "required_subtours", "name", "category", "starts_on", "ends_on",
 "generation_mode", "leg_order", "leg_chaining", "hubs", "start_at_hub", "return_to_hub",
 "completion_mode", "required_legs", "required_nm",
 "rotation_order", "rotation_atomicity", "within_rotation_order", "max_rotation_span_hours",
 "daily_limit_tour", "report_deadline_days", "report_deadline_mode", "reject_grace_minutes",
 "allow_diversion", "diversion_max_gap_hours",
 "flight_rules", "callsign_pattern", "default_aircraft", "allowed_wtc",
 "max_altitude_ft", "required_alternate", "points_per_leg", "award_name", "description", "notes",
]
tour_widths = [18, 18, 12, 30, 14, 12, 12, 16, 14, 14, 18, 12, 13, 16, 13, 13,
               15, 16, 20, 22, 15, 20, 20, 20, 16, 24, 12, 20, 22, 12, 14, 17, 13, 26, 40, 34]
tour_example = [
 "dangerous-2027", "", "", "Dangerous Airports 2027", "tour", "2027-01-01", "2027-12-31",
 "authored", "free", "unlinked", "", "no", "no", "all", "", "",
 "", "", "", "", 4, 7, "warn", 720, "si", 168,
 "ifr", "IVAO####", "A32N,B738,DH8D", "L,M", "", "si", 10, "Dangerous Airports 2027",
 "Dodici scali difficili, uno al mese.", "regolamento individuale nel foglio Regole",
]
tour_notes = [
 "parent_tour_slug  vuoto per un tour normale. Compilato = questa riga e un SUBTOUR del tour indicato.",
 "required_subtours  si compila SOLO sulla riga del tour padre: quanti subtour servono per il suo award.",
 "                   Il padre non ha leg proprie, e i subtour devono essere almeno due.",
 "leg_order      sequential = le leg vanno volate in ordine - free = in qualsiasi ordine",
 "leg_chaining   linked = l arrivo della leg N e la partenza della N+1 - unlinked = nessun vincolo",
 "hubs           elenco ICAO separati da virgola. Con start_at_hub o return_to_hub = si, ogni leg deve",
 "               partire o arrivare in uno di questi.",
 "generation_mode  authored = le rotazioni le scrivi tu - pilot_life = le leg sono un POOL senza ordine",
 "                 e le rotazioni le propone il sistema (ADR-043). Con pilot_life leg_order deve essere free.",
 "completion_mode all = servono tutte le leg - any_n = ne bastano required_legs - distance = servono",
 "                required_nm miglia. NON esiste un completamento a punti.",
 "required_nm     solo con completion_mode = distance: miglia da accumulare. Si contano le GCD fra i due",
 "                aeroporti della leg, NON le miglia effettivamente volate.",
 "rotation_order / rotation_atomicity / within_rotation_order  si compilano solo se il tour si vola per",
 "                rotazioni. Vuoti = si vola per leg singole.",
 "daily_limit_tour  tetto di leg al giorno su QUESTO tour. Vuoto = nessun tetto oltre a quello di divisione.",
 "report_deadline_days / _mode  giorni per riportare una leg, e cosa succede se si sfora: warn avvisa,",
 "                block rifiuta.",
 "allow_diversion  si = il pilota che dirotta puo completare la leg ripartendo dall aeroporto di",
 "                 dirottamento (ADR-042). no = la leg va rivolata.",
 "diversion_max_gap_hours  quanto tempo puo passare fra l atterraggio di dirottamento e la ripartenza.",
 "                 168 = sette giorni (default).",
 "flight_rules   ifr - vfr - any",
 "callsign_pattern  # = una cifra, ? = una lettera. Vuoto = nessun vincolo. Es. IVAO#### oppure ??###",
 "allowed_wtc    L,M,H,J separati da virgola. Vuoto = tutti.",
 "required_alternate  si = il piano di volo deve dichiarare un alternato reale (GR12). Vuoto = come da",
 "                 regolamento di divisione. NON e una colonna della leg: e una regola del tour.",
 "points_per_leg valore di default; una leg puo sovrascriverlo nella sua riga.",
 "award_name     nome esatto dell award da assegnare a fine tour. L assegnazione resta manuale.",
]
ws_t, r_t = sheet("Tour", "Tour della stagione",
                  "Una riga per tour. tour_slug è la chiave usata dal foglio Leg. Un subtour è una riga come le altre, con parent_tour_slug compilato.",
                  tour_headers, tour_widths, tour_example, tour_notes)
dv(ws_t, "E", r_t+2, r_t+41, ["tour", "event", "online_day"], "tour · event · online_day")
dv(ws_t, "H", r_t+2, r_t+41, ["authored", "pilot_life"], "authored · pilot_life")
dv(ws_t, "I", r_t+2, r_t+41, ["sequential", "free"], "sequential · free")
dv(ws_t, "J", r_t+2, r_t+41, ["linked", "unlinked"], "linked · unlinked")
dv(ws_t, "N", r_t+2, r_t+41, ["all", "any_n", "distance"], "all · any_n · distance")
dv(ws_t, "W", r_t+2, r_t+41, ["warn", "block"], "warn · block")
dv(ws_t, "AA", r_t+2, r_t+41, ["ifr", "vfr", "any"], "ifr · vfr · any")

# ── Leg ──────────────────────────────────────────────────────────────────────
leg_headers = [
 "tour_slug", "leg_no", "rotation_code", "seq_in_rotation", "title",
 "dep_icao", "arr_icao", "prescribed_route",
 "window_from", "window_to", "points", "aircraft", "manoeuvres", "notes",
]
leg_widths = [18, 8, 15, 15, 30, 10, 10, 46, 12, 12, 8, 22, 26, 40]
leg_example = [
 "dangerous-2027", 1, "", "", "Gennaio — Courchevel",
 "LIME", "LFLJ", "", "2027-01-01", "2027-01-31", 10, "DH8D,C208",
 "TGL", "avvicinamento a vista obbligatorio",
]
leg_notes = [
 "NON sono colonne, le calcola l importatore: la DISTANZA (GCD fra i due aeroporti) e la DURATA STIMATA,",
 "che dipende dall aeromobile e si legge nell anteprima per ogni tipo ammesso.",
 "L alternato non e una colonna della leg: e una regola del TOUR (required_alternate).",
 "leg_no          progressivo dentro il tour, senza buchi. Con leg_order = sequential e anche l ordine di volo.",
 "rotation_code   solo se il tour si vola per rotazioni. Le leg con lo stesso codice formano una rotazione.",
 "seq_in_rotation ordine dentro la rotazione (1, 2, 3...).",
 "prescribed_route rotta obbligatoria come stringa di FPL. Vuoto = rotta libera.",
 "window_from / window_to  finestra in cui la leg e volabile. Vuote = tutto il periodo del tour.",
 "points          sovrascrive points_per_leg del tour. Vuoto = eredita.",
 "aircraft        elenco di tipi ICAO ammessi su questa leg. Vuoto = eredita default_aircraft del tour.",
 "manoeuvres      codici separati da virgola, definiti nel foglio Manovre (es. TGL).",
]
ws_l, r_l = sheet("Leg", "Leg dei tour",
                  "Una riga per leg. tour_slug deve esistere nel foglio Tour. Non scrivere la distanza: la calcola l'importatore.",
                  leg_headers, leg_widths, leg_example, leg_notes)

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
man_headers = ["code", "type", "name", "airport_icao", "runway", "approach_kind", "count", "severity"]
man_widths  = [16, 18, 28, 14, 10, 16, 8, 12]
man_example = ["TGL", "touch_and_go", "Touch and go", "", "", "", 1, "warning"]
man_notes = [
 "Foglio FACOLTATIVO: definisce i codici usati nella colonna manoeuvres del foglio Leg.",
 "E una TABELLA DI TRADUZIONE: code e il nome breve che scrivi nelle leg, type e uno dei SEI tipi",
 "che il sistema conosce: approach - go_around - touch_and_go - full_stop - low_pass - circuit.",
 "approach_kind  ILS/RNAV/VOR: e DICHIARATO dal pilota, non verificabile dalla traccia.",
 "severity   info = si annota - warning = segnalazione - fail = leg rigettata",
 "Nota tecnica: con un campionamento del tracker di ~10 s un touch-and-go lascia 1-2 punti, quindi non",
 "puo mai essere l unico motivo di un fail: va sempre incrociato con il profilo verticale.",
]
ws_m, r_m = sheet("Manovre", "Manovre obbligatorie",
                  "Facoltativo. Le manovre che una leg può richiedere (TGL, riattaccata, ILS su pista specifica…).",
                  man_headers, man_widths, man_example, man_notes)
dv(ws_m, "B", r_m+2, r_m+41,
   ["approach", "go_around", "touch_and_go", "full_stop", "low_pass", "circuit"],
   "uno dei sei tipi conosciuti")
dv(ws_m, "H", r_m+2, r_m+41, ["info", "warning", "fail"], "info · warning · fail")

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
