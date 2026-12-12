-- Option A: stored-XID re-base for a logically restored notification database (EXPERIMENTAL; scratch databases only, not approved for production).
--
-- Problem: a logical restore keeps Notifications.CreatedXid and NotificationReadMarks.ReadUpToXid/PressedXid from the OLD cluster, but the NEW cluster's
-- transaction counter restarts low, which defeats the "oldest running transaction" guard for every user who already has a mark.
-- Fix: replace the stored values by an ORDER-PRESERVING compression g(v) = number of distinct mark xids <= v (xs = distinct ReadUpToXid and PressedXid values).
--   For every mark value x in xs and every notification xid c:   c < x   <=>   g(c) < g(x)      (equal values stay equal; 0 stays below every mark)
-- so "covered by the mark" is unchanged for every (notification, mark) pair, while all stored values become <= |xs|. Precondition: |xs| < the new cluster's
-- current txid (otherwise burn the counter first, rebase.burn()), so every transaction from now on gets a larger id than every stored value.
--
-- Safety: all writes to NotificationReadMarks / NotificationUnreadExceptions are blocked by triggers (Mark all, individual reads that touch exceptions, compaction)
-- from rebase.prepare() until rebase.run() finishes. Originals are kept in rebase.bk_notif / rebase.bk_marks; rebase.revert() restores them exactly and checks
-- the digests taken at prepare. Each batch is one transaction; the procedure resumes from state after any interruption (error, kill, crash).
-- The application must be stopped (a restore into a new cluster is offline anyway); rows created after prepare() are never touched (xmin test).
--
-- Usage (psql, autocommit; CALL cannot run inside BEGIN):
--   CALL rebase.prepare();   CALL rebase.run(50000);   SELECT * FROM rebase.status();   CALL rebase.revert(50000);   DROP SCHEMA rebase CASCADE;  (only after approval)

CREATE SCHEMA IF NOT EXISTS rebase;
CREATE TABLE IF NOT EXISTS rebase.state (k text PRIMARY KEY, v text);
CREATE TABLE IF NOT EXISTS rebase.xs (x bigint PRIMARY KEY, rank bigint NOT NULL);
CREATE TABLE IF NOT EXISTS rebase.xmap (old bigint PRIMARY KEY, new bigint NOT NULL);
CREATE TABLE IF NOT EXISTS rebase.bk_notif (id uuid PRIMARY KEY, old_xid bigint NOT NULL);
CREATE TABLE IF NOT EXISTS rebase.bk_marks ("UserId" uuid NOT NULL, "MenuKey" varchar(60) NOT NULL, old_readupto bigint NOT NULL, old_pressed bigint, PRIMARY KEY ("UserId", "MenuKey"));
CREATE TABLE IF NOT EXISTS rebase.cov_before (uid uuid, k text, cov_r bigint, cov_p bigint);

CREATE OR REPLACE FUNCTION rebase.get(p text) RETURNS text LANGUAGE sql AS $$ SELECT v FROM rebase.state WHERE k = p $$;
CREATE OR REPLACE PROCEDURE rebase.put(p text, val text) LANGUAGE sql AS $$ INSERT INTO rebase.state VALUES (p, val) ON CONFLICT (k) DO UPDATE SET v = EXCLUDED.v $$;
CREATE OR REPLACE FUNCTION rebase.status() RETURNS TABLE (k text, v text) LANGUAGE sql AS $$ SELECT k, v FROM rebase.state ORDER BY k $$;

CREATE OR REPLACE FUNCTION rebase.block() RETURNS trigger LANGUAGE plpgsql AS $$
BEGIN
  IF current_setting('rebase.bypass', true) IS DISTINCT FROM 'on' THEN
    RAISE EXCEPTION 'Notification XID re-base in progress: writes to % are blocked', TG_TABLE_NAME USING ERRCODE = '55006';
  END IF;
  IF TG_OP = 'DELETE' THEN RETURN OLD; END IF;
  RETURN NEW;
END $$;

CREATE OR REPLACE FUNCTION rebase.digest_notif() RETURNS text LANGUAGE sql AS
$$ SELECT md5(coalesce(string_agg("Id"::text || ':' || "CreatedXid"::text, ',' ORDER BY "Id"), '')) FROM "Notifications" $$;
CREATE OR REPLACE FUNCTION rebase.digest_marks() RETURNS text LANGUAGE sql AS
$$ SELECT md5(coalesce(string_agg("UserId"::text || ':' || "MenuKey" || ':' || "ReadUpToXid"::text || ':' || coalesce("PressedXid"::text, 'null'), ',' ORDER BY "UserId", "MenuKey"), '')) FROM "NotificationReadMarks" $$;

-- how many notifications of the mark's hospital/key each mark covers by the xid rule (the only part the re-base changes)
CREATE OR REPLACE FUNCTION rebase.coverage() RETURNS TABLE (uid uuid, k text, cov_r bigint, cov_p bigint) LANGUAGE sql AS $$
  SELECT m."UserId", m."MenuKey",
         count(n."Id") FILTER (WHERE n."CreatedXid" < m."ReadUpToXid"),
         count(n."Id") FILTER (WHERE m."PressedXid" IS NOT NULL AND n."CreatedXid" < m."PressedXid")
  FROM "NotificationReadMarks" m
  LEFT JOIN "Notifications" n ON n."HospitalId" = m."HospitalId" AND (m."MenuKey" = '*' OR n."MenuKey" = m."MenuKey")
  GROUP BY m."UserId", m."MenuKey" $$;

CREATE OR REPLACE PROCEDURE rebase.install_triggers() LANGUAGE plpgsql AS $$
BEGIN
  DROP TRIGGER IF EXISTS rebase_block ON "NotificationReadMarks";
  DROP TRIGGER IF EXISTS rebase_block ON "NotificationUnreadExceptions";
  CREATE TRIGGER rebase_block BEFORE INSERT OR UPDATE OR DELETE ON "NotificationReadMarks" FOR EACH ROW EXECUTE FUNCTION rebase.block();
  CREATE TRIGGER rebase_block BEFORE INSERT OR UPDATE OR DELETE ON "NotificationUnreadExceptions" FOR EACH ROW EXECUTE FUNCTION rebase.block();
END $$;

CREATE OR REPLACE PROCEDURE rebase.drop_triggers() LANGUAGE plpgsql AS $$
BEGIN
  DROP TRIGGER IF EXISTS rebase_block ON "NotificationReadMarks";
  DROP TRIGGER IF EXISTS rebase_block ON "NotificationUnreadExceptions";
END $$;

CREATE OR REPLACE PROCEDURE rebase.prepare() LANGUAGE plpgsql AS $$
DECLARE oldmax bigint; newmax bigint; p32 bigint;
BEGIN
  IF rebase.get('status') IS NOT NULL THEN RAISE EXCEPTION 'rebase already started: status=%', rebase.get('status'); END IF;
  PERFORM set_config('rebase.bypass', 'on', true);
  CALL rebase.install_triggers();                                    -- from here on, nothing else can change marks or exceptions
  oldmax := greatest((SELECT coalesce(max("CreatedXid"), 0) FROM "Notifications"), (SELECT coalesce(max("ReadUpToXid"), 0) FROM "NotificationReadMarks"),
                     (SELECT coalesce(max("PressedXid"), 0) FROM "NotificationReadMarks"));
  INSERT INTO rebase.xs SELECT x, row_number() OVER (ORDER BY x) FROM
    (SELECT "ReadUpToXid" AS x FROM "NotificationReadMarks" UNION SELECT "PressedXid" FROM "NotificationReadMarks" WHERE "PressedXid" IS NOT NULL) q;
  INSERT INTO rebase.xmap SELECT v, (SELECT count(*) FROM rebase.xs s WHERE s.x <= v) FROM
    (SELECT DISTINCT "CreatedXid" AS v FROM "Notifications" UNION SELECT x FROM rebase.xs) d;
  newmax := (SELECT coalesce(max(new), 0) FROM rebase.xmap);
  IF newmax >= txid_current() THEN
    RAISE EXCEPTION 'precondition failed: largest new value % is not below the current txid %; run rebase.burn() first (then DROP SCHEMA rebase CASCADE and start again)', newmax, txid_current();
  END IF;
  p32 := txid_current() % 4294967296;
  INSERT INTO rebase.cov_before SELECT * FROM rebase.coverage();
  CALL rebase.put('digest_notif_before', rebase.digest_notif());
  CALL rebase.put('digest_marks_before', rebase.digest_marks());
  CALL rebase.put('old_max_xid', oldmax::text);
  CALL rebase.put('new_max_xid', newmax::text);
  CALL rebase.put('p32', p32::text);
  CALL rebase.put('last_id', '00000000-0000-0000-0000-000000000000');
  CALL rebase.put('t_prepare', clock_timestamp()::text);
  CALL rebase.put('lsn_prepare', pg_current_wal_insert_lsn()::text);
  CALL rebase.put('notifications_changed', '0');
  CALL rebase.put('status', 'prepared');
END $$;

CREATE OR REPLACE PROCEDURE rebase.run(batch int DEFAULT 50000, stop_after int DEFAULT NULL) LANGUAGE plpgsql AS $$
DECLARE n int := 0; last uuid; cnt int; mapped int; changed int; p32 bigint; st text; bad bigint;
BEGIN
  st := rebase.get('status');
  IF st IS NULL THEN RAISE EXCEPTION 'run rebase.prepare() first'; END IF;
  IF st = 'done' THEN RAISE NOTICE 'already done'; RETURN; END IF;
  IF st NOT IN ('prepared', 'notifications_done', 'marks_done') THEN RAISE EXCEPTION 'cannot run from status %', st; END IF;
  p32 := rebase.get('p32')::bigint;
  CALL rebase.install_triggers();   -- idempotent: re-assert the block after an interruption
  COMMIT;

  IF st = 'prepared' THEN
    LOOP
      PERFORM set_config('rebase.bypass', 'on', true);
      last := rebase.get('last_id')::uuid;
      WITH b AS (SELECT n."Id" AS id, n."CreatedXid" AS old FROM "Notifications" n WHERE n."Id" > last AND n.xmin::text::bigint < p32 ORDER BY n."Id" LIMIT batch),
           m AS (SELECT b.id, b.old, x.new FROM b JOIN rebase.xmap x ON x.old = b.old),
           ins AS (INSERT INTO rebase.bk_notif SELECT id, old FROM m WHERE new <> old ON CONFLICT (id) DO NOTHING RETURNING 1),
           upd AS (UPDATE "Notifications" n SET "CreatedXid" = m.new FROM m WHERE n."Id" = m.id AND m.new <> m.old RETURNING 1)
      SELECT (SELECT id FROM b ORDER BY id DESC LIMIT 1), (SELECT count(*) FROM b), (SELECT count(*) FROM m), (SELECT count(*) FROM upd)
        INTO last, cnt, mapped, changed;
      IF cnt <> mapped THEN RAISE EXCEPTION 're-base aborted: % rows in this batch have an xid that is not in the map', cnt - mapped; END IF;
      EXIT WHEN cnt = 0;
      CALL rebase.put('last_id', last::text);
      CALL rebase.put('notifications_changed', (rebase.get('notifications_changed')::bigint + changed)::text);
      COMMIT;
      n := n + 1;
      IF stop_after IS NOT NULL AND n >= stop_after THEN RAISE EXCEPTION 'simulated interruption after % committed batches', n; END IF;
    END LOOP;
    CALL rebase.put('status', 'notifications_done'); CALL rebase.put('t_notifications_done', clock_timestamp()::text);
    COMMIT;
    st := 'notifications_done';
  END IF;

  IF st = 'notifications_done' THEN
    PERFORM set_config('rebase.bypass', 'on', true);
    INSERT INTO rebase.bk_marks SELECT "UserId", "MenuKey", "ReadUpToXid", "PressedXid" FROM "NotificationReadMarks" ON CONFLICT DO NOTHING;
    UPDATE "NotificationReadMarks" m SET "ReadUpToXid" = (SELECT new FROM rebase.xmap WHERE old = m."ReadUpToXid"),
                                         "PressedXid" = (SELECT new FROM rebase.xmap WHERE old = m."PressedXid");
    CALL rebase.put('status', 'marks_done');                         -- same transaction as the update: the marks are converted exactly once
    COMMIT;
    st := 'marks_done';
  END IF;

  IF st = 'marks_done' THEN
    SELECT count(*) INTO bad FROM (SELECT * FROM rebase.coverage() EXCEPT SELECT * FROM rebase.cov_before) d;
    IF bad <> 0 THEN RAISE EXCEPTION 'verification failed: % marks cover a different number of notifications after the re-base (nothing was dropped; run rebase.revert())', bad; END IF;
    IF (SELECT max("CreatedXid") FROM "Notifications" WHERE xmin::text::bigint < p32) > rebase.get('new_max_xid')::bigint
       OR (SELECT coalesce(max(greatest("ReadUpToXid", coalesce("PressedXid", 0))), 0) FROM "NotificationReadMarks") > rebase.get('new_max_xid')::bigint THEN
      RAISE EXCEPTION 'verification failed: a stored xid is above the expected maximum';
    END IF;
    PERFORM set_config('rebase.bypass', 'on', true);
    CALL rebase.drop_triggers();
    CALL rebase.put('status', 'done'); CALL rebase.put('t_done', clock_timestamp()::text); CALL rebase.put('lsn_done', pg_current_wal_insert_lsn()::text);
    COMMIT;
  END IF;
END $$;

-- exact restoration of the original values from the side tables; checks the digests taken at prepare
CREATE OR REPLACE PROCEDURE rebase.revert(batch int DEFAULT 50000, stop_after int DEFAULT NULL) LANGUAGE plpgsql AS $$
DECLARE n int := 0; last uuid; cnt int; st text;
BEGIN
  st := rebase.get('status');
  IF st IS NULL THEN RAISE EXCEPTION 'nothing to revert'; END IF;
  IF st = 'reverted' THEN RAISE NOTICE 'already reverted'; RETURN; END IF;
  CALL rebase.install_triggers(); COMMIT;
  IF st <> 'reverting' THEN
    PERFORM set_config('rebase.bypass', 'on', true);
    UPDATE "NotificationReadMarks" m SET "ReadUpToXid" = b.old_readupto, "PressedXid" = b.old_pressed FROM rebase.bk_marks b WHERE b."UserId" = m."UserId" AND b."MenuKey" = m."MenuKey";
    CALL rebase.put('revert_last_id', '00000000-0000-0000-0000-000000000000'); CALL rebase.put('status', 'reverting');
    COMMIT;
  END IF;
  LOOP
    PERFORM set_config('rebase.bypass', 'on', true);
    last := rebase.get('revert_last_id')::uuid;
    WITH b AS (SELECT id, old_xid FROM rebase.bk_notif WHERE id > last ORDER BY id LIMIT batch),
         upd AS (UPDATE "Notifications" n SET "CreatedXid" = b.old_xid FROM b WHERE n."Id" = b.id AND n."CreatedXid" <> b.old_xid RETURNING 1)
    SELECT (SELECT id FROM b ORDER BY id DESC LIMIT 1), (SELECT count(*) FROM b) INTO last, cnt;
    EXIT WHEN cnt = 0;
    CALL rebase.put('revert_last_id', last::text);
    COMMIT;
    n := n + 1;
    IF stop_after IS NOT NULL AND n >= stop_after THEN RAISE EXCEPTION 'simulated interruption after % committed revert batches', n; END IF;
  END LOOP;
  IF rebase.digest_notif() <> rebase.get('digest_notif_before') OR rebase.digest_marks() <> rebase.get('digest_marks_before') THEN
    RAISE EXCEPTION 'revert verification FAILED: restored values differ from the digests taken at prepare';
  END IF;
  PERFORM set_config('rebase.bypass', 'on', true);
  CALL rebase.drop_triggers(); CALL rebase.put('status', 'reverted'); CALL rebase.put('t_reverted', clock_timestamp()::text);
  COMMIT;
END $$;

-- fallback when |xs| >= the current txid: consume transaction ids with ordinary transactions until the counter is above the target
CREATE OR REPLACE PROCEDURE rebase.burn(target bigint) LANGUAGE plpgsql AS $$
BEGIN
  LOOP
    EXIT WHEN txid_current() > target;
    COMMIT;
    PERFORM txid_current();
    COMMIT;
  END LOOP;
END $$;
