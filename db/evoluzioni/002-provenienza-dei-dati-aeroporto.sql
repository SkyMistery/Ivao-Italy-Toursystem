-- =============================================================================
--  002 — Da dove viene ogni riga della cache aeroporti (ADR-049, rettifica)
--
--  OurAirports torna come COMPLEMENTO di IVAO: riempie i campi che IVAO non ha
--  e aggiunge gli aeroporti che IVAO non conosce. Serve quindi sapere, riga per
--  riga, quale delle due fonti l'ha prodotta — perche' un aeroporto che IVAO
--  non conosce e' un dato di cui l'authoring deve avvisare.
-- =============================================================================

ALTER TABLE airport_cache
  ADD COLUMN source VARCHAR(12) NOT NULL DEFAULT 'ivao' AFTER is_active,
  ADD CONSTRAINT ck_ap_source CHECK (source IN ('ivao','ourairports'));

ALTER TABLE runway_cache
  ADD COLUMN source VARCHAR(12) NOT NULL DEFAULT 'ivao' AFTER elevation_ft,
  ADD CONSTRAINT ck_rwy_source CHECK (source IN ('ivao','ourairports'));
