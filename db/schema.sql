-- =============================================================================
--  IVAO Division Tour System — schema del database
--  MariaDB 11.4+ · InnoDB · utf8mb4
--
--  Questo file SOSTITUISCE la §6.2 di doc/ARCHITETTURA.md: è la fonte di verità
--  dello schema, ed è eseguibile e verificato. La documentazione descrive il
--  perché; qui sta il che cosa.
--
--  Convenzioni:
--   · tutti i DATETIME(3) sono UTC. Unica eccezione: recurring_activity, che
--     conserva ora locale + fuso (vedi ARCHITETTURA §6.1 e §7.5.1).
--   · gli enum sono VARCHAR + CHECK: leggibili nei dump, estendibili senza ALTER
--     pesanti, e mappabili come stringhe da EF Core.
--   · le unicità parziali si ottengono con colonne generate STORED che valgono
--     NULL quando il vincolo non deve applicarsi (MariaDB ignora i NULL negli
--     indici UNIQUE).
--   · division_id è presente OVUNQUE serva filtrare o vincolare per divisione.
-- =============================================================================

SET NAMES utf8mb4;
SET SESSION innodb_strict_mode = ON;

-- ─── Anagrafiche ─────────────────────────────────────────────────────────────

CREATE TABLE division (
  id              INT AUTO_INCREMENT PRIMARY KEY,
  code            VARCHAR(8)   NOT NULL,
  name            VARCHAR(120) NOT NULL,
  timezone        VARCHAR(64)  NOT NULL DEFAULT 'UTC',
  settings_json   LONGTEXT     NOT NULL CHECK (json_valid(settings_json)),
  created_at      DATETIME(3)  NOT NULL,
  UNIQUE KEY uq_division_code (code)          -- serve come bersaglio di FK
) ENGINE=InnoDB ROW_FORMAT=DYNAMIC;

CREATE TABLE app_user (
  vid             INT PRIMARY KEY,
  first_name      VARCHAR(80),
  last_name       VARCHAR(80),
  email           VARCHAR(190),
  division_id     INT,                        -- era division_code: FK verso l'id
  preferred_lang  VARCHAR(5)  NOT NULL DEFAULT 'en',   -- §9.6: lingua del feedback
  last_login_at   DATETIME(3),
  synced_at       DATETIME(3),                -- ultimo allineamento dall'API IVAO
  created_at      DATETIME(3) NOT NULL,
  KEY ix_user_division (division_id),
  CONSTRAINT fk_user_division FOREIGN KEY (division_id) REFERENCES division(id)
) ENGINE=InnoDB ROW_FORMAT=DYNAMIC;

CREATE TABLE user_role (
  id              INT AUTO_INCREMENT PRIMARY KEY,
  vid             INT NOT NULL,
  division_id     INT NOT NULL,
  role            VARCHAR(32) NOT NULL,
  source          VARCHAR(16) NOT NULL,       -- 'staff_position' | 'manual'
  source_ref      VARCHAR(32),                -- es. 'IT-FOA3'
  reason          VARCHAR(255),               -- obbligatorio di fatto per 'manual'
  granted_by      INT,
  granted_at      DATETIME(3) NOT NULL,
  expires_at      DATETIME(3),
  revoked_at      DATETIME(3),
  -- un solo ruolo ATTIVO per (vid, divisione, ruolo): i revocati non collidono
  active_key      VARCHAR(64)
      GENERATED ALWAYS AS (IF(revoked_at IS NULL,
                              CONCAT(vid,'|',division_id,'|',role), NULL)) STORED,
  UNIQUE KEY uq_role_active (active_key),
  KEY ix_role_lookup (vid, division_id, revoked_at),
  CONSTRAINT ck_role_source CHECK (source IN ('staff_position','manual')),
  CONSTRAINT fk_role_user     FOREIGN KEY (vid)         REFERENCES app_user(vid),
  CONSTRAINT fk_role_division FOREIGN KEY (division_id) REFERENCES division(id)
) ENGINE=InnoDB ROW_FORMAT=DYNAMIC;

CREATE TABLE staff_position (            -- cariche IVAO viste all'ultimo login (§4.1)
  vid             INT NOT NULL,
  position_code   VARCHAR(32) NOT NULL,
  seen_at         DATETIME(3) NOT NULL,
  PRIMARY KEY (vid, position_code),
  CONSTRAINT fk_sp_user FOREIGN KEY (vid) REFERENCES app_user(vid)
) ENGINE=InnoDB ROW_FORMAT=DYNAMIC;

-- ─── Pianificazione ──────────────────────────────────────────────────────────

CREATE TABLE division_document (        -- ADR-044: i regolamenti pubblicati sono oggetti
  id              INT AUTO_INCREMENT PRIMARY KEY,
  division_id     INT NOT NULL,
  code            VARCHAR(48) NOT NULL,       -- 'tour_rules_general' | 'online_day' | ...
  is_visible      TINYINT(1) NOT NULL DEFAULT 1,  -- non tutte le divisioni hanno l'Online Day
  sort_order      INT NOT NULL DEFAULT 0,
  created_at      DATETIME(3) NOT NULL,
  UNIQUE KEY uq_dd (division_id, code),
  UNIQUE KEY uq_dd_id_div (id, division_id),  -- bersaglio delle FK composite
  CONSTRAINT fk_dd_div FOREIGN KEY (division_id) REFERENCES division(id)
) ENGINE=InnoDB ROW_FORMAT=DYNAMIC;

CREATE TABLE division_document_version ( -- immutabile una volta pubblicata
  id              INT AUTO_INCREMENT PRIMARY KEY,
  document_id     INT NOT NULL,
  version         INT NOT NULL,
  effective_from  DATE NOT NULL,              -- OD12: si pubblica PRIMA di avere effetto
  is_current      TINYINT(1) NOT NULL DEFAULT 0,
  published_by    INT,
  published_at    DATETIME(3),
  -- una sola versione corrente per documento, garantita dal server
  current_key     INT GENERATED ALWAYS AS (IF(is_current = 1, document_id, NULL)) STORED,
  UNIQUE KEY uq_ddv (document_id, version),
  UNIQUE KEY uq_ddv_current (current_key),
  KEY ix_ddv_eff (document_id, effective_from),
  CONSTRAINT fk_ddv_doc FOREIGN KEY (document_id) REFERENCES division_document(id) ON DELETE CASCADE
) ENGINE=InnoDB ROW_FORMAT=DYNAMIC;

CREATE TABLE division_document_text (    -- una riga per lingua; l'inglese non e' disattivabile
  version_id      INT NOT NULL,
  lang            VARCHAR(5) NOT NULL,
  title           VARCHAR(190) NOT NULL,
  body_html       LONGTEXT NOT NULL,
  PRIMARY KEY (version_id, lang),
  CONSTRAINT fk_ddt_ver FOREIGN KEY (version_id) REFERENCES division_document_version(id) ON DELETE CASCADE
) ENGINE=InnoDB ROW_FORMAT=DYNAMIC;

CREATE TABLE season (
  id              INT AUTO_INCREMENT PRIMARY KEY,
  division_id     INT NOT NULL,
  year            SMALLINT NOT NULL,
  name            VARCHAR(120) NOT NULL,
  status          VARCHAR(16) NOT NULL,
  created_by      INT,
  created_at      DATETIME(3) NOT NULL,
  UNIQUE KEY uq_season (division_id, year),
  CONSTRAINT ck_season_status CHECK (status IN ('planning','published','archived')),
  CONSTRAINT fk_season_division FOREIGN KEY (division_id) REFERENCES division(id)
) ENGINE=InnoDB ROW_FORMAT=DYNAMIC;

CREATE TABLE tour_category (
  id              INT AUTO_INCREMENT PRIMARY KEY,
  division_id     INT NOT NULL,
  name            VARCHAR(120) NOT NULL,
  slug            VARCHAR(120) NOT NULL,
  sort_order      INT NOT NULL DEFAULT 0,
  color           VARCHAR(16),
  UNIQUE KEY uq_cat (division_id, slug),
  CONSTRAINT fk_cat_division FOREIGN KEY (division_id) REFERENCES division(id)
) ENGINE=InnoDB ROW_FORMAT=DYNAMIC;

CREATE TABLE ruleset (                   -- identità stabile del ruleset
  id              INT AUTO_INCREMENT PRIMARY KEY,
  division_id     INT NOT NULL,
  name            VARCHAR(120) NOT NULL,
  scope           VARCHAR(16) NOT NULL,   -- 'division' | 'tour' | 'leg'
  parent_id       INT,                    -- ereditarietà (§3.4)
  UNIQUE KEY uq_ruleset_name (division_id, name),
  CONSTRAINT ck_ruleset_scope CHECK (scope IN ('division','tour','leg')),
  CONSTRAINT fk_ruleset_division FOREIGN KEY (division_id) REFERENCES division(id),
  CONSTRAINT fk_ruleset_parent   FOREIGN KEY (parent_id)   REFERENCES ruleset(id)
) ENGINE=InnoDB ROW_FORMAT=DYNAMIC;

CREATE TABLE ruleset_version (           -- le versioni, immutabili
  id              INT AUTO_INCREMENT PRIMARY KEY,
  ruleset_id      INT NOT NULL,
  version         INT NOT NULL,
  payload_json    LONGTEXT NOT NULL CHECK (json_valid(payload_json)),
  payload_schema_version SMALLINT NOT NULL DEFAULT 1,
  effective_from  DATETIME(3) NOT NULL,   -- da quando vale: §11.4, regole in avanti
  is_current      TINYINT(1) NOT NULL DEFAULT 0,
  created_by      INT,
  created_at      DATETIME(3) NOT NULL,
  current_key     INT GENERATED ALWAYS AS (IF(is_current=1, ruleset_id, NULL)) STORED,
  UNIQUE KEY uq_rv (ruleset_id, version),
  UNIQUE KEY uq_rv_current (current_key),  -- una sola corrente per ruleset
  KEY ix_rv_effective (ruleset_id, effective_from),
  CONSTRAINT fk_rv_ruleset FOREIGN KEY (ruleset_id) REFERENCES ruleset(id)
) ENGINE=InnoDB ROW_FORMAT=DYNAMIC;

CREATE TABLE tour (
  id              INT AUTO_INCREMENT PRIMARY KEY,
  division_id     INT NOT NULL,
  season_id       INT NOT NULL,
  category_id     INT,
  slug            VARCHAR(120) NOT NULL,
  name            VARCHAR(160) NOT NULL,
  status          VARCHAR(16) NOT NULL,
  -- §5.2bis subtour: un solo livello. 'container' non ha leg, 'subtour' ha un padre
  kind            VARCHAR(10) NOT NULL DEFAULT 'standalone',
  parent_tour_id  INT,
  required_subtours INT,                       -- quanti subtour per l'award del padre
  parent_kind     VARCHAR(10)
      GENERATED ALWAYS AS (IF(parent_tour_id IS NULL, NULL, 'container')) STORED,
  -- forma del tour (NON nel ruleset: ARCHITETTURA §5.2)
  leg_order       VARCHAR(12) NOT NULL DEFAULT 'sequential',
  leg_chaining    VARCHAR(12) NOT NULL DEFAULT 'linked',
  completion_mode VARCHAR(8)  NOT NULL DEFAULT 'all',
  required_legs   INT,
  required_nm     INT,                         -- ADR-043: completamento a distanza (GCD)
  -- ADR-043: 'pilot_life' = le leg sono un pool senza ordine e le rotazioni le
  -- genera il sistema. Il generatore arriva dopo, il network si inserisce prima.
  generation_mode VARCHAR(12) NOT NULL DEFAULT 'authored',
  rotation_order       VARCHAR(12),
  rotation_atomicity   VARCHAR(12),
  within_rotation_order VARCHAR(12),
  start_at_hub    TINYINT(1) NOT NULL DEFAULT 0,
  return_to_hub   TINYINT(1) NOT NULL DEFAULT 0,
  max_rotation_span_hours INT,
  daily_limits_json    LONGTEXT CHECK (daily_limits_json IS NULL OR json_valid(daily_limits_json)),
  reject_grace_minutes INT NOT NULL DEFAULT 720,
  -- ADR-042: la diversion e' permessa di default; la finestra per ripartire e'
  -- di sette giorni, perche' chi vola il mercoledi sera riprende il venerdi
  allow_diversion          TINYINT(1) NOT NULL DEFAULT 1,
  diversion_max_gap_hours  INT NOT NULL DEFAULT 168,
  report_deadline_days INT NOT NULL DEFAULT 7,
  report_deadline_mode VARCHAR(8) NOT NULL DEFAULT 'warn',
  end_season_id   INT,                         -- ADR-039: NULL = di una stagione sola
  retention_months INT,                        -- ADR-041: NULL = regola di divisione
  starts_on       DATE NOT NULL,
  ends_on         DATE NOT NULL,
  publish_at      DATETIME(3),
  banner_path     VARCHAR(255),
  ruleset_id      INT,
  pinned_ruleset_version_id INT,   -- NULL = segue la corrente; valorizzato = congelato
  cloned_from_tour_id INT,
  created_by      INT,
  reviewed_by     INT,
  reviewed_at     DATETIME(3),
  published_by    INT,
  published_at    DATETIME(3),
  row_version     INT NOT NULL DEFAULT 0,
  UNIQUE KEY uq_tour_slug (division_id, season_id, slug),   -- slug riusabile fra stagioni
  UNIQUE KEY uq_tour_id_kind (id, kind),        -- bersaglio delle FK composite (padre, leg, award)
  KEY ix_tour_parent (parent_tour_id),
  KEY ix_tour_end (division_id, ends_on),        -- potatura e chiusura dei ricorsi
  KEY ix_tour_pub (division_id, status, starts_on),
  CONSTRAINT ck_tour_status   CHECK (status IN ('draft','review','scheduled','published','running','closed','archived','suspended')),
  CONSTRAINT ck_tour_order    CHECK (leg_order IN ('sequential','free')),
  CONSTRAINT ck_tour_chain    CHECK (leg_chaining IN ('linked','unlinked')),
  CONSTRAINT ck_tour_compl    CHECK (completion_mode IN ('all','any_n','distance')),
  -- il traguardo in miglia si scrive solo se il completamento e' a distanza
  CONSTRAINT ck_tour_nm       CHECK (((completion_mode = 'distance') = (required_nm IS NOT NULL))
                                     AND (required_nm IS NULL OR required_nm > 0)),
  CONSTRAINT ck_tour_genmode  CHECK (generation_mode IN ('authored','pilot_life')),
  -- un pool non ha un ordine: dirlo qui evita di scoprirlo dal generatore
  CONSTRAINT ck_tour_pool     CHECK (generation_mode <> 'pilot_life' OR leg_order = 'free'),
  CONSTRAINT ck_tour_deadline CHECK (report_deadline_mode IN ('warn','block')),
  CONSTRAINT ck_tour_kind     CHECK (kind IN ('standalone','container','subtour')),
  -- un tour multistagionale finisce in una stagione DIVERSA da quella in cui inizia
  CONSTRAINT ck_tour_endseason CHECK (end_season_id IS NULL OR end_season_id <> season_id),
  CONSTRAINT ck_tour_retention CHECK (retention_months IS NULL OR retention_months > 0),
  CONSTRAINT ck_tour_divgap    CHECK (diversion_max_gap_hours > 0),
  -- un subtour ha un padre, chiunque altro no: la profondità è esattamente 1
  CONSTRAINT ck_tour_parent   CHECK ((kind = 'subtour') = (parent_tour_id IS NOT NULL)),
  -- n si scrive solo sul contenitore, ed è sempre esplicito (n = numero figli significa "tutti")
  CONSTRAINT ck_tour_reqsub   CHECK (
      ((kind = 'container') = (required_subtours IS NOT NULL))
      AND (required_subtours IS NULL OR required_subtours > 0)),
  CONSTRAINT ck_tour_cont_any CHECK (kind <> 'container' OR completion_mode = 'any_n'),
  -- un contenitore non ha leg proprie: quindi niente conteggi, tetti o hub che lo riguardino
  CONSTRAINT ck_tour_cont_nul CHECK (kind <> 'container' OR (
      required_legs IS NULL AND daily_limits_json IS NULL
      AND start_at_hub = 0 AND return_to_hub = 0 AND rotation_order IS NULL)),
  CONSTRAINT fk_tour_division FOREIGN KEY (division_id) REFERENCES division(id),
  CONSTRAINT fk_tour_season   FOREIGN KEY (season_id)   REFERENCES season(id),
  CONSTRAINT fk_tour_endseason FOREIGN KEY (end_season_id) REFERENCES season(id),
  CONSTRAINT fk_tour_category FOREIGN KEY (category_id) REFERENCES tour_category(id),
  CONSTRAINT fk_tour_ruleset  FOREIGN KEY (ruleset_id)  REFERENCES ruleset(id),
  CONSTRAINT fk_tour_pinned   FOREIGN KEY (pinned_ruleset_version_id) REFERENCES ruleset_version(id),
  -- il padre DEVE essere un contenitore: lo dice la FK, non l'applicazione
  CONSTRAINT fk_tour_parent   FOREIGN KEY (parent_tour_id, parent_kind) REFERENCES tour(id, kind)
) ENGINE=InnoDB ROW_FORMAT=DYNAMIC;

CREATE TABLE tour_translation (
  tour_id         INT NOT NULL,
  lang            VARCHAR(5) NOT NULL,
  subtitle        VARCHAR(255),
  description_html LONGTEXT,
  rules_html      LONGTEXT,
  version         INT NOT NULL DEFAULT 1,     -- il regolamento cambia: va versionato
  updated_at      DATETIME(3) NOT NULL,
  PRIMARY KEY (tour_id, lang),
  CONSTRAINT fk_tt_tour FOREIGN KEY (tour_id) REFERENCES tour(id) ON DELETE CASCADE
) ENGINE=InnoDB ROW_FORMAT=DYNAMIC;

CREATE TABLE tour_hub (
  tour_id         INT NOT NULL,
  icao            CHAR(4) NOT NULL,
  PRIMARY KEY (tour_id, icao),
  CONSTRAINT fk_hub_tour FOREIGN KEY (tour_id) REFERENCES tour(id) ON DELETE CASCADE
) ENGINE=InnoDB ROW_FORMAT=DYNAMIC;

CREATE TABLE tour_default_fleet (
  tour_id         INT NOT NULL,
  icao_type       VARCHAR(16) NOT NULL,
  PRIMARY KEY (tour_id, icao_type),
  CONSTRAINT fk_fleet_tour FOREIGN KEY (tour_id) REFERENCES tour(id) ON DELETE CASCADE
) ENGINE=InnoDB ROW_FORMAT=DYNAMIC;

CREATE TABLE rotation (
  id              INT AUTO_INCREMENT PRIMARY KEY,
  tour_id         INT NOT NULL,
  seq             INT NOT NULL,
  name            VARCHAR(120),
  description_i18n_json LONGTEXT CHECK (description_i18n_json IS NULL OR json_valid(description_i18n_json)),
  UNIQUE KEY uq_rot (tour_id, seq),
  UNIQUE KEY uq_rot_tour (id, tour_id),        -- bersaglio della FK composita di leg
  CONSTRAINT fk_rot_tour FOREIGN KEY (tour_id) REFERENCES tour(id) ON DELETE CASCADE
) ENGINE=InnoDB ROW_FORMAT=DYNAMIC;

CREATE TABLE leg (
  id              INT AUTO_INCREMENT PRIMARY KEY,
  tour_id         INT NOT NULL,
  tour_kind       VARCHAR(10) NOT NULL DEFAULT 'standalone',  -- ridondante per la FK composita
  rotation_id     INT,
  leg_no          INT NOT NULL,
  seq_in_rotation INT,
  title           VARCHAR(160),
  dep_icao        CHAR(4) NOT NULL,
  arr_icao        CHAR(4) NOT NULL,
  prescribed_route TEXT,
  distance_nm     DECIMAL(7,1),           -- GCD dep->arr, calcolata: e' questa che conta
                                          -- per il completamento a distanza (ADR-043)
  window_from     DATETIME(3),
  window_to       DATETIME(3),
  event_id        INT,
  ruleset_id      INT,
  points          INT NOT NULL DEFAULT 0,
  notes           TEXT,
  is_active       TINYINT(1) NOT NULL DEFAULT 1,   -- 0 = ritirata: non volabile, i PIREP restano
  row_version     INT NOT NULL DEFAULT 0,
  UNIQUE KEY uq_leg_no (tour_id, leg_no),
  UNIQUE KEY uq_leg_tour (id, tour_id),
  UNIQUE KEY uq_leg_rot_seq (rotation_id, seq_in_rotation),
  KEY ix_leg_rot (rotation_id, tour_id),
  CONSTRAINT ck_leg_tourkind CHECK (tour_kind IN ('standalone','subtour')),  -- mai 'container'
  CONSTRAINT fk_leg_tour     FOREIGN KEY (tour_id)    REFERENCES tour(id) ON DELETE CASCADE,
  CONSTRAINT fk_leg_tourkind FOREIGN KEY (tour_id, tour_kind) REFERENCES tour(id, kind),
  CONSTRAINT fk_leg_rotation FOREIGN KEY (rotation_id, tour_id) REFERENCES rotation(id, tour_id),
  CONSTRAINT fk_leg_ruleset  FOREIGN KEY (ruleset_id) REFERENCES ruleset(id)
) ENGINE=InnoDB ROW_FORMAT=DYNAMIC;

CREATE TABLE leg_issue (               -- ADR-037: la via di ritorno dai piloti ai tour manager
  id              INT AUTO_INCREMENT PRIMARY KEY,
  division_id     INT NOT NULL,
  leg_id          INT NOT NULL,
  reported_by_vid INT NOT NULL,
  kind            VARCHAR(16) NOT NULL,      -- route|airport|data|rules|other
  body            VARCHAR(1000) NOT NULL,
  status          VARCHAR(12) NOT NULL DEFAULT 'open',
  handled_by_vid  INT, handled_at DATETIME(3), resolution VARCHAR(500),
  amendment_id    INT,                       -- se ne è nata una correzione, si vede
  created_at      DATETIME(3) NOT NULL,
  KEY ix_li_queue (division_id, status, created_at),
  KEY ix_li_leg (leg_id, status),
  CONSTRAINT ck_li_kind   CHECK (kind IN ('route','airport','data','rules','other')),
  CONSTRAINT ck_li_status CHECK (status IN ('open','triaged','resolved','declined')),
  CONSTRAINT fk_li_div  FOREIGN KEY (division_id) REFERENCES division(id),
  CONSTRAINT fk_li_leg  FOREIGN KEY (leg_id)      REFERENCES leg(id) ON DELETE CASCADE,
  CONSTRAINT fk_li_user FOREIGN KEY (reported_by_vid) REFERENCES app_user(vid)
) ENGINE=InnoDB ROW_FORMAT=DYNAMIC;

CREATE TABLE leg_amendment (           -- §5.2: dopo la pubblicazione si modifica solo così
  id              INT AUTO_INCREMENT PRIMARY KEY,
  leg_id          INT NOT NULL,
  before_json     LONGTEXT NOT NULL CHECK (json_valid(before_json)),
  after_json      LONGTEXT NOT NULL CHECK (json_valid(after_json)),
  reason          VARCHAR(500) NOT NULL,
  applied_by      INT NOT NULL,
  applied_at      DATETIME(3) NOT NULL,
  KEY ix_amend_leg (leg_id, applied_at),
  CONSTRAINT fk_amend_leg FOREIGN KEY (leg_id) REFERENCES leg(id)
) ENGINE=InnoDB ROW_FORMAT=DYNAMIC;

CREATE TABLE leg_aircraft (
  leg_id          INT NOT NULL,
  kind            VARCHAR(8) NOT NULL,        -- 'type' | 'family' | 'wtc'
  value           VARCHAR(16) NOT NULL,
  mode            VARCHAR(6) NOT NULL,        -- 'allow' | 'deny'
  PRIMARY KEY (leg_id, kind, value),
  CONSTRAINT ck_la_kind CHECK (kind IN ('type','family','wtc')),
  CONSTRAINT ck_la_mode CHECK (mode IN ('allow','deny')),
  CONSTRAINT fk_la_leg FOREIGN KEY (leg_id) REFERENCES leg(id) ON DELETE CASCADE
) ENGINE=InnoDB ROW_FORMAT=DYNAMIC;

CREATE TABLE leg_callsign_rule (
  leg_id          INT NOT NULL,
  pattern         VARCHAR(32) NOT NULL,
  -- 'allow' = ammesso solo cio' che combacia · 'deny' = vietato cio' che combacia.
  -- Il divieto esiste davvero: il Vintage Jet vieta quattro callsign Itavia di voli
  -- con incidenti mortali, proibiti su IVAO. Prima il modello sapeva dire solo 'allow'.
  mode            VARCHAR(6) NOT NULL DEFAULT 'allow',
  PRIMARY KEY (leg_id, pattern, mode),
  CONSTRAINT ck_lcr_mode CHECK (mode IN ('allow','deny')),
  CONSTRAINT fk_lcr_leg FOREIGN KEY (leg_id) REFERENCES leg(id) ON DELETE CASCADE
) ENGINE=InnoDB ROW_FORMAT=DYNAMIC;

CREATE TABLE tour_callsign_rule (      -- la stessa regola a livello di tour: e' li' che sta
  tour_id         INT NOT NULL,
  pattern         VARCHAR(32) NOT NULL,
  mode            VARCHAR(6) NOT NULL DEFAULT 'allow',
  PRIMARY KEY (tour_id, pattern, mode),
  CONSTRAINT ck_tcr_mode CHECK (mode IN ('allow','deny')),
  CONSTRAINT fk_tcr_tour FOREIGN KEY (tour_id) REFERENCES tour(id) ON DELETE CASCADE
) ENGINE=InnoDB ROW_FORMAT=DYNAMIC;

CREATE TABLE leg_rule (                 -- §7.1.3 regole personalizzate
  id              INT AUTO_INCREMENT PRIMARY KEY,
  leg_id          INT NOT NULL,
  template        VARCHAR(48) NOT NULL,
  params_json     LONGTEXT NOT NULL CHECK (json_valid(params_json)),
  severity        VARCHAR(8) NOT NULL,
  -- ADR-042: che ne e' di questa regola se la leg viene volata in piu' tratte.
  -- carry  = si applica come scritta, sull'unione delle tratte
  -- waive  = non si valuta, e il rapporto dice perche'
  -- soften = si valuta, ma l'esito peggiore e' 'warning'
  on_diversion    VARCHAR(8) NOT NULL DEFAULT 'soften',
  reason_code     VARCHAR(48) NOT NULL,
  text_i18n_json  LONGTEXT CHECK (text_i18n_json IS NULL OR json_valid(text_i18n_json)),
  KEY ix_lr_leg (leg_id),
  CONSTRAINT ck_lr_sev CHECK (severity IN ('info','warning','fail')),
  CONSTRAINT ck_lr_div CHECK (on_diversion IN ('carry','waive','soften')),
  CONSTRAINT fk_lr_leg FOREIGN KEY (leg_id) REFERENCES leg(id) ON DELETE CASCADE
) ENGINE=InnoDB ROW_FORMAT=DYNAMIC;

CREATE TABLE leg_manoeuvre (            -- §7.1.4 manovre obbligatorie, ORDINATE
  id              INT AUTO_INCREMENT PRIMARY KEY,
  leg_id          INT NOT NULL,
  seq             INT NOT NULL,
  type            VARCHAR(24) NOT NULL,
  airport_icao    CHAR(4),
  runway          VARCHAR(6),
  approach_kind   VARCHAR(12),          -- ILS/RNAV/VOR… : DICHIARATO, non verificabile
  count           INT NOT NULL DEFAULT 1,
  severity        VARCHAR(8) NOT NULL DEFAULT 'warning',
  UNIQUE KEY uq_lm (leg_id, seq),
  CONSTRAINT ck_lm_type CHECK (type IN ('approach','go_around','touch_and_go','full_stop','low_pass','circuit')),
  CONSTRAINT ck_lm_sev  CHECK (severity IN ('info','warning','fail')),
  CONSTRAINT fk_lm_leg FOREIGN KEY (leg_id) REFERENCES leg(id) ON DELETE CASCADE
) ENGINE=InnoDB ROW_FORMAT=DYNAMIC;

-- ─── Riferimenti aeronautici ─────────────────────────────────────────────────

CREATE TABLE airport_cache (       -- fonte: API IVAO /v2/airports/all (ADR-049)
  icao            CHAR(4) PRIMARY KEY,
  iata            CHAR(3),                    -- IVAO a volte ne manda 4: si scarta
  name            VARCHAR(160),
  country         CHAR(2),
  lat             DOUBLE NOT NULL,
  lon             DOUBLE NOT NULL,
  elevation_ft    INT,                        -- assente per ~1 aeroporto su 5
  -- Variazione magnetica in gradi, positiva a est. E' cio' che serve ai livelli
  -- semicircolari (§8) senza dover interrogare il modello magnetico.
  magnetic_var    DECIMAL(5,1),
  transition_altitude INT,                    -- quota di transizione, dove IVAO la conosce
  center_id       CHAR(4),                    -- il FIR di competenza, dove IVAO lo conosce
  is_military     TINYINT(1) NOT NULL DEFAULT 0,
  is_active       TINYINT(1) NOT NULL DEFAULT 1,
  -- 'ivao' oppure 'ourairports'. Un aeroporto marcato 'ourairports' e' un
  -- aeroporto che IVAO NON conosce: puo' comparire in un tour solo con
  -- cognizione di causa, e l'authoring lo segnala.
  source          VARCHAR(12) NOT NULL DEFAULT 'ivao',
  synced_at       DATETIME(3) NOT NULL,
  KEY ix_ap_country (country),
  KEY ix_ap_center (center_id),
  CONSTRAINT ck_ap_source CHECK (source IN ('ivao','ourairports'))
) ENGINE=InnoDB ROW_FORMAT=DYNAMIC;

CREATE TABLE runway_cache (             -- serve a landing_runway (livello A)
  icao            CHAR(4) NOT NULL,
  ident           VARCHAR(6) NOT NULL,        -- '16L', senza il prefisso RW di IVAO
  lat_thr         DOUBLE NOT NULL,
  lon_thr         DOUBLE NOT NULL,
  -- MAGNETICA, non vera: e' il 'bearing' di IVAO, ed e' il numero dipinto sulla
  -- pista. Confrontarla con una rotta vera senza applicare magnetic_var e' il
  -- modo piu' facile di sbagliare il check 10.
  bearing_mag_deg DECIMAL(5,1),
  length_ft       INT,
  width_ft        INT,
  elevation_ft    INT,
  -- Da OurAirports la prua arriva VERA e viene convertita in magnetica con la
  -- variazione dell'aeroporto: la colonna conserva un significato solo.
  source          VARCHAR(12) NOT NULL DEFAULT 'ivao',
  synced_at       DATETIME(3) NOT NULL,
  PRIMARY KEY (icao, ident),
  CONSTRAINT ck_rwy_source CHECK (source IN ('ivao','ourairports')),
  CONSTRAINT fk_rwy_ap FOREIGN KEY (icao) REFERENCES airport_cache(icao)
) ENGINE=InnoDB ROW_FORMAT=DYNAMIC;

CREATE TABLE aircraft_performance (      -- range_nm serve al generatore di rotazioni (ADR-043)
  icao_type       VARCHAR(16) PRIMARY KEY,
  wtc             CHAR(1),                    -- L/M/H/J — serve a CHK_24
  family          VARCHAR(16),
  cruise_tas_kt   INT,
  range_nm        INT,                        -- ADR-043: il generatore non puo' proporre
                                              -- una giornata che l'aeromobile non regge
  typical_fl      INT,
  climb_descent_min INT,
  taxi_min        INT,
  source          VARCHAR(64),
  updated_by      INT,
  updated_at      DATETIME(3),
  KEY ix_acf_family (family)
) ENGINE=InnoDB ROW_FORMAT=DYNAMIC;

-- ─── Eventi ──────────────────────────────────────────────────────────────────

CREATE TABLE event (
  id              INT AUTO_INCREMENT PRIMARY KEY,
  division_id     INT NOT NULL,
  name            VARCHAR(160) NOT NULL,
  type            VARCHAR(32),
  starts_at       DATETIME(3) NOT NULL,
  ends_at         DATETIME(3) NOT NULL,
  url             VARCHAR(255),
  bonus_mode      VARCHAR(12),
  bonus_value     DECIMAL(6,2),
  description_html LONGTEXT,
  source          VARCHAR(10) NOT NULL DEFAULT 'local',
  external_ref    VARCHAR(64),
  atc_participation_enabled TINYINT(1) NOT NULL DEFAULT 1,
  KEY ix_event_win (division_id, starts_at, ends_at),
  UNIQUE KEY uq_event_ext (division_id, source, external_ref),
  CONSTRAINT ck_event_src CHECK (source IN ('local','external')),
  CONSTRAINT fk_event_division FOREIGN KEY (division_id) REFERENCES division(id)
) ENGINE=InnoDB ROW_FORMAT=DYNAMIC;

CREATE TABLE event_airport (            -- era airports_csv: non joinabile
  event_id        INT NOT NULL,
  icao            CHAR(4) NOT NULL,
  PRIMARY KEY (event_id, icao),
  KEY ix_ea_icao (icao),
  CONSTRAINT fk_ea_event FOREIGN KEY (event_id) REFERENCES event(id) ON DELETE CASCADE
) ENGINE=InnoDB ROW_FORMAT=DYNAMIC;

ALTER TABLE leg ADD CONSTRAINT fk_leg_event FOREIGN KEY (event_id) REFERENCES event(id);

-- ─── Attività ricorrenti (Online Day) ────────────────────────────────────────

CREATE TABLE recurring_activity (
  id              INT AUTO_INCREMENT PRIMARY KEY,
  division_id     INT NOT NULL,
  name            VARCHAR(120) NOT NULL,
  kind            VARCHAR(24) NOT NULL,
  weekday         TINYINT NOT NULL,           -- 1 = lunedì
  local_start_time TIME NOT NULL,             -- ORA LOCALE, non UTC
  timezone        VARCHAR(64) NOT NULL,
  duration_minutes INT NOT NULL,
  rules_json      LONGTEXT NOT NULL CHECK (json_valid(rules_json)),
  points          INT NOT NULL DEFAULT 1,
  -- ADR-044: non tutte le divisioni hanno un Online Day, e chi ce l'ha puo' non mostrarlo
  is_visible      TINYINT(1) NOT NULL DEFAULT 1,
  document_id     INT,                        -- il regolamento pubblicato di questa attivita'
  active_from     DATE NOT NULL,
  active_to       DATE,
  KEY ix_ra_div (division_id, is_visible),
  CONSTRAINT ck_ra_weekday CHECK (weekday BETWEEN 1 AND 7),
  CONSTRAINT fk_ra_division FOREIGN KEY (division_id) REFERENCES division(id),
  -- il documento dev'essere della STESSA divisione dell'attivita'
  CONSTRAINT fk_ra_document FOREIGN KEY (document_id, division_id)
      REFERENCES division_document (id, division_id)
) ENGINE=InnoDB ROW_FORMAT=DYNAMIC;

CREATE TABLE activity_cycle (
  id              INT AUTO_INCREMENT PRIMARY KEY,
  activity_id     INT NOT NULL,
  label           VARCHAR(64) NOT NULL,
  starts_on       DATE NOT NULL,
  ends_on         DATE NOT NULL,
  is_current      TINYINT(1) NOT NULL DEFAULT 0,
  current_key     INT GENERATED ALWAYS AS (IF(is_current=1, activity_id, NULL)) STORED,
  UNIQUE KEY uq_cycle (activity_id, label),
  UNIQUE KEY uq_cycle_current (current_key),
  CONSTRAINT ck_cycle_range CHECK (ends_on > starts_on),
  CONSTRAINT fk_cycle_activity FOREIGN KEY (activity_id) REFERENCES recurring_activity(id)
) ENGINE=InnoDB ROW_FORMAT=DYNAMIC;

CREATE TABLE activity_occurrence (
  id              INT AUTO_INCREMENT PRIMARY KEY,
  activity_id     INT NOT NULL,
  cycle_id        INT,
  occurs_on       DATE NOT NULL,
  window_from_utc DATETIME(3) NOT NULL,       -- risolta con la regola DST di quella data
  window_to_utc   DATETIME(3) NOT NULL,
  status          VARCHAR(12) NOT NULL DEFAULT 'scheduled',
  verified_at     DATETIME(3),
  note            VARCHAR(255),               -- perché è stata spostata o annullata
  UNIQUE KEY uq_occ (activity_id, occurs_on),
  KEY ix_occ_pending (status, window_to_utc),
  CONSTRAINT ck_occ_status CHECK (status IN ('scheduled','moved','cancelled','closed','verified')),
  CONSTRAINT fk_occ_activity FOREIGN KEY (activity_id) REFERENCES recurring_activity(id),
  CONSTRAINT fk_occ_cycle    FOREIGN KEY (cycle_id)    REFERENCES activity_cycle(id)
) ENGINE=InnoDB ROW_FORMAT=DYNAMIC;

CREATE TABLE member_activity_pref (
  vid             INT NOT NULL,
  activity_id     INT NOT NULL,
  auto_report     TINYINT(1) NOT NULL,
  set_at          DATETIME(3) NOT NULL,
  effective_from  DATETIME(3) NOT NULL,       -- §7.5.2: dalla PRIMA occorrenza dopo set_at
  PRIMARY KEY (vid, activity_id),
  CONSTRAINT fk_map_user     FOREIGN KEY (vid)         REFERENCES app_user(vid),
  CONSTRAINT fk_map_activity FOREIGN KEY (activity_id) REFERENCES recurring_activity(id)
) ENGINE=InnoDB ROW_FORMAT=DYNAMIC;

CREATE TABLE activity_participation (
  id              INT AUTO_INCREMENT PRIMARY KEY,
  occurrence_id   INT NOT NULL,
  vid             INT NOT NULL,
  role            VARCHAR(6) NOT NULL,        -- 'PILOT' | 'ATC'
  source          VARCHAR(12) NOT NULL,       -- 'auto' | 'manual'
  opted_in_at     DATETIME(3),
  status          VARCHAR(12) NOT NULL,
  minutes_counted INT,
  points_awarded  INT NOT NULL DEFAULT 0,
  verified_at     DATETIME(3),
  -- coda dispute: stesso lease della coda PIREP (§7.5.5)
  assigned_to_vid INT,
  lock_expires_at DATETIME(3),
  lock_token      CHAR(36),
  overridden_by_vid INT,
  override_reason VARCHAR(500),
  row_version     INT NOT NULL DEFAULT 0,
  UNIQUE KEY uq_ap (occurrence_id, vid, role),
  KEY ix_ap_member (vid, occurrence_id),                 -- "i miei OD"
  KEY ix_ap_queue (status, lock_expires_at),             -- coda dispute
  CONSTRAINT ck_ap_role   CHECK (role IN ('PILOT','ATC')),
  CONSTRAINT ck_ap_status CHECK (status IN ('enrolled','verifying','awarded','not_met','disputed','in_review')),
  -- ADR-033: nemmeno sul proprio Online Day
  CONSTRAINT ck_ap_self_assign CHECK (assigned_to_vid   IS NULL OR assigned_to_vid   <> vid),
  CONSTRAINT ck_ap_self_over   CHECK (overridden_by_vid IS NULL OR overridden_by_vid <> vid),
  CONSTRAINT fk_ap_occ  FOREIGN KEY (occurrence_id) REFERENCES activity_occurrence(id),
  CONSTRAINT fk_ap_user FOREIGN KEY (vid)           REFERENCES app_user(vid)
) ENGINE=InnoDB ROW_FORMAT=DYNAMIC;

CREATE TABLE activity_verification (    -- ogni ricalcolo si aggiunge, non sovrascrive
  id              INT AUTO_INCREMENT PRIMARY KEY,
  participation_id INT NOT NULL,
  computed_at     DATETIME(3) NOT NULL,
  minutes_counted INT,
  outcome         VARCHAR(12) NOT NULL,
  evidence_json   LONGTEXT NOT NULL CHECK (json_valid(evidence_json)),
  triggered_by    VARCHAR(12) NOT NULL,       -- 'schedule' | 'dispute' | 'staff'
  KEY ix_av_part (participation_id, computed_at),
  CONSTRAINT fk_av_part FOREIGN KEY (participation_id) REFERENCES activity_participation(id)
) ENGINE=InnoDB ROW_FORMAT=DYNAMIC;

-- ─── Archivio ATC (prerequisito di check 12, OD-ATC, esenzioni) ──────────────

CREATE TABLE atc_session_archive (      -- alimentata da polling: i dati NON si recuperano dopo
  id              BIGINT AUTO_INCREMENT PRIMARY KEY,
  -- id di sessione assegnato da IVAO (campo `id` del record ATC nel whazzup):
  -- e' l'identita' vera. Nullo solo per le righe archiviate prima del 27/08/2026,
  -- che l'archiver non aveva; l'UNIQUE ignora i NULL.
  ivao_session_id BIGINT,
  callsign        VARCHAR(16) NOT NULL,
  -- vid NOT NULL: senza il controllore nella chiave naturale, una posizione che
  -- passa di mano diventa una sessione sola e i minuti del secondo finiscono
  -- sul primo.
  vid             INT NOT NULL,
  position        VARCHAR(8),
  -- ora di connessione dichiarata da IVAO, non l'ora del polling
  started_at      DATETIME(3) NOT NULL,
  ended_at        DATETIME(3),
  -- centro della stazione al momento della sessione: prefiltro per la
  -- copertura ATC senza richiamare l'API IVAO, e non ricostruibile dopo
  center_lat      DOUBLE,
  center_lon      DOUBLE,
  source          VARCHAR(24) NOT NULL DEFAULT 'archiver',
  -- chiave naturale: rende l'importazione dall'archiver ripetibile senza
  -- duplicare (INSERT ... ON DUPLICATE KEY UPDATE ended_at = VALUES(ended_at)),
  -- che serve perche' una sessione si importa prima aperta e poi chiusa
  UNIQUE KEY ux_asa_session (ivao_session_id),
  UNIQUE KEY ux_asa_natural (callsign, vid, started_at),
  KEY ix_asa_window (started_at, ended_at),
  KEY ix_asa_vid (vid, started_at),
  KEY ix_asa_callsign (callsign, started_at)
) ENGINE=InnoDB ROW_FORMAT=DYNAMIC;

CREATE TABLE atc_sector_shape (         -- cache delle shape (territorio + check 12)
  callsign        VARCHAR(16) PRIMARY KEY,
  position        VARCHAR(8),
  region_map_json LONGTEXT CHECK (region_map_json IS NULL OR json_valid(region_map_json)),
  center_lat      DOUBLE, center_lon DOUBLE,
  bbox_min_lat    DOUBLE, bbox_min_lon DOUBLE,
  bbox_max_lat    DOUBLE, bbox_max_lon DOUBLE,
  fetched_at      DATETIME(3) NOT NULL,
  not_found       TINYINT(1) NOT NULL DEFAULT 0
) ENGINE=InnoDB ROW_FORMAT=DYNAMIC;

-- ─── Attività di volo ────────────────────────────────────────────────────────

CREATE TABLE pirep (
  id              INT AUTO_INCREMENT PRIMARY KEY,
  division_id     INT NOT NULL,
  tour_id         INT,
  leg_id          INT,
  event_id        INT,
  rotation_attempt_id INT,
  pilot_vid       INT NOT NULL,
  status          VARCHAR(16) NOT NULL,
  submitted_at    DATETIME(3) NOT NULL,
  -- il giorno del volo per il tetto giornaliero: calcolato in applicazione
  -- (CONVERT_TZ non è deterministico, quindi non può stare in una colonna generata)
  flown_day       DATE NOT NULL,
  match_quality   DECIMAL(5,2),
  is_unmatched    TINYINT(1) NOT NULL DEFAULT 0,
  is_diverted     TINYINT(1) NOT NULL DEFAULT 0,   -- ADR-042: la coda deve vederlo subito
  -- orari completi di data: un volo può scavalcare la mezzanotte.
  -- Con una diversion (ADR-042) sono il PRIMO decollo e l'ULTIMO atterraggio;
  -- gli orari di ogni tratta stanno in pirep_flight.
  tof_declared    DATETIME(3), ldg_declared DATETIME(3),
  tof_tracker     DATETIME(3), ldg_tracker  DATETIME(3),
  notes           TEXT,                        -- unico campo libero superstite
  assigned_to_vid INT, assigned_at DATETIME(3),
  lock_expires_at DATETIME(3), lock_token CHAR(36),
  decided_by_vid  INT, decided_at DATETIME(3), decision_comment TEXT,
  points_awarded  INT, points_formula_json LONGTEXT
                  CHECK (points_formula_json IS NULL OR json_valid(points_formula_json)),
  ruleset_version_id INT,                      -- congelato alla presa in carico
  feedback_sent_at DATETIME(3),
  row_version     INT NOT NULL DEFAULT 0,
  -- un solo PIREP APERTO per (pilota, leg): impedisce il doppio invio
  open_key        VARCHAR(48)
      GENERATED ALWAYS AS (IF(status IN ('submitted','auto_checking','ready_for_review','in_review','to_modify'),
                              CONCAT(pilot_vid,'|',leg_id), NULL)) STORED,
  UNIQUE KEY uq_pirep_open (open_key),
  KEY ix_pirep_queue  (division_id, status, submitted_at),
  KEY ix_pirep_lease  (division_id, status, lock_expires_at),
  KEY ix_pirep_mine   (pilot_vid, submitted_at),          -- "i miei PIREP"
  KEY ix_pirep_daily  (pilot_vid, flown_day),             -- CHK_18 per divisione
  KEY ix_pirep_daily2 (pilot_vid, tour_id, flown_day),    -- CHK_18 per tour
  KEY ix_pirep_leg    (leg_id, status),
  KEY ix_pirep_div    (division_id, is_diverted, submitted_at),
  CONSTRAINT ck_pirep_status CHECK (status IN ('submitted','auto_checking','ready_for_review','in_review','accepted','to_modify','rejected','withdrawn')),
  -- ADR-033: un validatore non prende in carico né decide un PIREP proprio
  CONSTRAINT ck_pirep_self_assign CHECK (assigned_to_vid IS NULL OR assigned_to_vid <> pilot_vid),
  CONSTRAINT ck_pirep_self_decide CHECK (decided_by_vid  IS NULL OR decided_by_vid  <> pilot_vid),
  CONSTRAINT fk_pirep_division FOREIGN KEY (division_id) REFERENCES division(id),
  CONSTRAINT fk_pirep_tour  FOREIGN KEY (tour_id)  REFERENCES tour(id),
  CONSTRAINT fk_pirep_leg   FOREIGN KEY (leg_id)   REFERENCES leg(id),
  CONSTRAINT fk_pirep_event FOREIGN KEY (event_id) REFERENCES event(id),
  CONSTRAINT fk_pirep_user  FOREIGN KEY (pilot_vid) REFERENCES app_user(vid),
  CONSTRAINT fk_pirep_rv    FOREIGN KEY (ruleset_version_id) REFERENCES ruleset_version(id)
) ENGINE=InnoDB ROW_FORMAT=DYNAMIC;

CREATE TABLE pirep_transition (         -- storico decisionale: niente sovrascritture
  id              BIGINT AUTO_INCREMENT PRIMARY KEY,
  pirep_id        INT NOT NULL,
  from_status     VARCHAR(16),
  to_status       VARCHAR(16) NOT NULL,
  actor_vid       INT,
  reason          VARCHAR(500),
  -- ADR-034: il ricorso arriva per mail, fuori dal sistema. Registrare il canale
  -- è ciò che permette di contare le revisioni invece di stimarle.
  channel         VARCHAR(8) NOT NULL DEFAULT 'portal',
  at              DATETIME(3) NOT NULL,
  KEY ix_pt (pirep_id, at),
  KEY ix_pt_chan (channel, at),
  CONSTRAINT ck_pt_channel CHECK (channel IN ('portal','email','system')),
  CONSTRAINT fk_pt_pirep FOREIGN KEY (pirep_id) REFERENCES pirep(id) ON DELETE CASCADE
) ENGINE=InnoDB ROW_FORMAT=DYNAMIC;

CREATE TABLE pirep_flight (             -- una riga per TRATTA: la diversion ne ha due (ADR-042)
  pirep_id        INT NOT NULL,
  seq             INT NOT NULL DEFAULT 1,
  dep_icao        CHAR(4) NOT NULL,
  arr_icao        CHAR(4) NOT NULL,       -- dove e' ATTERRATO, non dove voleva andare
  planned_arr_icao CHAR(4),               -- dove voleva andare, se diverso
  tof             DATETIME(3), ldg DATETIME(3),
  -- la tratta n+1 dichiara da quale tratta riparte: la FK composita in fondo
  -- pretende che la sua partenza sia l'arrivo di quella. Niente catene inventate.
  prev_seq        INT,
  divert_reason   VARCHAR(16),            -- weather|technical|atc|airport_closed|other
  divert_note     VARCHAR(500),
  callsign        VARCHAR(16),
  aircraft_type   VARCHAR(16),
  wake_turbulence CHAR(1),
  flight_rules    CHAR(1),
  equipment       VARCHAR(64),
  transponder     VARCHAR(16),
  pbn             VARCHAR(64),
  alternate       CHAR(4),
  alternate2      CHAR(4),
  cruising_level  VARCHAR(8),
  cruising_speed  VARCHAR(8),
  eobt            DATETIME(3),
  route_raw       TEXT,
  route_norm      TEXT,                  -- normalizzata per confronto
  route_hash      CHAR(64),              -- per ROUTE_COPY_PASTE e cache IFPS
  fpl_raw         TEXT,
  PRIMARY KEY (pirep_id, seq),
  UNIQUE KEY uq_pf_arr (pirep_id, seq, arr_icao),   -- bersaglio della FK di concatenamento
  KEY ix_pf_route (route_hash),
  CONSTRAINT ck_pf_prev   CHECK ((seq = 1) = (prev_seq IS NULL)),
  CONSTRAINT ck_pf_divert CHECK (divert_reason IS NULL OR divert_reason IN
                                 ('weather','technical','atc','airport_closed','other')),
  -- una diversion ha un motivo, e un motivo senza diversion non ha senso
  CONSTRAINT ck_pf_divmatch CHECK ((planned_arr_icao IS NOT NULL AND planned_arr_icao <> arr_icao)
                                   = (divert_reason IS NOT NULL)),
  CONSTRAINT fk_pf_pirep FOREIGN KEY (pirep_id) REFERENCES pirep(id) ON DELETE CASCADE,
  -- IL vincolo della diversion: si riparte da dove si e' atterrati
  CONSTRAINT fk_pf_chain FOREIGN KEY (pirep_id, prev_seq, dep_icao)
      REFERENCES pirep_flight (pirep_id, seq, arr_icao)
) ENGINE=InnoDB ROW_FORMAT=DYNAMIC;

CREATE TABLE pirep_session (            -- aggancio alle sessioni del tracker
  id              BIGINT AUTO_INCREMENT PRIMARY KEY,
  pirep_id        INT NOT NULL,
  division_id     INT NOT NULL,         -- ERA MANCANTE: il vincolo non si creava
  ivao_session_id BIGINT NOT NULL,
  seq             INT NOT NULL DEFAULT 1,
  flight_seq      INT NOT NULL DEFAULT 1,   -- a quale tratta appartiene (ADR-042)
  -- la sessione è "occupata" solo dai PIREP non ritirati/non rigettati:
  -- così una leg riportata sulla leg sbagliata si può correggere
  claim_key       VARCHAR(48)
      GENERATED ALWAYS AS (IF(pirep_id IS NOT NULL,
                              CONCAT(division_id,'|',ivao_session_id), NULL)) STORED,
  UNIQUE KEY uq_ps (pirep_id, ivao_session_id),
  KEY ix_ps_session (division_id, ivao_session_id),
  CONSTRAINT fk_ps_pirep  FOREIGN KEY (pirep_id) REFERENCES pirep(id) ON DELETE CASCADE,
  CONSTRAINT fk_ps_flight FOREIGN KEY (pirep_id, flight_seq) REFERENCES pirep_flight (pirep_id, seq)
) ENGINE=InnoDB ROW_FORMAT=DYNAMIC;

CREATE TABLE session_claim (            -- l'occupazione vera, revocabile
  division_id     INT NOT NULL,
  ivao_session_id BIGINT NOT NULL,
  pirep_id        INT NOT NULL,
  claimed_at      DATETIME(3) NOT NULL,
  PRIMARY KEY (division_id, ivao_session_id),
  KEY ix_sc_pirep (pirep_id),
  CONSTRAINT fk_sc_pirep FOREIGN KEY (pirep_id) REFERENCES pirep(id) ON DELETE CASCADE
) ENGINE=InnoDB ROW_FORMAT=DYNAMIC;

CREATE TABLE pirep_procedure (          -- §7.2.3 campi del modulo
  pirep_id        INT NOT NULL,
  kind            VARCHAR(8) NOT NULL,   -- 'SID' | 'STAR' | 'IAP'
  designator      VARCHAR(16),
  runway          VARCHAR(6),
  PRIMARY KEY (pirep_id, kind),
  CONSTRAINT ck_pp_kind CHECK (kind IN ('SID','STAR','IAP')),
  CONSTRAINT fk_pp_pirep FOREIGN KEY (pirep_id) REFERENCES pirep(id) ON DELETE CASCADE
) ENGINE=InnoDB ROW_FORMAT=DYNAMIC;

CREATE TABLE pirep_disconnection (
  id              BIGINT AUTO_INCREMENT PRIMARY KEY,
  pirep_id        INT NOT NULL,
  from_utc        DATETIME(3) NOT NULL,
  to_utc          DATETIME(3) NOT NULL,
  reason          VARCHAR(255),
  declared        TINYINT(1) NOT NULL DEFAULT 1,   -- 0 = rilevata, non dichiarata
  KEY ix_pd (pirep_id),
  CONSTRAINT ck_pd_range CHECK (to_utc >= from_utc),
  CONSTRAINT fk_pd_pirep FOREIGN KEY (pirep_id) REFERENCES pirep(id) ON DELETE CASCADE
) ENGINE=InnoDB ROW_FORMAT=DYNAMIC;

CREATE TABLE pirep_atc_contact (
  pirep_id        INT NOT NULL,
  callsign        VARCHAR(16) NOT NULL,
  was_online      TINYINT(1),             -- verificato contro atc_session_archive
  PRIMARY KEY (pirep_id, callsign),
  CONSTRAINT fk_pac_pirep FOREIGN KEY (pirep_id) REFERENCES pirep(id) ON DELETE CASCADE
) ENGINE=InnoDB ROW_FORMAT=DYNAMIC;

CREATE TABLE pirep_exemption (          -- §7.2.4 esenzioni con perimetro
  id              BIGINT AUTO_INCREMENT PRIMARY KEY,
  pirep_id        INT NOT NULL,
  kind            VARCHAR(32) NOT NULL,  -- es. 'atc_high_speed'
  granted_by_atc  VARCHAR(64),
  verified        TINYINT(1),            -- la posizione dichiarata era davvero online?
  KEY ix_pe (pirep_id),
  CONSTRAINT fk_pe_pirep FOREIGN KEY (pirep_id) REFERENCES pirep(id) ON DELETE CASCADE
) ENGINE=InnoDB ROW_FORMAT=DYNAMIC;

CREATE TABLE pirep_manoeuvre_ack (      -- il pilota conferma le manovre richieste
  pirep_id        INT NOT NULL,
  leg_manoeuvre_id INT NOT NULL,
  declared        TINYINT(1) NOT NULL,
  detected        TINYINT(1),            -- esito automatico, NULL = non valutabile
  PRIMARY KEY (pirep_id, leg_manoeuvre_id),
  CONSTRAINT fk_pma_pirep FOREIGN KEY (pirep_id) REFERENCES pirep(id) ON DELETE CASCADE,
  CONSTRAINT fk_pma_lm    FOREIGN KEY (leg_manoeuvre_id) REFERENCES leg_manoeuvre(id)
) ENGINE=InnoDB ROW_FORMAT=DYNAMIC;

-- ─── Validazione ─────────────────────────────────────────────────────────────

CREATE TABLE validator_agent (
  id              INT AUTO_INCREMENT PRIMARY KEY,
  division_id     INT NOT NULL,
  name            VARCHAR(120) NOT NULL,
  owner_vid       INT,
  token_hash      CHAR(64) NOT NULL,
  engine_version  VARCHAR(32),
  navdata_cycle   VARCHAR(8),
  last_seen_at    DATETIME(3),
  is_enabled      TINYINT(1) NOT NULL DEFAULT 1,
  UNIQUE KEY uq_agent_token (token_hash),
  CONSTRAINT fk_agent_division FOREIGN KEY (division_id) REFERENCES division(id)
) ENGINE=InnoDB ROW_FORMAT=DYNAMIC;

CREATE TABLE agent_capability (         -- era capabilities_csv: non filtrabile
  agent_id        INT NOT NULL,
  capability      VARCHAR(16) NOT NULL,  -- 'A' | 'B' | 'C'
  PRIMARY KEY (agent_id, capability),
  KEY ix_ac_cap (capability),
  CONSTRAINT fk_ac_agent FOREIGN KEY (agent_id) REFERENCES validator_agent(id) ON DELETE CASCADE
) ENGINE=InnoDB ROW_FORMAT=DYNAMIC;

CREATE TABLE validation_report (
  id              BIGINT AUTO_INCREMENT PRIMARY KEY,
  pirep_id        INT NOT NULL,
  overall         VARCHAR(8) NOT NULL,
  created_at      DATETIME(3) NOT NULL,
  updated_at      DATETIME(3) NOT NULL,
  UNIQUE KEY uq_vr_pirep (pirep_id),     -- un report per PIREP, aggiornato per stadi
  CONSTRAINT ck_vr_overall CHECK (overall IN ('pass','warn','fail','partial')),
  CONSTRAINT fk_vr_pirep FOREIGN KEY (pirep_id) REFERENCES pirep(id) ON DELETE CASCADE
) ENGINE=InnoDB ROW_FORMAT=DYNAMIC;

CREATE TABLE validation_report_stage (  -- idempotenza per stadio
  report_id       BIGINT NOT NULL,
  stage           CHAR(1) NOT NULL,      -- 'A' | 'B' | 'C'
  agent_id        INT,
  engine_version  VARCHAR(32),
  navdata_cycle   VARCHAR(8),
  status          VARCHAR(12) NOT NULL,
  completed_at    DATETIME(3),
  PRIMARY KEY (report_id, stage),
  CONSTRAINT ck_vrs_stage  CHECK (stage IN ('A','B','C')),
  CONSTRAINT ck_vrs_status CHECK (status IN ('pending','running','done','failed','unavailable','skipped')),
  CONSTRAINT fk_vrs_report FOREIGN KEY (report_id) REFERENCES validation_report(id) ON DELETE CASCADE
) ENGINE=InnoDB ROW_FORMAT=DYNAMIC;

-- payload e geometrie separati dal verdetto: crescono di GB, si archiviano a parte
CREATE TABLE validation_payload (
  report_id       BIGINT PRIMARY KEY,
  payload_json    LONGTEXT CHECK (payload_json IS NULL OR json_valid(payload_json)),
  geometry_gz     LONGBLOB,              -- traccia/profilo compressi
  payload_schema_version SMALLINT NOT NULL DEFAULT 1,
  bytes           INT,
  CONSTRAINT fk_vp_report FOREIGN KEY (report_id) REFERENCES validation_report(id) ON DELETE CASCADE
) ENGINE=InnoDB ROW_FORMAT=DYNAMIC;

CREATE TABLE reason_code (
  id              INT AUTO_INCREMENT PRIMARY KEY,
  code            VARCHAR(48) NOT NULL,
  division_id     INT,
  category        VARCHAR(32),
  label_it        VARCHAR(190),
  label_en        VARCHAR(190),
  default_severity VARCHAR(8),
  is_mapped       TINYINT(1) NOT NULL DEFAULT 1,   -- 0 = creato al volo, da rivedere
  is_active       TINYINT(1) NOT NULL DEFAULT 1,
  UNIQUE KEY uq_rc_code (code),
  CONSTRAINT ck_rc_sev CHECK (default_severity IS NULL OR default_severity IN ('info','warning','fail'))
) ENGINE=InnoDB ROW_FORMAT=DYNAMIC;

CREATE TABLE validation_finding (
  id              BIGINT AUTO_INCREMENT PRIMARY KEY,
  report_id       BIGINT NOT NULL,
  -- dimensioni denormalizzate: le statistiche di §10.2 non devono fare tripli join
  pirep_id        INT NOT NULL,
  tour_id         INT,
  pilot_vid       INT NOT NULL,
  occurred_on     DATE NOT NULL,
  check_code      VARCHAR(48) NOT NULL,
  outcome         VARCHAR(12) NOT NULL,  -- pass|warning|fail|unavailable|skipped
  severity        VARCHAR(8),
  reason_code     VARCHAR(48),
  skipped_at_level VARCHAR(10),          -- chi ha spento il check, e a quale livello
  detail_json     LONGTEXT CHECK (detail_json IS NULL OR json_valid(detail_json)),
  KEY ix_vf_report (report_id),
  KEY ix_vf_stat   (tour_id, reason_code, occurred_on),
  KEY ix_vf_pilot  (pilot_vid, occurred_on),
  KEY ix_vf_check  (check_code, outcome),
  CONSTRAINT ck_vf_outcome CHECK (outcome IN ('pass','warning','fail','unavailable','skipped')),
  CONSTRAINT fk_vf_report FOREIGN KEY (report_id) REFERENCES validation_report(id) ON DELETE CASCADE,
  CONSTRAINT fk_vf_reason FOREIGN KEY (reason_code) REFERENCES reason_code(code)
) ENGINE=InnoDB ROW_FORMAT=DYNAMIC;

CREATE TABLE validation_job (
  id              BIGINT AUTO_INCREMENT PRIMARY KEY,
  pirep_id        INT NOT NULL,
  stage           CHAR(1) NOT NULL,      -- 'A' | 'B' | 'C'  (mai 'core'/'eurocontrol')
  state           VARCHAR(12) NOT NULL,
  agent_id        INT,
  lease_until     DATETIME(3),
  available_at    DATETIME(3) NOT NULL,  -- backoff
  attempts        INT NOT NULL DEFAULT 0,
  last_error      TEXT,
  ifps_key        CHAR(64),              -- stadio C: chiave della cache
  requested_at    DATETIME(3) NOT NULL,
  UNIQUE KEY uq_vj (pirep_id, stage),
  KEY ix_vj_claim (state, stage, available_at),
  KEY ix_vj_reaper (state, lease_until),
  CONSTRAINT ck_vj_stage CHECK (stage IN ('A','B','C')),
  CONSTRAINT ck_vj_state CHECK (state IN ('queued','leased','done','failed','abandoned')),
  CONSTRAINT fk_vj_pirep FOREIGN KEY (pirep_id) REFERENCES pirep(id) ON DELETE CASCADE,
  CONSTRAINT fk_vj_agent FOREIGN KEY (agent_id) REFERENCES validator_agent(id)
) ENGINE=InnoDB ROW_FORMAT=DYNAMIC;

CREATE TABLE ifps_cache (
  fpl_hash        BINARY(32) NOT NULL,
  airac_cycle     VARCHAR(8) NOT NULL,
  day_class       VARCHAR(8) NOT NULL,   -- 'weekday' | 'weekend' | 'holiday'
  eobt_hour       TINYINT NOT NULL,
  verdict         VARCHAR(12) NOT NULL,
  messages_json   LONGTEXT CHECK (messages_json IS NULL OR json_valid(messages_json)),
  computed_at     DATETIME(3) NOT NULL,
  expires_at      DATETIME(3) NOT NULL,
  hits            INT NOT NULL DEFAULT 0,
  PRIMARY KEY (fpl_hash, airac_cycle, day_class, eobt_hour),
  KEY ix_ifps_exp (expires_at)
) ENGINE=InnoDB ROW_FORMAT=DYNAMIC;

-- ─── Dossier e progressi ─────────────────────────────────────────────────────

CREATE TABLE pilot_record (
  id              BIGINT AUTO_INCREMENT PRIMARY KEY,
  division_id     INT NOT NULL,
  pilot_vid       INT NOT NULL,
  occurred_on     DATE NOT NULL,
  tour_id         INT, leg_id INT, pirep_id INT,
  severity        VARCHAR(14) NOT NULL,
  suggested_severity VARCHAR(14),
  deviation_reason VARCHAR(500),
  note            TEXT,
  expires_on      DATE,                  -- decadenza warning (§7.6.1)
  -- ADR-041: il conteggio è permanente, il testo no. Quando la potatura passa,
  -- note e motivazioni si svuotano e questa data dice che è successo: così
  -- «nessuna nota» non si confonde con «nota cancellata».
  pruned_at       DATETIME(3),
  is_imported     TINYINT(1) NOT NULL DEFAULT 0,
  created_by_vid  INT,
  created_at      DATETIME(3) NOT NULL,
  KEY ix_pr_dossier (pilot_vid, tour_id, severity, expires_on),
  KEY ix_pr_hist    (pilot_vid, severity, occurred_on),   -- «tre anni fa, quanti warning?»
  KEY ix_pr_time    (division_id, pilot_vid, occurred_on),
  CONSTRAINT ck_pr_sev CHECK (severity IN ('info','warning','final_warning','rejection')),
  CONSTRAINT fk_pr_user  FOREIGN KEY (pilot_vid) REFERENCES app_user(vid),
  CONSTRAINT fk_pr_pirep FOREIGN KEY (pirep_id)  REFERENCES pirep(id) ON DELETE SET NULL
) ENGINE=InnoDB ROW_FORMAT=DYNAMIC;

CREATE TABLE pilot_record_reason (
  record_id       BIGINT NOT NULL,
  reason_code     VARCHAR(48) NOT NULL,
  PRIMARY KEY (record_id, reason_code),
  CONSTRAINT fk_prr_record FOREIGN KEY (record_id)   REFERENCES pilot_record(id) ON DELETE CASCADE,
  CONSTRAINT fk_prr_reason FOREIGN KEY (reason_code) REFERENCES reason_code(code)
) ENGINE=InnoDB ROW_FORMAT=DYNAMIC;

CREATE TABLE tour_enrolment (           -- l'iscrizione: prima non esisteva
  pilot_vid       INT NOT NULL,
  tour_id         INT NOT NULL,
  tour_kind       VARCHAR(10) NOT NULL DEFAULT 'standalone',  -- ci si iscrive al subtour, non al padre
  enrolled_at     DATETIME(3) NOT NULL,
  withdrawn_at    DATETIME(3),
  PRIMARY KEY (pilot_vid, tour_id),
  KEY ix_enr_tour (tour_id, withdrawn_at),        -- lista destinatari per le notifiche
  CONSTRAINT ck_enr_kind CHECK (tour_kind IN ('standalone','subtour')),
  CONSTRAINT fk_enr_user FOREIGN KEY (pilot_vid) REFERENCES app_user(vid),
  CONSTRAINT fk_enr_tour FOREIGN KEY (tour_id)   REFERENCES tour(id),
  CONSTRAINT fk_enr_kind FOREIGN KEY (tour_id, tour_kind) REFERENCES tour(id, kind)
) ENGINE=InnoDB ROW_FORMAT=DYNAMIC;

CREATE TABLE pilot_tour_progress (
  pilot_vid       INT NOT NULL,
  tour_id         INT NOT NULL,
  current_leg     INT,
  accepted_legs   INT NOT NULL DEFAULT 0,
  pending_legs    INT NOT NULL DEFAULT 0,
  rejected_legs   INT NOT NULL DEFAULT 0,
  to_modify_legs  INT NOT NULL DEFAULT 0,
  completed_subtours INT NOT NULL DEFAULT 0,   -- valorizzato solo sulle righe di un contenitore
  points          INT NOT NULL DEFAULT 0,
  completed_at    DATETIME(3),
  row_version     INT NOT NULL DEFAULT 0,
  updated_at      DATETIME(3) NOT NULL,
  PRIMARY KEY (pilot_vid, tour_id),
  KEY ix_ptp_tour (tour_id, completed_at),
  CONSTRAINT fk_ptp_tour FOREIGN KEY (tour_id) REFERENCES tour(id)
) ENGINE=InnoDB ROW_FORMAT=DYNAMIC;

CREATE TABLE pilot_leg_state (          -- quale leg è sbloccata, quale è un buco
  pilot_vid       INT NOT NULL,
  leg_id          INT NOT NULL,
  state           VARCHAR(12) NOT NULL,  -- locked|available|reported|accepted|to_refly
  updated_at      DATETIME(3) NOT NULL,
  PRIMARY KEY (pilot_vid, leg_id),
  KEY ix_pls_leg (leg_id, state),
  CONSTRAINT ck_pls CHECK (state IN ('locked','available','reported','accepted','to_refly')),
  CONSTRAINT fk_pls_leg FOREIGN KEY (leg_id) REFERENCES leg(id) ON DELETE CASCADE
) ENGINE=InnoDB ROW_FORMAT=DYNAMIC;

CREATE TABLE pilot_rotation_attempt (   -- abbandono e riapertura: prima impossibili
  id              INT AUTO_INCREMENT PRIMARY KEY,
  pilot_vid       INT NOT NULL,
  rotation_id     INT NOT NULL,
  attempt_no      INT NOT NULL,
  status          VARCHAR(12) NOT NULL,
  opened_at       DATETIME(3) NOT NULL,
  opened_on_day   DATE NOT NULL,
  completed_at    DATETIME(3),
  abandoned_at    DATETIME(3),
  open_key        VARCHAR(32)
      GENERATED ALWAYS AS (IF(status='open', CONCAT(pilot_vid,'|',rotation_id), NULL)) STORED,
  UNIQUE KEY uq_pra (pilot_vid, rotation_id, attempt_no),
  UNIQUE KEY uq_pra_open (open_key),     -- un solo tentativo aperto alla volta
  CONSTRAINT ck_pra CHECK (status IN ('open','completed','abandoned')),
  CONSTRAINT fk_pra_rot FOREIGN KEY (rotation_id) REFERENCES rotation(id)
) ENGINE=InnoDB ROW_FORMAT=DYNAMIC;

ALTER TABLE pirep ADD CONSTRAINT fk_pirep_attempt
  FOREIGN KEY (rotation_attempt_id) REFERENCES pilot_rotation_attempt(id);

-- ─── Eventi: partecipazione ──────────────────────────────────────────────────

CREATE TABLE event_participation (
  id              INT AUTO_INCREMENT PRIMARY KEY,
  event_id        INT NOT NULL,
  vid             INT NOT NULL,
  role            VARCHAR(6) NOT NULL,        -- PILOT e ATC: award distinti (§7.3)
  status          VARCHAR(12) NOT NULL,
  pirep_id        INT,                        -- se la partecipazione nasce da un volo
  evidence_json   LONGTEXT CHECK (evidence_json IS NULL OR json_valid(evidence_json)),
  points          INT NOT NULL DEFAULT 0,
  UNIQUE KEY uq_ep (event_id, vid, role),
  KEY ix_ep_member (vid, event_id),           -- "i miei eventi"
  CONSTRAINT ck_ep_role CHECK (role IN ('PILOT','ATC')),
  CONSTRAINT fk_ep_event FOREIGN KEY (event_id) REFERENCES event(id),
  CONSTRAINT fk_ep_user  FOREIGN KEY (vid)      REFERENCES app_user(vid),
  CONSTRAINT fk_ep_pirep FOREIGN KEY (pirep_id) REFERENCES pirep(id) ON DELETE SET NULL
) ENGINE=InnoDB ROW_FORMAT=DYNAMIC;

-- ─── Award e punti ───────────────────────────────────────────────────────────

CREATE TABLE award_catalog (
  ivao_award_id   INT PRIMARY KEY,
  name            VARCHAR(160) NOT NULL,
  description     TEXT,
  icon_url        VARCHAR(255),
  synced_at       DATETIME(3) NOT NULL
) ENGINE=InnoDB ROW_FORMAT=DYNAMIC;

CREATE TABLE award_link (
  id              INT AUTO_INCREMENT PRIMARY KEY,
  division_id     INT NOT NULL,
  ivao_award_id   INT NOT NULL,
  scope           VARCHAR(20) NOT NULL,       -- tour_completion | activity_threshold | event_threshold
  role            VARCHAR(6),                 -- PILOT/ATC per gli award evento
  tour_id         INT, activity_id INT, cycle_id INT,
  tour_kind       VARCHAR(10),                -- l'award sta sul padre o sul tour singolo, mai sul subtour
  threshold_points INT,
  criteria_json   LONGTEXT CHECK (criteria_json IS NULL OR json_valid(criteria_json)),
  is_active       TINYINT(1) NOT NULL DEFAULT 1,
  KEY ix_al_scope (division_id, scope, is_active),
  CONSTRAINT ck_al_scope CHECK (
      (scope='tour_completion'    AND tour_id IS NOT NULL) OR
      (scope='activity_threshold' AND activity_id IS NOT NULL AND threshold_points IS NOT NULL) OR
      (scope='event_threshold'    AND threshold_points IS NOT NULL)),
  CONSTRAINT ck_al_tourkind CHECK (tour_id IS NULL OR tour_kind IN ('standalone','container')),
  CONSTRAINT fk_al_award    FOREIGN KEY (ivao_award_id) REFERENCES award_catalog(ivao_award_id),
  CONSTRAINT fk_al_tour     FOREIGN KEY (tour_id)     REFERENCES tour(id),
  CONSTRAINT fk_al_tourkind FOREIGN KEY (tour_id, tour_kind) REFERENCES tour(id, kind),
  CONSTRAINT fk_al_activity FOREIGN KEY (activity_id) REFERENCES recurring_activity(id),
  CONSTRAINT fk_al_cycle    FOREIGN KEY (cycle_id)    REFERENCES activity_cycle(id)
) ENGINE=InnoDB ROW_FORMAT=DYNAMIC;

CREATE TABLE award_proposal (
  id              INT AUTO_INCREMENT PRIMARY KEY,
  award_link_id   INT NOT NULL,
  pilot_vid       INT NOT NULL,
  attempt_no      INT NOT NULL DEFAULT 1,     -- un 'declined' non blocca per sempre
  status          VARCHAR(12) NOT NULL,
  evidence_json   LONGTEXT CHECK (evidence_json IS NULL OR json_valid(evidence_json)),
  computed_at     DATETIME(3) NOT NULL,
  mailed_at       DATETIME(3),
  granted_on      DATE, granted_by_vid INT,
  revoked_on      DATE, revoke_reason VARCHAR(255),
  UNIQUE KEY uq_ap (award_link_id, pilot_vid, attempt_no),
  KEY ix_ap_member (pilot_vid, status),       -- "i miei award"
  KEY ix_ap_queue  (status, computed_at),
  CONSTRAINT ck_awp_status CHECK (status IN ('eligible','proposed','mail_sent','granted','declined','revoked')),
  CONSTRAINT fk_awp_link FOREIGN KEY (award_link_id) REFERENCES award_link(id),
  CONSTRAINT fk_awp_user FOREIGN KEY (pilot_vid)     REFERENCES app_user(vid)
) ENGINE=InnoDB ROW_FORMAT=DYNAMIC;

CREATE TABLE points_ledger (
  id              BIGINT AUTO_INCREMENT PRIMARY KEY,
  division_id     INT NOT NULL,
  vid             INT NOT NULL,
  source          VARCHAR(24) NOT NULL,       -- 'od' | 'event' | 'tour' | 'legacy'
  source_ref      VARCHAR(64) NOT NULL,       -- id occorrenza / evento / tour
  role            VARCHAR(6),
  cycle_id        INT,
  points          INT NOT NULL,               -- può essere negativo: storno
  reverses_id     BIGINT,                     -- storno di quale riga
  occurred_on     DATE NOT NULL,
  is_imported     TINYINT(1) NOT NULL DEFAULT 0,
  note            VARCHAR(255),
  created_at      DATETIME(3) NOT NULL,
  UNIQUE KEY uq_pl (vid, source, source_ref, role, cycle_id, reverses_id),
  KEY ix_pl_cycle (cycle_id, vid),            -- soglie award
  KEY ix_pl_member (vid, occurred_on),
  CONSTRAINT fk_pl_user  FOREIGN KEY (vid)      REFERENCES app_user(vid),
  CONSTRAINT fk_pl_cycle FOREIGN KEY (cycle_id) REFERENCES activity_cycle(id),
  CONSTRAINT fk_pl_rev   FOREIGN KEY (reverses_id) REFERENCES points_ledger(id)
) ENGINE=InnoDB ROW_FORMAT=DYNAMIC;

-- ─── Infrastruttura ──────────────────────────────────────────────────────────

CREATE TABLE outbox_message (
  id              BIGINT AUTO_INCREMENT PRIMARY KEY,
  type            VARCHAR(48) NOT NULL,
  to_vid          INT,                         -- destinatario, non solo l'indirizzo
  to_addr         VARCHAR(190) NOT NULL,
  lang            VARCHAR(5) NOT NULL DEFAULT 'en',
  subject         VARCHAR(255) NOT NULL,
  body_html       LONGTEXT NOT NULL,
  dedupe_key      VARCHAR(190) NOT NULL,
  status          VARCHAR(12) NOT NULL DEFAULT 'pending',
  attempts        INT NOT NULL DEFAULT 0,
  available_at    DATETIME(3) NOT NULL,        -- backoff
  locked_until    DATETIME(3),                 -- lease: cron sovrapposti non duplicano
  lock_token      CHAR(36),
  created_at      DATETIME(3) NOT NULL,
  sent_at         DATETIME(3),
  last_error      TEXT,
  UNIQUE KEY uq_ob_dedupe (dedupe_key),
  KEY ix_ob_claim (status, available_at, locked_until),
  CONSTRAINT ck_ob_status CHECK (status IN ('pending','sending','sent','failed','cancelled'))
) ENGINE=InnoDB ROW_FORMAT=DYNAMIC;

CREATE TABLE idempotency_record (       -- il retry restituisce il risultato, non 409
  key_hash        BINARY(32) PRIMARY KEY,
  endpoint        VARCHAR(120) NOT NULL,
  actor_vid       INT,
  response_json   LONGTEXT CHECK (response_json IS NULL OR json_valid(response_json)),
  created_at      DATETIME(3) NOT NULL,
  expires_at      DATETIME(3) NOT NULL,
  KEY ix_idem_exp (expires_at)
) ENGINE=InnoDB ROW_FORMAT=DYNAMIC;

CREATE TABLE retention_run (           -- ADR-038: una potatura di cui non si sa nulla fa paura
  id              INT AUTO_INCREMENT PRIMARY KEY,
  division_id     INT NOT NULL,
  scope           VARCHAR(12) NOT NULL,       -- 'tours' | 'online_day'
  cutoff          DATE NOT NULL,              -- tutto cio che finisce prima e' stato potato
  dry_run         TINYINT(1) NOT NULL DEFAULT 0,
  deleted_json    LONGTEXT NOT NULL CHECK (json_valid(deleted_json)),  -- righe per tabella
  started_at      DATETIME(3) NOT NULL,
  finished_at     DATETIME(3),
  KEY ix_rr (division_id, scope, started_at),
  CONSTRAINT ck_rr_scope CHECK (scope IN ('tours','online_day')),
  CONSTRAINT fk_rr_div   FOREIGN KEY (division_id) REFERENCES division(id)
) ENGINE=InnoDB ROW_FORMAT=DYNAMIC;

CREATE TABLE audit_log (
  id              BIGINT AUTO_INCREMENT,
  at              DATETIME(3) NOT NULL,
  division_id     INT,
  actor_vid       INT,
  entity          VARCHAR(48) NOT NULL,
  entity_id       BIGINT,
  action          VARCHAR(32) NOT NULL,
  before_json     LONGTEXT CHECK (before_json IS NULL OR json_valid(before_json)),
  after_json      LONGTEXT CHECK (after_json  IS NULL OR json_valid(after_json)),
  ip              VARBINARY(16),
  PRIMARY KEY (id, at),                        -- at nella PK: partizionabile per data
  KEY ix_audit_entity (entity, entity_id, at),
  KEY ix_audit_actor  (actor_vid, at),
  KEY ix_audit_time   (at)
) ENGINE=InnoDB ROW_FORMAT=DYNAMIC;

CREATE TABLE dossier_access_log (       -- gli accessi al dossier vanno tracciati (§11.2)
  id              BIGINT AUTO_INCREMENT PRIMARY KEY,
  at              DATETIME(3) NOT NULL,
  actor_vid       INT NOT NULL,
  subject_vid     INT NOT NULL,
  KEY ix_dal (subject_vid, at),
  KEY ix_dal_time (at)
) ENGINE=InnoDB ROW_FORMAT=DYNAMIC;
