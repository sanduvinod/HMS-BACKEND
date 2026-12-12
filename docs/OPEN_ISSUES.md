# Open issues and blockers — 19 November 2026

The application is **not yet production-ready**. The items below are known and not fixed. Nothing here has been deployed or tested outside a single development machine.

## Data still kept only in the browser
These reset when the page is reloaded and are not shared between users:
1. Settings → Departments, Categories, Referral doctors.
2. Reports → daily closing snapshots ("Save closing snapshot").
3. The in-app notification feed.

## Business rules not enforced on the server
4. **Bill discounts are entered by staff.** OP, IP and pharmacy discounts need a reason, but the server does not check them against the patient's membership. The membership benefit shown on screen is a suggestion.
5. **Doctor share uses the doctor's current rates** when the entry is saved, not the rates in force on the bill date. The rates used are stored with each entry.
6. **Payments are not protected against two simultaneous submissions.** Two payments sent at the same moment could together exceed the balance. This applies to OP receipts, IP payments and operations payments. A row lock or serializable transaction is needed.
7. **Tax/GST is not modelled** in any bill.
8. **Daily closing excludes pharmacy sales and membership fees.** They have no cash-receipt ledger yet, and the reports screen says so.
9. Insurance / TPA approval does not change the patient's bill. Remittance and patient share need separate reconciliation, and the screen says so.

## Missing screens or features
10. **No Super Admin screen in the UI.** Hospitals, plans and subscriptions are managed through the `superadmin` API endpoints only.
11. **Staff licence documents and MRD files are not uploaded.** The employee form records names only, and MRD stores a text reference to the physical file.
12. The hospital name and address on letterheads come from the signed-in hospital. There is no hospital-details editing screen.

## Operations and deployment
13. **File storage:** without S3, files go to `wwwroot/uploads` on the API machine. They are not shared between servers and must be included in backups. With S3 enabled, the API uses its EC2 instance role and the bucket must remain private, block public access, and require TLS. File URLs are authenticated API routes; tenant files are scoped to the caller's hospital and onboarding documents require platform-admin access. Configure access logging, CloudTrail S3 data events, and CloudWatch request metrics while accounting for their usage charges.
14. **Not tested in a production setup:** HTTPS termination, reverse proxy, CORS for a separate UI origin, backups and restore, logging retention, load.
15. **.NET 8 runtime:** the code targets net8.0 but was run on .NET 10 with `DOTNET_ROLL_FORWARD=Major`. It must be tested on the runtime that will be used in production.

## Tests
16. `AccessControlTests.Revoking_a_permission_blocks_the_live_session_on_its_next_request` failed once in a full run on 19 November and passed in every run after it (four). The cause is unknown; it may be timing between role changes and the next request.
17. UI test `appointments-settings` fails because it tests a hospital-details form that the received UI no longer has. It needs updating or removing.
18. The MRD, Insurance / TPA and Operation theatre registers were checked by API tests only, not on screen.
