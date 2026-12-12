-- Users with exactly N unread notifications (random) in each seeded hospital, for measuring the cost of exception lookups against history size.
-- Run after seed-notifications.sql. User ids: 50000000-0000-0000-000<h>-<N padded to 12>, h = 1 (S 5k), 2 (M 100k), 3 (L 1M), 4 (B 1k).
SET session_replication_role = replica;
CREATE TEMP TABLE hh(h int, id uuid, n int);
INSERT INTO hh VALUES (4,'00000000-0000-0000-0000-00000000000d',1000),(1,'00000000-0000-0000-0000-00000000000a',5000),(2,'00000000-0000-0000-0000-00000000000b',100000),(3,'00000000-0000-0000-0000-00000000000c',1000000);
CREATE TEMP TABLE ns(n int); INSERT INTO ns VALUES (50),(500),(1000),(2500),(5000);
CREATE TEMP TABLE pick AS
SELECT hh.h, ns.n AS unread, x."Id", row_number() OVER (PARTITION BY hh.h, ns.n ORDER BY random()) AS r
FROM hh CROSS JOIN ns JOIN LATERAL (SELECT "Id" FROM "Notifications" WHERE "HospitalId" = hh.id ORDER BY random() LIMIT ns.n) x ON true;
CREATE INDEX ON pick (h, unread, "Id");
INSERT INTO "NotificationReads" ("NotificationId","UserId","ReadAtUtc")
SELECT n."Id", ('50000000-0000-0000-000' || hh.h || '-' || lpad(ns.n::text, 12, '0'))::uuid, now()
FROM hh CROSS JOIN ns JOIN "Notifications" n ON n."HospitalId" = hh.id
LEFT JOIN pick p ON p.h = hh.h AND p.unread = ns.n AND p."Id" = n."Id"
WHERE ns.n < hh.n / 2 AND p."Id" IS NULL;
ANALYZE "NotificationReads";
