# CEMS — Production-readiness register

Operational decisions and evidence needed to run CEMS safely. These are **not** SRS identifiers; SRS
acceptance stays in `RTM.MD`. Status values: `VERIFIED`, `NOT VERIFIED`, `INCONCLUSIVE`, `NOT APPLICABLE`,
`BLOCKED—HOST NOT SPECIFIED`, `BLOCKED—POLICY UNDECIDED`. Never write secret values in this file.

## 1. Operational control register

| Control ID | Owner | Environment and artifact | Check / observation | Status | Decision or next action |
| --- | --- | --- | --- | --- | --- |
| OPS-ACCOUNT | Application maintainer (student) | `account-post` limiter on Login/Register POST; `HardeningHttpTests` | Allowed → 429 (+Retry-After) → rejected create writes no user → recovered after window: ___ | NOT VERIFIED | Lab budget 5 per minute per path+IP. Lockout stays off (`lockoutOnFailure: false`): lockout would let anyone lock out a classmate; rate limit is the control. Revisit with real traffic and shared campus NAT. |
| OPS-HTTP-LOG | Application/host operator | `AddHttpLogging` (Method, Path, StatusCode, Duration; `CombineLogs`) | Test sink: GET 200 / POST 429 / fault 500 recorded; password, token, cookie, query, roster absent: ___ | NOT VERIFIED | Host: App Service Log stream / filesystem application logging, enabled only while diagnosing, readable only by the subscription owner; no paid Log Analytics. |
| OPS-PRIV | Deployment operator / DBA (student) | Azure SQL: server admin (migrations only) vs contained user `cems_runtime` (reader+writer) | Runtime DML through app ___ ; `CREATE TABLE` as `cems_runtime` refused ___ | NOT VERIFIED | Admin credentials never in App Service settings or GitHub. |
| OPS-SECRETS | Host operator | Connection string, Data Protection keys, cookie/TLS/proxy | Cookie `HttpOnly; Secure; SameSite=Lax` observed in test host: ___ ; restart continuity on host: ___ | NOT VERIFIED | Keys: host-persisted folder (`DataProtection:KeyRingPath` if needed). |
| OPS-DATA | Data/privacy owner (instructor) | Data inventory; security events; redaction test | `SecurityEvents_RoleGrantAndForeignRoster_AreBoundedAndRedacted`: ___ | NOT VERIFIED | Retention period for Registrations and logs: BLOCKED—POLICY UNDECIDED. |
| OPS-SUPPLY | Release maintainer | NuGet advisories; commit; SHA-256 | See `docs/Project1-Traceability.md` | NOT VERIFIED | Patch within the 10.0.x line; record exceptions with a review date. |
| OPS-RECOVERY | DBA / operations / security owner | Backup, SOP, runbook, playbook | Tabletop or LocalDB restore rehearsal: ___ | NOT VERIFIED | Approve RPO/RTO (see §6). |
| OPS-TIME | Application maintainer + instructor | `Application:TimeZoneId = America/Puerto_Rico` | Startup validation; `ApplicationTimePolicyTests`: ___ | BLOCKED—POLICY UNDECIDED | Campus zone assumed UTC−04 (no DST) matching the course test clock; confirm with instructor. |

## 2. Configuration inventory (names and owners only)

| Configuration or asset | Development source | Production owner or source | Required review |
| --- | --- | --- | --- |
| `ConnectionStrings:DefaultConnection` | User Secrets | Host secret store (`ConnectionStrings__DefaultConnection`) or managed identity | Correct target, encrypted transport, least-privilege login |
| `SeedAccounts:*` | User Secrets (Development only) | **Not deployed** | Seeding runs only when `ASPNETCORE_ENVIRONMENT=Development` |
| `ASPNETCORE_ENVIRONMENT` | Launch profile (`Development`) | Host setting `Production` | Exception handler, HSTS, secure cookies |
| `Application:TimeZoneId` | `appsettings.json` (`America/Puerto_Rico`) | Same value (or host override) | Same interpretation on every server; validated at startup |
| `RateLimiting:AccountPost:*` | `appsettings.json` (5 / 60 s); `appsettings.Testing.json` (10000, test hosts only) | Host override if traffic requires | Shared NAT fairness |
| Identity application cookie | `Program.cs` | Application owner | `HttpOnly`, `Secure` (non-Development), `SameSite=Lax`, 8 h sliding |
| Data Protection key ring | Local user profile | Persistent protected folder (`DataProtection:KeyRingPath`) or App Service default | Survives restart; shared if scaled out |
| Proxy, TLS, ports, SQL network | Local Kestrel | Infrastructure operator | Only trusted forwarders; HTTPS; SQL firewall |

## 3. Privilege matrix (five authorities)

| Authority | CEMS responsibility | Privileges that belong elsewhere |
| --- | --- | --- |
| Application runtime SQL principal | EF Core / Identity reads and writes for normal requests | Server administration, migrations, `db_owner`, `sa` |
| Migration/deployment SQL principal | Apply reviewed EF Core migrations during approved releases | Everyday web requests |
| SQL Server instance administrator / DBA | Instance, logins, backups, restore | Being the app's connection identity |
| Identity/security authority | Approve privileged-user provisioning (who becomes Administrator) | Equivalence with CEMS Organizer/Administrator |
| Data/privacy owner | Access to rosters, retention, disclosure, incidents | Authority just because someone knows the DB password |

CEMS `Administrator` is an **application** role. It is not SQL `sysadmin`/`sa`. An Administrator can grant
Organizer to any account (including itself); that power is audited (`OrganizerGrant` security event) and is
reviewed under the incident playbook.

## 4. Session-key, cookie and network policy

- Authentication tickets are protected by ASP.NET Core Data Protection (different from password hashes).
- If the host's key ring is ephemeral, sign-ins are lost on restart: configure `DataProtection:KeyRingPath`
  to a protected persistent folder, or rely on the host's documented persistent key store.
- Cookie: `HttpOnly`, `SameSite=Lax`, `Secure` outside Development, 8-hour sliding expiration.
- Headers: `X-Content-Type-Options: nosniff`, `X-Frame-Options: DENY`, `Referrer-Policy: strict-origin-when-cross-origin`; HSTS outside Development.
- Forwarded headers are **not** trusted by default; enable only for the host's known proxy.

## 5. Participant-data inventory

| Data or association | Used for | Ordinary authorized audience | Exposure and retention question |
| --- | --- | --- | --- |
| `ApplicationUser.DisplayName`, `Email` | Account, sign-in, roster | Account holder; owning Organizer / dual-role; Administrator user list | Screenshots and exports must use fictional data |
| Identity role membership, login state | Authorization | Server; Administrators | Who reviews grants? (security owner) |
| `Event.OrganizerId` | Ownership decisions | Server; management views | Not shown in debug output |
| `Registration` (UserId, EventId, CreatedAt) | Capacity, My Registrations, roster | Participant (own); authorized Organizer | Retention after an Event: BLOCKED—POLICY UNDECIDED |
| Role-management actions | Privilege assignment | Administrators, incident reviewers | Security events contain IDs only |
| SQL backups, diagnostics, student evidence | Recovery, verification | Designated operators / instructor | Encrypted storage and disposal |

Security-event schema: `occurred_at_utc | actor_user_id | action | target_type | target_id | outcome | trace_id`.
Implemented events: `OrganizerGrant`, `OrganizerRemove`, `AdminCancelEvent`, `RosterRead` (denied/missing),
`ForeignRosterRead` (dual-role allowed), `LoginFailed` (no submitted email).

## 6. Readiness decision

| Control | Responsible owner | Evidence/location | Decision or outstanding action |
| --- | --- | --- | --- |
| HTTP/account abuse control | Application maintainer | `HardeningHttpTests`; §1 | Lab budget accepted for the course; revisit for real traffic |
| Application and SQL privileges | Deployment operator / DBA | §3 | Pending Lesson 10 host |
| Authentication sessions and key ring | Host security owner | §4 | Pending restart observation on host |
| Participant information | Data/privacy owner | §5; redaction test | Retention pending |
| Database recovery | DBA / backup operator | `docs/Recovery-and-Incident-Response.md` | RPO ___ / RTO ___ (proposal: RPO 24 h, RTO 4 h for the course) |
| Incident response | Security/operations owner | Playbook | Tabletop record ___ |

**Release-readiness decision (Lesson 09):** ___ (GO for Lesson 10 deployment / NO-GO with reasons).

## 7. Azure hosting controls (Lesson 10)

| Control | Decision | Observation |
| --- | --- | --- |
| Cost | Web App **Free F1**; Azure SQL **free offer** with auto-pause on exhaustion; no Application Insights / Log Analytics; budget alerts | ___ |
| HTTPS | App Service **HTTPS Only** on; HSTS from the app; minimum TLS 1.2 | ___ |
| SQL network | Selected networks; only Web App outbound IPs; operator IP only during migration; "Allow Azure services" **off** | ___ |
| Deployment identity | User-assigned identity + federated credential for `main`; role scoped to the Web App; no publish profile or client secret | ___ |
| Data Protection keys | App Service default persistent key store (`%HOME%\ASP.NET\DataProtection-Keys`); sign-in survives restart | ___ |
| Production Administrator | `ProductionBootstrap` via temporary `Bootstrap__AdministratorEmail`; removed after use | ___ |
| Time zone | `Application:TimeZoneId` = `America/Puerto_Rico`; if the host rejects it, set `Application__TimeZoneId` = `SA Western Standard Time` (same UTC−04, no DST) | ___ |
| Cleanup | Delete `rg-cems-___` only after grading; remove the federated credential/identity | ___ |
