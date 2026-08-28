-- =============================================================================
--  Prova degli invarianti dello schema
--
--  Ogni blocco tenta PRIMA la violazione (che deve fallire con un errore del
--  server) e POI il caso legittimo (che deve passare). Si esegue con --force
--  su un database appena creato da schema.sql:
--
--      mariadb <db> --force < invarianti.test.sql
--
--  Esito atteso: 40 statement respinti dal server, e i conteggi finali corretti.
--  I codici sono 4025 (CHECK), 1452 e 1451 (chiavi esterne), 1062 (unicita').
--  Provato su MariaDB 11.4 in container, che e' la versione del Plesk.
-- =============================================================================

INSERT INTO division (id,code,name,timezone,settings_json,created_at) VALUES (1,'IT','IVAO Italy','Europe/Rome','{}',NOW(3));
INSERT INTO app_user (vid,division_id,created_at) VALUES (663929,1,NOW(3)),(999999,1,NOW(3));
INSERT INTO season (id,division_id,year,name,status,created_at) VALUES (1,1,2027,'2027','planning',NOW(3));
INSERT INTO ruleset (id,division_id,name,scope) VALUES (1,1,'IT generale','division');
INSERT INTO tour (id,division_id,season_id,slug,name,status,starts_on,ends_on) VALUES (1,1,1,'dang','Dangerous 2027','published','2027-01-01','2027-12-31');
INSERT INTO rotation (id,tour_id,seq) VALUES (1,1,1);
INSERT INTO leg (id,tour_id,rotation_id,leg_no,seq_in_rotation,dep_icao,arr_icao) VALUES (1,1,1,1,1,'LIRF','LIML');

SELECT '--- 1. due PIREP APERTI sulla stessa leg ---' AS test;
INSERT INTO pirep (id,division_id,tour_id,leg_id,pilot_vid,status,submitted_at,flown_day) VALUES (1,1,1,1,663929,'submitted',NOW(3),'2027-03-01');
INSERT INTO pirep (id,division_id,tour_id,leg_id,pilot_vid,status,submitted_at,flown_day) VALUES (2,1,1,1,663929,'submitted',NOW(3),'2027-03-01');
SELECT '--- 2. dopo il reject del primo, il secondo passa ---' AS test;
UPDATE pirep SET status='rejected' WHERE id=1;
INSERT INTO pirep (id,division_id,tour_id,leg_id,pilot_vid,status,submitted_at,flown_day) VALUES (2,1,1,1,663929,'submitted',NOW(3),'2027-03-05');
SELECT CONCAT('   PIREP sulla leg 1: ',COUNT(*)) AS esito FROM pirep WHERE leg_id=1;

SELECT '--- 3. due ruoli ATTIVI identici ---' AS test;
INSERT INTO user_role (vid,division_id,role,source,granted_at) VALUES (663929,1,'validator','manual',NOW(3));
INSERT INTO user_role (vid,division_id,role,source,granted_at) VALUES (663929,1,'validator','manual',NOW(3));
SELECT '--- 4. dopo la revoca, si puo riassegnare ---' AS test;
UPDATE user_role SET revoked_at=NOW(3) WHERE vid=663929;
INSERT INTO user_role (vid,division_id,role,source,granted_at) VALUES (663929,1,'validator','manual',NOW(3));
SELECT CONCAT('   ruoli attivi: ',COUNT(*)) AS esito FROM user_role WHERE vid=663929 AND revoked_at IS NULL;

SELECT '--- 5. due versioni CORRENTI dello stesso ruleset ---' AS test;
INSERT INTO ruleset_version (ruleset_id,version,payload_json,effective_from,is_current,created_at) VALUES (1,1,'{}',NOW(3),1,NOW(3));
INSERT INTO ruleset_version (ruleset_id,version,payload_json,effective_from,is_current,created_at) VALUES (1,2,'{}',NOW(3),1,NOW(3));

SELECT '--- 6. stessa sessione tracker occupata due volte ---' AS test;
INSERT INTO session_claim (division_id,ivao_session_id,pirep_id,claimed_at) VALUES (1,62583096,2,NOW(3));
INSERT INTO session_claim (division_id,ivao_session_id,pirep_id,claimed_at) VALUES (1,62583096,2,NOW(3));
SELECT '--- 7. rilasciata, si puo riassegnare (leg sbagliata corretta) ---' AS test;
DELETE FROM session_claim WHERE ivao_session_id=62583096;
INSERT INTO session_claim (division_id,ivao_session_id,pirep_id,claimed_at) VALUES (1,62583096,2,NOW(3));
SELECT CONCAT('   claim attivi: ',COUNT(*)) AS esito FROM session_claim;

SELECT '--- 8. due tentativi APERTI sulla stessa rotazione ---' AS test;
INSERT INTO pilot_rotation_attempt (pilot_vid,rotation_id,attempt_no,status,opened_at,opened_on_day) VALUES (663929,1,1,'open',NOW(3),'2027-03-01');
INSERT INTO pilot_rotation_attempt (pilot_vid,rotation_id,attempt_no,status,opened_at,opened_on_day) VALUES (663929,1,2,'open',NOW(3),'2027-03-02');
SELECT '--- 9. dopo abbandono, si riapre ---' AS test;
UPDATE pilot_rotation_attempt SET status='abandoned', abandoned_at=NOW(3) WHERE attempt_no=1;
INSERT INTO pilot_rotation_attempt (pilot_vid,rotation_id,attempt_no,status,opened_at,opened_on_day) VALUES (663929,1,2,'open',NOW(3),'2027-03-02');
SELECT CONCAT('   tentativi: ',COUNT(*),' di cui aperti: ',SUM(status='open')) AS esito FROM pilot_rotation_attempt;

SELECT '--- 10. leg che punta a una rotazione di un ALTRO tour ---' AS test;
INSERT INTO tour (id,division_id,season_id,slug,name,status,starts_on,ends_on) VALUES (2,1,1,'altro','Altro','draft','2027-01-01','2027-12-31');
INSERT INTO leg (id,tour_id,rotation_id,leg_no,dep_icao,arr_icao) VALUES (99,2,1,1,'LIPZ','LIMC');

SELECT '--- 11. archivio ATC: la stessa sessione reimportata non si duplica ---' AS test;
INSERT INTO atc_session_archive (ivao_session_id,callsign,vid,position,started_at,ended_at,center_lat,center_lon)
VALUES (63272974,'LIRF_APP',663929,'APP','2026-08-27 20:00:00.000',NULL,41.80,12.25)
ON DUPLICATE KEY UPDATE ended_at=VALUES(ended_at), position=VALUES(position);
-- il poller la vede ancora aperta al giro dopo, poi chiusa: stesso record
INSERT INTO atc_session_archive (ivao_session_id,callsign,vid,position,started_at,ended_at,center_lat,center_lon)
VALUES (63272974,'LIRF_APP',663929,'APP','2026-08-27 20:00:00.000',NULL,41.80,12.25)
ON DUPLICATE KEY UPDATE ended_at=VALUES(ended_at), position=VALUES(position);
INSERT INTO atc_session_archive (ivao_session_id,callsign,vid,position,started_at,ended_at,center_lat,center_lon)
VALUES (63272974,'LIRF_APP',663929,'APP','2026-08-27 20:00:00.000','2026-08-27 22:00:00.000',41.80,12.25)
ON DUPLICATE KEY UPDATE ended_at=VALUES(ended_at), position=VALUES(position);

SELECT '--- 12. la stessa posizione passata a un altro controllore sono DUE sessioni ---' AS test;
INSERT INTO atc_session_archive (ivao_session_id,callsign,vid,position,started_at,ended_at,center_lat,center_lon)
VALUES (63272975,'LIRF_APP',999999,'APP','2026-08-27 22:00:00.000',NULL,41.80,12.25)
ON DUPLICATE KEY UPDATE ended_at=VALUES(ended_at), position=VALUES(position);
SELECT CONCAT('   sessioni LIRF_APP: ',COUNT(*),' - chiuse: ',SUM(ended_at IS NOT NULL),
              ' - controllori distinti: ',COUNT(DISTINCT vid)) AS esito FROM atc_session_archive;

-- ─── Subtour (ADR-032) ───────────────────────────────────────────────────────
SELECT '--- 13. il caso legittimo: contenitore + due subtour, leg sui subtour ---' AS test;
INSERT INTO award_catalog (ivao_award_id,name,synced_at) VALUES (500,'Lowcost 2027',NOW(3));
INSERT INTO tour (id,division_id,season_id,slug,name,status,kind,completion_mode,required_subtours,starts_on,ends_on)
  VALUES (10,1,1,'lowcost','Lowcost Tour 2027','published','container','any_n',2,'2027-01-01','2027-12-31');
INSERT INTO tour (id,division_id,season_id,slug,name,status,kind,parent_tour_id,starts_on,ends_on)
  VALUES (11,1,1,'lowcost-fr','Ryanair','published','subtour',10,'2027-01-01','2027-12-31'),
         (12,1,1,'lowcost-u2','EasyJet','published','subtour',10,'2027-01-01','2027-12-31');
INSERT INTO leg (id,tour_id,tour_kind,leg_no,dep_icao,arr_icao) VALUES
  (11,11,'subtour',1,'LIRN','EGSS'),(12,12,'subtour',1,'LIME','LFMN');
INSERT INTO award_link (division_id,ivao_award_id,scope,tour_id,tour_kind) VALUES (1,500,'tour_completion',10,'container');
INSERT INTO tour_enrolment (pilot_vid,tour_id,tour_kind,enrolled_at) VALUES (663929,11,'subtour',NOW(3));
SELECT CONCAT('   subtour del contenitore 10: ',COUNT(*)) AS esito FROM tour WHERE parent_tour_id=10;

SELECT '--- 14. subtour appeso a un tour che NON e un contenitore ---' AS test;
INSERT INTO tour (id,division_id,season_id,slug,name,status,kind,parent_tour_id,starts_on,ends_on) VALUES (20,1,1,'x1','X','draft','subtour',1,'2027-01-01','2027-12-31');
SELECT '--- 15. profondita 2: un subtour di un subtour ---' AS test;
INSERT INTO tour (id,division_id,season_id,slug,name,status,kind,parent_tour_id,starts_on,ends_on) VALUES (21,1,1,'x2','X','draft','subtour',11,'2027-01-01','2027-12-31');
SELECT '--- 16. kind=subtour senza padre ---' AS test;
INSERT INTO tour (id,division_id,season_id,slug,name,status,kind,starts_on,ends_on) VALUES (22,1,1,'x3','X','draft','subtour','2027-01-01','2027-12-31');
SELECT '--- 17. tour normale con un padre ---' AS test;
INSERT INTO tour (id,division_id,season_id,slug,name,status,kind,parent_tour_id,starts_on,ends_on) VALUES (23,1,1,'x4','X','draft','standalone',10,'2027-01-01','2027-12-31');
SELECT '--- 18. contenitore senza required_subtours ---' AS test;
INSERT INTO tour (id,division_id,season_id,slug,name,status,kind,completion_mode,starts_on,ends_on) VALUES (24,1,1,'x5','X','draft','container','any_n','2027-01-01','2027-12-31');
SELECT '--- 19. required_subtours su un tour che non e un contenitore ---' AS test;
INSERT INTO tour (id,division_id,season_id,slug,name,status,required_subtours,starts_on,ends_on) VALUES (25,1,1,'x6','X','draft',2,'2027-01-01','2027-12-31');
SELECT '--- 20. contenitore con un tetto giornaliero suo (i tetti stanno sui subtour) ---' AS test;
INSERT INTO tour (id,division_id,season_id,slug,name,status,kind,completion_mode,required_subtours,daily_limits_json,starts_on,ends_on) VALUES (26,1,1,'x7','X','draft','container','any_n',2,'{"max_legs_per_day":4}','2027-01-01','2027-12-31');
SELECT '--- 21. leg appesa a un contenitore ---' AS test;
INSERT INTO leg (id,tour_id,tour_kind,leg_no,dep_icao,arr_icao) VALUES (30,10,'container',1,'LIRF','LIML');
SELECT '--- 22. ...e lo stesso, mentendo sul kind ---' AS test;
INSERT INTO leg (id,tour_id,tour_kind,leg_no,dep_icao,arr_icao) VALUES (31,10,'standalone',1,'LIRF','LIML');
SELECT '--- 23. award agganciato a un subtour invece che al padre ---' AS test;
INSERT INTO award_link (division_id,ivao_award_id,scope,tour_id,tour_kind) VALUES (1,500,'tour_completion',11,'subtour');
SELECT '--- 24. iscrizione al contenitore invece che al subtour ---' AS test;
INSERT INTO tour_enrolment (pilot_vid,tour_id,tour_kind,enrolled_at) VALUES (663929,10,'container',NOW(3));
SELECT '--- 25. trasformare in contenitore un tour che ha gia delle leg ---' AS test;
UPDATE tour SET kind='container', completion_mode='any_n', required_subtours=2 WHERE id=1;
SELECT CONCAT('   tour rimasti coerenti: ',COUNT(*)) AS esito FROM tour WHERE kind='container' AND required_subtours IS NOT NULL;

-- ─── Autovalidazione e segnalazioni (ADR-033, ADR-037) ───────────────────────
SELECT '--- 26. un validatore prende in carico un PIREP proprio ---' AS test;
UPDATE pirep SET assigned_to_vid=663929, assigned_at=NOW(3) WHERE id=2 AND pilot_vid=663929;
SELECT '--- 27. ...e lo decide ---' AS test;
UPDATE pirep SET decided_by_vid=663929, decided_at=NOW(3) WHERE id=2 AND pilot_vid=663929;
SELECT '--- 28. un ALTRO validatore invece puo ---' AS test;
INSERT INTO app_user (vid,division_id,created_at) VALUES (111111,1,NOW(3));
UPDATE pirep SET assigned_to_vid=111111, assigned_at=NOW(3), decided_by_vid=111111, decided_at=NOW(3) WHERE id=2;
SELECT CONCAT('   PIREP 2 deciso da: ',COALESCE(decided_by_vid,0)) AS esito FROM pirep WHERE id=2;
SELECT '--- 29. revisione dopo ricorso via mail: la transizione ne porta il canale ---' AS test;
INSERT INTO pirep_transition (pirep_id,from_status,to_status,actor_vid,reason,channel,at)
  VALUES (2,'rejected','in_review',111111,'ricorso ricevuto via mail il 2027-03-10','email',NOW(3));
SELECT '--- 30. un canale inventato non passa ---' AS test;
INSERT INTO pirep_transition (pirep_id,from_status,to_status,actor_vid,channel,at) VALUES (2,'in_review','accepted',111111,'discord',NOW(3));
SELECT '--- 31. segnalazione di un pilota su una leg ---' AS test;
INSERT INTO leg_issue (division_id,leg_id,reported_by_vid,kind,body,created_at) VALUES (1,1,663929,'route','La rotta prescritta non e valida da AIRAC 2703.',NOW(3));
SELECT '--- 32. ...con un tipo che non esiste ---' AS test;
INSERT INTO leg_issue (division_id,leg_id,reported_by_vid,kind,body,created_at) VALUES (1,1,663929,'lamentela','...',NOW(3));
SELECT CONCAT('   segnalazioni aperte: ',COUNT(*)) AS esito FROM leg_issue WHERE status='open';

-- ─── Tour multistagionali e ritenzione (ADR-038, ADR-039) ────────────────────
SELECT '--- 33. tour multistagionale che finisce nella stagione in cui inizia ---' AS test;
INSERT INTO tour (id,division_id,season_id,end_season_id,slug,name,status,starts_on,ends_on) VALUES (40,1,1,1,'lh-bad','Long Haul','draft','2027-01-01','2027-12-31');
SELECT '--- 34. ...e quello legittimo, su due stagioni ---' AS test;
INSERT INTO season (id,division_id,year,name,status,created_at) VALUES (2,1,2028,'2028','planning',NOW(3));
INSERT INTO tour (id,division_id,season_id,end_season_id,slug,name,status,starts_on,ends_on) VALUES (41,1,1,2,'ita-lh','ITA Long Haul 2027/2028','published','2027-01-01','2028-12-31');
SELECT CONCAT('   tour multistagionali: ',COUNT(*)) AS esito FROM tour WHERE end_season_id IS NOT NULL;
SELECT '--- 35. ritenzione per tour: un valore non positivo ---' AS test;
UPDATE tour SET retention_months=0 WHERE id=41;
SELECT '--- 36. ...e quello legittimo (il tour manager la muove in entrambe le direzioni) ---' AS test;
UPDATE tour SET retention_months=6 WHERE id=1;
UPDATE tour SET retention_months=60 WHERE id=41;
SELECT CONCAT('   tour con ritenzione propria: ',COUNT(*)) AS esito FROM tour WHERE retention_months IS NOT NULL;
SELECT '--- 37. registro delle potature: uno scope inventato non passa ---' AS test;
INSERT INTO retention_run (division_id,scope,cutoff,deleted_json,started_at) VALUES (1,'tutto','2026-01-01','{}',NOW(3));
SELECT '--- 38. la potatura di un PIREP NON cancella il fascicolo disciplinare ---' AS test;
INSERT INTO reason_code (code,division_id,category,label_it,default_severity,is_active) VALUES ('SEMICIRC',1,'route','Livelli semicircolari','warning',1);
INSERT INTO pilot_record (division_id,pilot_vid,occurred_on,tour_id,leg_id,pirep_id,severity,note,created_at)
  VALUES (1,663929,'2027-03-14',1,1,2,'warning','testo che sparira con la potatura',NOW(3));
INSERT INTO pilot_record_reason (record_id,reason_code) SELECT id,'SEMICIRC' FROM pilot_record WHERE pilot_vid=663929;
DELETE FROM pirep WHERE id=2;
SELECT CONCAT('   fascicolo sopravvissuto: ',COUNT(*),' righe, pirep_id ora: ',
              COALESCE(MAX(pirep_id),0)) AS esito FROM pilot_record WHERE pilot_vid=663929;
SELECT CONCAT('   warning per motivo, tre anni dopo: ',rr.reason_code,' = ',COUNT(*)) AS esito
  FROM pilot_record pr JOIN pilot_record_reason rr ON rr.record_id=pr.id
  WHERE pr.pilot_vid=663929 AND pr.severity='warning' GROUP BY rr.reason_code;
SELECT '--- 39. asserzione: il fascicolo c-e ancora e il puntatore al PIREP e NULL ---' AS test;
-- se l invariante regge, scope vale 'tours' e la riga passa; se non regge, il CHECK la respinge
INSERT INTO retention_run (division_id,scope,cutoff,deleted_json,started_at)
  SELECT 1, IF(COUNT(*)=1 AND MAX(pirep_id) IS NULL,'tours','INVARIANTE-ROTTO'),
         '2027-01-01','{"pirep":1}',NOW(3)
  FROM pilot_record WHERE pilot_vid=663929;
SELECT CONCAT('   asserzione registrata: ',COUNT(*)) AS esito FROM retention_run WHERE scope='tours';

-- ─── Diversion (ADR-042) ─────────────────────────────────────────────────────
SELECT '--- 40. la catena valida: LIRF->LIML dirottato su LIPZ, poi LIPZ->LIML ---' AS test;
INSERT INTO pirep (id,division_id,tour_id,leg_id,pilot_vid,status,submitted_at,flown_day,is_diverted)
  VALUES (10,1,1,1,663929,'submitted',NOW(3),'2027-04-02',1);
INSERT INTO pirep_flight (pirep_id,seq,dep_icao,arr_icao,planned_arr_icao,divert_reason,callsign,alternate)
  VALUES (10,1,'LIRF','LIPZ','LIML','weather','IVA123','LIPZ');
INSERT INTO pirep_flight (pirep_id,seq,dep_icao,arr_icao,prev_seq,callsign)
  VALUES (10,2,'LIPZ','LIML',1,'IVA123P');
INSERT INTO pirep_session (pirep_id,division_id,ivao_session_id,seq,flight_seq) VALUES (10,1,70000001,1,1),(10,1,70000002,2,2);
SELECT CONCAT('   tratte: ',COUNT(*)) AS esito FROM pirep_flight WHERE pirep_id=10;
SELECT '--- 41. la seconda tratta riparte da un aeroporto dove non si era atterrati ---' AS test;
INSERT INTO pirep_flight (pirep_id,seq,dep_icao,arr_icao,prev_seq,callsign) VALUES (10,3,'LIMC','LIME',2,'IVA999');
SELECT '--- 42. la prima tratta che dichiara di venire da un altra ---' AS test;
INSERT INTO pirep_flight (pirep_id,seq,dep_icao,arr_icao,prev_seq,callsign) VALUES (10,1,'LIRF','LIML',2,'IVA123');
INSERT INTO pirep (id,division_id,tour_id,leg_id,pilot_vid,status,submitted_at,flown_day)
  VALUES (11,1,1,1,111111,'withdrawn',NOW(3),'2027-04-03');
SELECT '--- 43. atterrato altrove ma senza dichiarare un motivo ---' AS test;
INSERT INTO pirep_flight (pirep_id,seq,dep_icao,arr_icao,planned_arr_icao,callsign) VALUES (11,1,'LIML','LIPE','LIPZ','IVA555');
SELECT '--- 44. motivo di diversion inventato ---' AS test;
INSERT INTO pirep_flight (pirep_id,seq,dep_icao,arr_icao,planned_arr_icao,divert_reason,callsign) VALUES (11,1,'LIML','LIPE','LIPZ','avevo fame','IVA556');
SELECT '--- 44b. motivo dichiarato su una tratta arrivata a destinazione ---' AS test;
INSERT INTO pirep_flight (pirep_id,seq,dep_icao,arr_icao,planned_arr_icao,divert_reason,callsign) VALUES (11,1,'LIML','LIPZ','LIPZ','weather','IVA557');
SELECT '--- 45. sessione del tracker agganciata a una tratta che non esiste ---' AS test;
INSERT INTO pirep_session (pirep_id,division_id,ivao_session_id,seq,flight_seq) VALUES (10,1,70000003,3,9);
SELECT CONCAT('   sessioni agganciate al PIREP 10: ',COUNT(*)) AS esito FROM pirep_session WHERE pirep_id=10;
SELECT '--- 46. finestra di diversion non positiva ---' AS test;
UPDATE tour SET diversion_max_gap_hours=0 WHERE id=1;
SELECT '--- 47. ...e i valori legittimi: tour che la vieta, tour che la allarga ---' AS test;
UPDATE tour SET allow_diversion=0 WHERE id=1;
UPDATE tour SET diversion_max_gap_hours=336 WHERE id=41;
SELECT CONCAT('   default (168h) sui tour che non l hanno toccata: ',COUNT(*)) AS esito
  FROM tour WHERE diversion_max_gap_hours=168;
SELECT '--- 48. regola di leg con un comportamento su diversion inventato ---' AS test;
INSERT INTO leg_rule (leg_id,template,params_json,severity,on_diversion,reason_code)
  VALUES (1,'overfly','{"fix":"ELB"}','fail','ignora','SEMICIRC');
SELECT '--- 49. ...e i tre legittimi, piu il default ---' AS test;
INSERT INTO leg_rule (leg_id,template,params_json,severity,on_diversion,reason_code) VALUES
  (1,'overfly','{"fix":"ELB"}','fail','waive','SEMICIRC'),
  (1,'landing_runway','{"rwy":"35R"}','fail','carry','SEMICIRC'),
  (1,'avoid','{"area":"LIRR-TMA"}','warning','soften','SEMICIRC');
INSERT INTO leg_rule (leg_id,template,params_json,severity,reason_code)
  VALUES (1,'altitude_band','{"min":"FL300"}','warning','SEMICIRC');
SELECT CONCAT('   regole di leg: ',COUNT(*),' - di cui soften (default incluso): ',
              SUM(on_diversion='soften')) AS esito FROM leg_rule WHERE leg_id=1;

-- ─── Pool e completamento a distanza (ADR-043) ───────────────────────────────
SELECT '--- 50. completamento a distanza senza traguardo ---' AS test;
INSERT INTO tour (id,division_id,season_id,slug,name,status,completion_mode,starts_on,ends_on)
  VALUES (50,1,1,'pl-bad','Pilot Life','draft','distance','2027-01-01','2027-12-31');
SELECT '--- 51. traguardo in miglia su un tour che si completa in altro modo ---' AS test;
INSERT INTO tour (id,division_id,season_id,slug,name,status,completion_mode,required_nm,starts_on,ends_on)
  VALUES (51,1,1,'pl-bad2','Pilot Life','draft','all',50000,'2027-01-01','2027-12-31');
SELECT '--- 52. un pool con le leg in ordine sequenziale ---' AS test;
INSERT INTO tour (id,division_id,season_id,slug,name,status,generation_mode,leg_order,completion_mode,required_nm,starts_on,ends_on)
  VALUES (52,1,1,'pl-bad3','Pilot Life','draft','pilot_life','sequential','distance',50000,'2027-01-01','2027-12-31');
SELECT '--- 53. il caso legittimo: network di una compagnia, 50.000 NM da volare ---' AS test;
INSERT INTO tour (id,division_id,season_id,slug,name,status,generation_mode,leg_order,leg_chaining,completion_mode,required_nm,starts_on,ends_on)
  VALUES (53,1,1,'ita-life','ITA Pilot Life 2027','published','pilot_life','free','linked','distance',50000,'2027-01-01','2027-12-31');
INSERT INTO leg (id,tour_id,leg_no,dep_icao,arr_icao,distance_nm) VALUES
  (60,53,1,'LIRF','LIML',263.0),(61,53,2,'LIML','LIRF',263.0),(62,53,3,'LIRF','LICJ',225.4);
SELECT CONCAT('   pool: ',COUNT(*),' leg, ',ROUND(SUM(distance_nm)),' NM disponibili') AS esito
  FROM leg WHERE tour_id=53;

-- ─── Regolamenti di divisione (ADR-044) ──────────────────────────────────────
SELECT '--- 54. il caso legittimo: regolamento OD, due versioni, due lingue ---' AS test;
INSERT INTO division_document (id,division_id,code,is_visible,created_at) VALUES (1,1,'online_day',1,NOW(3));
INSERT INTO division_document_version (id,document_id,version,effective_from,is_current,published_at)
  VALUES (1,1,1,'2026-01-01',0,NOW(3)),(2,1,2,'2026-09-01',1,NOW(3));
INSERT INTO division_document_text (version_id,lang,title,body_html) VALUES
  (2,'it','Regolamento dell Online Day','<p>OD1...</p>'),(2,'en','Online Day Regulation','<p>OD1...</p>');
INSERT INTO recurring_activity (id,division_id,name,kind,weekday,local_start_time,timezone,duration_minutes,rules_json,is_visible,document_id,active_from)
  VALUES (1,1,'Online Day','online_day',1,'21:00','Europe/Rome',120,'{}',1,1,'2026-01-01');
SELECT CONCAT('   versioni del regolamento: ',COUNT(*)) AS esito FROM division_document_version WHERE document_id=1;
SELECT '--- 55. due versioni CORRENTI dello stesso regolamento ---' AS test;
UPDATE division_document_version SET is_current=1 WHERE id=1;
SELECT '--- 56. lo stesso codice due volte nella stessa divisione ---' AS test;
INSERT INTO division_document (division_id,code,created_at) VALUES (1,'online_day',NOW(3));
SELECT '--- 57. attivita che punta al regolamento di UN ALTRA divisione ---' AS test;
INSERT INTO division (id,code,name,timezone,settings_json,created_at) VALUES (2,'CH','IVAO Switzerland','Europe/Zurich','{}',NOW(3));
INSERT INTO recurring_activity (division_id,name,kind,weekday,local_start_time,timezone,duration_minutes,rules_json,document_id,active_from)
  VALUES (2,'Online Day CH','online_day',1,'21:00','Europe/Zurich',120,'{}',1,'2026-01-01');
SELECT '--- 58. ...e quella corretta, con il proprio regolamento nascosto ---' AS test;
INSERT INTO division_document (id,division_id,code,is_visible,created_at) VALUES (2,2,'online_day',0,NOW(3));
INSERT INTO recurring_activity (division_id,name,kind,weekday,local_start_time,timezone,duration_minutes,rules_json,is_visible,document_id,active_from)
  VALUES (2,'Online Day CH','online_day',1,'21:00','Europe/Zurich',120,'{}',0,2,'2026-01-01');
SELECT CONCAT('   attivita visibili: ',SUM(is_visible),' su ',COUNT(*)) AS esito FROM recurring_activity;

-- ─── Lista nera di callsign (trovata sul campo, Vintage Jet) ─────────────────
SELECT '--- 59. il caso legittimo: prefisso ammesso + quattro callsign vietati ---' AS test;
INSERT INTO tour_callsign_rule (tour_id,pattern,mode) VALUES
  (1,'IHS','allow'),(1,'IHS870','deny'),(1,'IHS897','deny'),(1,'IHS703','deny'),(1,'IHS115','deny');
SELECT CONCAT('   regole callsign: ',SUM(mode='allow'),' ammessi, ',SUM(mode='deny'),' vietati') AS esito
  FROM tour_callsign_rule WHERE tour_id=1;
SELECT '--- 60. un modo che non esiste ---' AS test;
INSERT INTO tour_callsign_rule (tour_id,pattern,mode) VALUES (1,'XXX','forse');

