-- Notification history at four sizes (reads only; hospitals and users need not exist). Fixed ids so the measurement script can use them:
--   hospital S 5,000 | M 100,000 | L 1,000,000 | B 1,000 notifications over 2 years, 8 menu keys.
-- Three readers per hospital (NotificationRead rows): heavy = read everything except the newest 50, typical = read 90% (random),
-- never = read nothing (worst case for the unread count).
SET session_replication_role = replica;
CREATE TEMP TABLE hs(code text, id uuid, n int);
INSERT INTO hs VALUES ('S','00000000-0000-0000-0000-00000000000a',5000),('M','00000000-0000-0000-0000-00000000000b',100000),
                      ('L','00000000-0000-0000-0000-00000000000c',1000000),('B','00000000-0000-0000-0000-00000000000d',1000);
INSERT INTO "Notifications" ("Id","HospitalId","MenuKey","Module","Title","Message","Link","ActorName","CreatedAtUtc")
SELECT gen_random_uuid(), hs.id, (ARRAY['directory','appointments','billing','pharmacy','lab','nursing','admissions','reports'])[1 + g % 8],
       'Module', 'Title ' || g, 'Something happened to record number ' || g, '/x', 'Actor', now() - make_interval(mins => (g * (1051200 / hs.n)))
FROM hs, LATERAL generate_series(1, hs.n) g;
CREATE TEMP TABLE ord AS SELECT "Id", "HospitalId", row_number() OVER (PARTITION BY "HospitalId" ORDER BY "CreatedAtUtc" DESC) rn FROM "Notifications";
-- reader ids: heavy ...01, typical ...02, never ...03 (the last needs no rows)
INSERT INTO "NotificationReads" ("NotificationId","UserId","ReadAtUtc")
SELECT "Id", '00000000-0000-0000-0000-000000000001', now() FROM ord WHERE rn > 50;
INSERT INTO "NotificationReads" ("NotificationId","UserId","ReadAtUtc")
SELECT "Id", '00000000-0000-0000-0000-000000000002', now() FROM ord WHERE random() < 0.9;
ANALYZE "Notifications"; ANALYZE "NotificationReads";
-- Fourth reader "scattered" (...04): read everything except 50 random notifications per hospital (worst case for a watermark).
INSERT INTO "NotificationReads" ("NotificationId","UserId","ReadAtUtc")
SELECT o."Id", '00000000-0000-0000-0000-000000000004', now() FROM ord o
WHERE o."Id" NOT IN (SELECT "Id" FROM (SELECT "Id", row_number() OVER (PARTITION BY "HospitalId" ORDER BY random()) r FROM ord) x WHERE r <= 50);
ANALYZE "NotificationReads";
