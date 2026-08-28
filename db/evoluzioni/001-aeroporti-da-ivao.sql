-- =============================================================================
--  001 — La cache aeroporti passa da OurAirports all'API IVAO (ADR-049)
--
--  Da applicare a un database gia' creato con una versione precedente di
--  schema.sql. Su un database nuovo non serve: schema.sql e' gia' aggiornato.
--
--      mariadb <db> < db/evoluzioni/001-aeroporti-da-ivao.sql
--
--  Le due tabelle sono una CACHE: si svuotano senza perdere nulla, il primo
--  avvio le riempie di nuovo dalla fonte.
-- =============================================================================

DELETE FROM runway_cache;
DELETE FROM airport_cache;

ALTER TABLE airport_cache
  ADD COLUMN magnetic_var        DECIMAL(5,1)          AFTER elevation_ft,
  ADD COLUMN transition_altitude INT                   AFTER magnetic_var,
  ADD COLUMN center_id           CHAR(4)               AFTER transition_altitude,
  ADD COLUMN is_military         TINYINT(1) NOT NULL DEFAULT 0 AFTER center_id,
  ADD COLUMN is_active           TINYINT(1) NOT NULL DEFAULT 1 AFTER is_military,
  ADD KEY ix_ap_center (center_id);

ALTER TABLE runway_cache
  CHANGE COLUMN heading_deg bearing_mag_deg DECIMAL(5,1),
  ADD COLUMN width_ft     INT AFTER length_ft,
  ADD COLUMN elevation_ft INT AFTER width_ft;
