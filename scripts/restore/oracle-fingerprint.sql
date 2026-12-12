-- Independent oracle for the load-seed population (users load-<hospital>-<i>); READ-ONLY.
-- Truth = visible AND no read row AND NOT covered by the user's own Mark-all PRESS. It never looks at exceptions or compaction-advanced marks,
-- so it is valid before compaction, after compaction, after restore, and after rollback to Stage 1.
-- psql variables: -v px='"PressedXid"' -v pt='"PressedUtc"'  (Stage 2 schema)   or   -v px='"ReadUpToXid"' -v pt='"ReadUpToUtc"'  (Stage 1 schema)
-- Output (tab separated, one row per user): user id, hospital, unread count, md5 of the sorted unread ids.
WITH u AS (
  SELECT us."Id" uid, us."HospitalId" hid, split_part(us."Username",'-',3)::int i FROM "Users" us WHERE us."Username" LIKE 'load-%'),
sc AS (
  SELECT u.uid, u.hid, k FROM u, unnest(CASE WHEN u.i <= 6 THEN ARRAY['directory','appointments','billing','pharmacy','lab','nursing','admissions','reports']
                                             WHEN u.i % 6 = 0 THEN ARRAY['directory'] ELSE ARRAY['directory','appointments'] END) k),
pr AS (SELECT "UserId" uid, "MenuKey" k, :px AS x, :pt AS t FROM "NotificationReadMarks" WHERE :px IS NOT NULL),
un AS (
  SELECT sc.uid, sc.hid, n."Id" nid FROM sc JOIN "Notifications" n ON n."HospitalId" = sc.hid AND n."MenuKey" = sc.k
  WHERE NOT EXISTS (SELECT 1 FROM "NotificationReads" r WHERE r."NotificationId" = n."Id" AND r."UserId" = sc.uid)
    AND NOT EXISTS (SELECT 1 FROM pr WHERE pr.uid = sc.uid AND (pr.k = '*' OR pr.k = n."MenuKey") AND n."CreatedXid" < pr.x AND n."CreatedAtUtc" <= pr.t))
SELECT u.uid, u.hid, count(un.nid) AS unread, md5(coalesce(string_agg(un.nid::text, ',' ORDER BY un.nid), '')) AS idhash
FROM u LEFT JOIN un ON un.uid = u.uid GROUP BY u.uid, u.hid ORDER BY u.uid;
