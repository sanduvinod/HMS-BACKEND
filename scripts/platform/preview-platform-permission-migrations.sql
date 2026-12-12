-- READ-ONLY preview of the two platform-permission data migrations. Changes nothing (READ ONLY transaction, rolled back).
--   20261207100000_PlatformPermissionBackfill   blank permission JSON + known role  -> role defaults
--   20261207100100_PlatformSettingsPermission   Owner / Super Admin with exactly the previous default set -> + platform.settings.manage
-- Usage:  psql -h <host> -U <user> -d <database> -f scripts/platform/preview-platform-permission-migrations.sql
-- Output: NOTICE lines  key|detail|count  (counts only: no usernames, e-mails or ids).
-- Keep the predicates identical to Infrastructure/Migrations/PlatformPermissionMigrationSql.cs (a test compares this preview with the migration).
BEGIN READ ONLY;
DO $preview$
DECLARE
    role_name text;
    n integer;
    r RECORD;
    j jsonb;
    parsed boolean;
    legacy text[];
    owner_grants integer := 0;
    admin_grants integer := 0;
    custom_kept integer := 0;
    known_roles text[] := ARRAY['Platform Owner','Super Admin','Subscription Manager','Finance Viewer','Read-Only Auditor'];
BEGIN
    SELECT count(*) INTO n FROM "Users" WHERE "IsPlatformAdmin" AND NOT "IsDeleted";
    RAISE NOTICE 'platform_admins|total (not deleted)|%', n;

    FOREACH role_name IN ARRAY known_roles LOOP
        SELECT count(*) INTO n FROM "Users"
         WHERE "IsPlatformAdmin" AND NOT "IsDeleted" AND ("PlatformPermissionsJson" IS NULL OR "PlatformPermissionsJson" ~ '^\s*$')
           AND "PlatformRole" = role_name;
        RAISE NOTICE 'backfill_blank|%|%', role_name, n;
    END LOOP;

    SELECT count(*) INTO n FROM "Users"
     WHERE "IsPlatformAdmin" AND NOT "IsDeleted" AND ("PlatformPermissionsJson" IS NULL OR "PlatformPermissionsJson" ~ '^\s*$')
       AND ("PlatformRole" IS NULL OR NOT ("PlatformRole" = ANY (known_roles)));
    RAISE NOTICE 'skipped_blank_null_or_unknown_role|stays denied, needs manual fix|%', n;

    SELECT count(*) INTO n FROM "Users"
     WHERE "IsPlatformAdmin" AND NOT "IsDeleted" AND "PlatformPermissionsJson" IS NOT NULL AND "PlatformPermissionsJson" !~ '^\s*$';
    RAISE NOTICE 'kept_existing_json|never overwritten by the backfill|%', n;

    FOR r IN SELECT "PlatformRole", "PlatformPermissionsJson" FROM "Users"
              WHERE "IsPlatformAdmin" AND NOT "IsDeleted" AND "PlatformRole" IN ('Platform Owner','Super Admin')
                AND "PlatformPermissionsJson" IS NOT NULL AND "PlatformPermissionsJson" !~ '^\s*$'
    LOOP
        parsed := true;
        BEGIN
            j := r."PlatformPermissionsJson"::jsonb;
        EXCEPTION WHEN invalid_text_representation OR untranslatable_character THEN
            parsed := false;     -- malformed JSON: the only tolerated error, exactly as in the migration
        END;
        IF parsed AND jsonb_typeof(j) = 'array' AND NOT EXISTS (SELECT 1 FROM jsonb_array_elements(j) e WHERE jsonb_typeof(e) <> 'string') THEN
            legacy := CASE r."PlatformRole"
                WHEN 'Platform Owner' THEN ARRAY['platform.dashboard.view','platform.hospitals.view','platform.plans.view','platform.subscriptions.view','platform.audits.view','platform.hospitals.manage','platform.hospitals.suspend','platform.plans.manage','platform.subscriptions.manage','platform.finance.view','platform.admins.manage']::text[]
                WHEN 'Super Admin' THEN ARRAY['platform.dashboard.view','platform.hospitals.view','platform.plans.view','platform.subscriptions.view','platform.audits.view','platform.hospitals.manage','platform.hospitals.suspend','platform.plans.manage','platform.subscriptions.manage','platform.finance.view']::text[]
            END;
            IF (SELECT coalesce(array_agg(DISTINCT x), ARRAY[]::text[]) FROM jsonb_array_elements_text(j) x) @> legacy
               AND legacy @> (SELECT coalesce(array_agg(DISTINCT x), ARRAY[]::text[]) FROM jsonb_array_elements_text(j) x) THEN
                IF r."PlatformRole" = 'Platform Owner' THEN owner_grants := owner_grants + 1; ELSE admin_grants := admin_grants + 1; END IF;
            ELSE
                custom_kept := custom_kept + 1;
            END IF;
        ELSE
            custom_kept := custom_kept + 1;
        END IF;
    END LOOP;
    RAISE NOTICE 'settings_grant|Platform Owner|%', owner_grants;
    RAISE NOTICE 'settings_grant|Super Admin|%', admin_grants;
    RAISE NOTICE 'settings_kept_custom|Owner/Super Admin with a custom or unparsable set, unchanged|%', custom_kept;
END
$preview$;
ROLLBACK;
