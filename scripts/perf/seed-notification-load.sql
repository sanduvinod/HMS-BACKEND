-- Production-like multi-tenant notification load: 8 hospitals x 40,000 notifications over one year (8 menu keys), 60 users each:
--   6 administrators (notifications.all, see everything) and 54 staff (patients.read + appointments.read: see 2 of the 8 keys).
-- Staff with i divisible by 6 (9 per hospital) have a one-module role (patients.read: only 'directory'); the other staff have two modules.
-- User classes by index i (i % 5): 0 diligent (reads 98%), 1 heavy (reads all but the newest 50), 2 casual (reads 70%), 3 never-read (reads nothing), 4 inactive-ish (all but ~0.2%).
-- Users: username load-<hospital 1..8>-<i 1..60>. Hospitals/roles/permissions are real rows so the compaction worker runs end to end.
SET session_replication_role = replica;
-- the three permission rows already exist (seeded by the application); use their real ids
CREATE TEMP TABLE pm AS SELECT "Id", "Code" FROM "Permissions" WHERE "Code" IN ('notifications.all','patients.read','appointments.read');
CREATE TEMP TABLE hs AS SELECT g AS n, ('20000000-0000-0000-0000-00000000000' || g)::uuid AS id FROM generate_series(1,8) g;
INSERT INTO "Hospitals" ("Id","Code","Name","ContactEmail","ContactPhone","AddressLine1","City","State","PostalCode","IsActive","CreatedAtUtc","UpdatedAtUtc","IsDeleted")
SELECT id, 'LD' || n, 'Load hospital ' || n, 'l' || n || '@example.test', '000', 'x', 'x', 'x', '000000', true, now(), now(), false FROM hs;
INSERT INTO "Roles" ("Id","HospitalId","Name","NormalizedName","IsActive","IsSystem","CreatedAtUtc","UpdatedAtUtc","IsDeleted")
SELECT ('30000000-0000-0000-0000-000000000' || lpad(n::text,2,'0') || r)::uuid, id, nm, upper(nm), true, false, now(), now(), false
FROM hs, (VALUES ('1','Load Admin'),('2','Load Staff'),('3','Load Single')) v(r,nm);
INSERT INTO "RolePermissions" ("RoleId","PermissionId","HospitalId","GrantedAtUtc")
SELECT ('30000000-0000-0000-0000-000000000' || lpad(n::text,2,'0') || '1')::uuid, (SELECT "Id" FROM pm WHERE "Code" = 'notifications.all'), id, now() FROM hs
UNION ALL SELECT ('30000000-0000-0000-0000-000000000' || lpad(n::text,2,'0') || '2')::uuid, pm."Id", id, now() FROM hs, pm WHERE pm."Code" IN ('patients.read','appointments.read')
UNION ALL SELECT ('30000000-0000-0000-0000-000000000' || lpad(n::text,2,'0') || '3')::uuid, pm."Id", id, now() FROM hs, pm WHERE pm."Code" = 'patients.read';
CREATE TEMP TABLE us AS SELECT hs.n AS hn, hs.id AS hid, i, ('40000000-0000-0000-0000-' || lpad(hs.n::text,2,'0') || lpad(i::text,10,'0'))::uuid AS uid, (i <= 6) AS admin, (i % 5) AS cls
  FROM hs, generate_series(1,60) i;
INSERT INTO "Users" ("Id","HospitalId","Username","Email","PasswordHash","SecurityStamp","MustChangePassword","IsActive","CreatedAtUtc","UpdatedAtUtc","IsDeleted","IsPlatformAdmin")
SELECT uid, hid, 'load-' || hn || '-' || i, 'load-' || hn || '-' || i || '@example.test', 'x', 'x', false, true, now(), now(), false, false FROM us;
INSERT INTO "UserRoles" ("UserId","RoleId","HospitalId","AssignedAtUtc")
SELECT uid, ('30000000-0000-0000-0000-000000000' || lpad(hn::text,2,'0') || CASE WHEN admin THEN '1' WHEN i % 6 = 0 THEN '3' ELSE '2' END)::uuid, hid, now() FROM us;
INSERT INTO "Notifications" ("Id","HospitalId","MenuKey","Module","Title","Message","Link","ActorName","CreatedAtUtc")
SELECT gen_random_uuid(), hs.id, (ARRAY['directory','appointments','billing','pharmacy','lab','nursing','admissions','reports'])[1 + g % 8],
       'Module', 'Title ' || g, 'Something happened to record number ' || g, '/x', 'Actor', now() - make_interval(mins => g * 13)
FROM hs, generate_series(1,40000) g;
ANALYZE "Notifications";
CREATE TEMP TABLE nv AS
SELECT n."Id", n."HospitalId" AS hid, (n."MenuKey" IN ('directory','appointments')) AS scoped,
       row_number() OVER (PARTITION BY n."HospitalId" ORDER BY n."CreatedAtUtc" DESC) AS rn_all,
       row_number() OVER (PARTITION BY n."HospitalId", (n."MenuKey" IN ('directory','appointments')) ORDER BY n."CreatedAtUtc" DESC) AS rn_scoped
FROM "Notifications" n;
INSERT INTO "NotificationReads" ("NotificationId","UserId","ReadAtUtc")
SELECT nv."Id", us.uid, now() FROM us JOIN nv ON nv.hid = us.hid AND (us.admin OR nv.scoped)  -- single-module users get read rows for both modules' notifications; extra rows for a module they cannot see are harmless
WHERE CASE us.cls WHEN 0 THEN random() < 0.98
                  WHEN 1 THEN (CASE WHEN us.admin THEN nv.rn_all ELSE nv.rn_scoped END) > 50
                  WHEN 2 THEN random() < 0.70
                  WHEN 3 THEN false
                  ELSE random() < 0.998 END;
ANALYZE "NotificationReads"; ANALYZE "Users";
