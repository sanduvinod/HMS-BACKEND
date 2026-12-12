# Secrets exposure assessment and rotation plan (6 Dec 2026)

No secret values appear in this document. Nothing has been rotated yet.

## Findings
| # | Where | Finding | Severity |
|---|---|---|---|
| 1 | `hms-backend/appsettings.Development.json` | Plaintext JWT signing secret and a local PostgreSQL password. Connects as the `postgres` superuser, so the dev API bypasses the owner/runtime role split. | High if reused outside this PC, otherwise Medium |
| 2 | `hms-backend/.tools/` | Plaintext `jwt.secret`, `pg-superuser.pw`, `hms-app.pw`, `hms-owner.pw`, `superadmin.pw`, `superadmin.pw.changed`. `scripts/start-local.ps1` reads `hms-app.pw`, `jwt.secret`, `superadmin.pw`. | High if reused, otherwise Medium |
| 3 | Workspace history | The code base was edited with several AI tools, so anything stored in the workspace should be treated as exposed to them. | Context |
| 4 | Logs | `startup.log`, `.tools/api.log`, `pg.log`, UI serve logs: no passwords or JWTs found. The one "bearer" match is the scheme name, not a token. | Low |
| 5 | `EmailService` | Recipient addresses were logged in full (personal data). Fixed: now masked (`j***@host`). | Low (fixed) |
| 6 | `Email:DevLogOnly` | Defaults to `true`: emails are only logged. In production, password-reset and temporary-password emails would silently not be sent. A startup warning now fires outside Development. | Medium (functional) |
| 7 | `deployment-artifacts/*.zip` | 77 files, no config or secret-named files by file name. Contents not inspected. | Low |
| 8 | `appsettings.json` | Secrets are empty placeholders. Good. | OK |
| 9 | Git | Repo created 6 Dec 2026. `.gitignore` excludes `.tools/`, `*.pw`, `*.secret`, `appsettings.Development.json`, `backups/`, uploads. A pre-commit scan found no real secrets in the 644 tracked files (only `Password=` placeholders in docs and scripts). | OK |

## What decides severity (needs the owner's answer)
Are the JWT secret, database passwords or super-admin password used anywhere other than this PC (staging, production, a shared server)? If yes, rotate those first.

## Rotation plan (not executed)
1. **Inventory.** Owner confirms which secrets exist outside this PC and where production runs.
2. **Local development secrets (this PC).**
   - Create a dedicated `hms_app` login for dev and stop using `postgres` in the API connection string.
   - Generate new values for the JWT secret, `hms_app`, `hms_owner` and the super-admin password.
   - Store them with `dotnet user-secrets` (or environment variables) and change `start-local.ps1` to read from there instead of `.tools/*.pw`.
   - After the API starts cleanly with the new source, delete the old `.pw` / `.secret` files.
3. **Shared or production secrets.**
   - Put them in a secret manager (AWS Secrets Manager or SSM Parameter Store if hosted on AWS) and inject as environment variables.
   - JWT secret: rotation signs every user out. Schedule off-hours. Optional graceful window by accepting a `Jwt:PreviousSecret` for one token lifetime (30 minutes by default).
   - Database: `ALTER ROLE ... PASSWORD`, then update the secret and restart in one step. Test on staging first.
   - SMTP and AWS: use the instance role for S3; rotate SMTP credentials at the provider.
4. **Clean-up.** Rebuild the deployment zip without config. Archive and purge old logs. Keep the previous secret version for 24 hours for rollback.
5. **Guards.** Fail startup on a placeholder or short secret (already enforced at 32 bytes). Add a secret scan to CI. Add a log-capture test (see `HMS.Tests`).

## Rollback
Restore the previous secret version from the secret manager (or the saved copy), restart. Database role password changes are reversible with another `ALTER ROLE`.
