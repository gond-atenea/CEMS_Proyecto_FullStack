# Campus Events Management System (CEMS)

Course Project #1 (COMP2052). CEMS is a server-rendered ASP.NET Core MVC/Razor application with
ASP.NET Core Identity, EF Core, SQL Server, project-owned CSS and an xUnit test project.

[![CEMS CI](https://github.com/gond-atenea/CEMS_Proyecto_FullStack/actions/workflows/cems-ci.yml/badge.svg)](https://github.com/gond-atenea/CEMS_Proyecto_FullStack/actions/workflows/cems-ci.yml)

## Repository layout

- `CampusEvents.slnx` — solution file
- `src/CampusEvents/` — MVC application (`net10.0`)
- `tests/CampusEvents.Tests/` — relational (SQL Server) and authenticated HTTP tests
- `RTM.MD` — requirements traceability matrix (one section per lesson + final reconciliation)
- `docs/Project1-Traceability.md` — evidence context and release record
- `docs/Production-Readiness.md` — operational controls, configuration inventory, privileges, data inventory
- `docs/Operations-SOP.md` — deployment SOP and go/no-go checklist
- `docs/Recovery-and-Incident-Response.md` — outage/restore runbook and incident playbook
- `.github/workflows/cems-ci.yml` — CI quality gate and Release artifact (reusable)
- `.github/workflows/cems-deploy-azure.yml` — CD: reruns CI on `main`, then deploys the same tested ZIP to Azure App Service with OIDC

## Prerequisites

| Tool | Version used | Check |
| --- | --- | --- |
| .NET SDK | 10.0.x (`TargetFramework` `net10.0`) | `dotnet --info` |
| EF Core CLI (local tool) | `dotnet-ef` 10.0.13 | `dotnet ef --version` |
| SQL Server Express LocalDB | 2025 (v17, `MSSQLLocalDB`) | `sqllocaldb info MSSQLLocalDB` |
| Browsers tested | Microsoft Edge (Windows, desktop and narrow DevTools device view) | A second browser engine was not tested. |

LocalDB is Windows-only. On macOS/Linux use an instructor-approved SQL Server endpoint.
If `sqllocaldb` is not on PATH, it is under `C:\Program Files\Microsoft SQL Server\170\Tools\Binn\`.

## First-time setup (from the solution folder)

```cmd
git clone https://github.com/gond-atenea/CEMS_Proyecto_FullStack.git
cd CEMS_Proyecto_FullStack
dotnet tool restore
dotnet restore
```

Store Development configuration in **User Secrets** (never in `appsettings.json` or Git):

```cmd
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Server=(localdb)\MSSQLLocalDB;Database=CampusEventsDb;Trusted_Connection=True;MultipleActiveResultSets=true" --project src\CampusEvents
dotnet user-secrets set "SeedAccounts:Administrator:Email" "admin@campus.local" --project src\CampusEvents
dotnet user-secrets set "SeedAccounts:Administrator:Password" "<your-admin-password>" --project src\CampusEvents
dotnet user-secrets set "SeedAccounts:Organizer:Email" "organizer@campus.local" --project src\CampusEvents
dotnet user-secrets set "SeedAccounts:Organizer:Password" "<your-organizer-password>" --project src\CampusEvents
```

Passwords: 8+ characters with an uppercase letter, a lowercase letter and a digit.

## Database and application

```cmd
dotnet ef migrations list --project src\CampusEvents
dotnet ef database update --project src\CampusEvents --startup-project src\CampusEvents -- --environment Development
dotnet run --project src\CampusEvents
```

Open the URL printed by the application (stop with Ctrl+C). For HTTPS run `dotnet dev-certs https --trust`
once, then `dotnet run --project src\CampusEvents --launch-profile https`.

In Development the app seeds three Categories, a sample organizer and five sample Events, then the
`Organizer`/`Administrator` roles and the two classroom accounts from User Secrets. Seeding never runs in
other environments. Never use `EnsureCreated` or drop a production database; migrations are applied only
through the deployment procedure (`docs/Operations-SOP.md`).

## Automated tests

```cmd
dotnet test .\tests\CampusEvents.Tests\CampusEvents.Tests.csproj --list-tests
dotnet test .\tests\CampusEvents.Tests\CampusEvents.Tests.csproj
```

Each test creates its own `CemsL02Test_<GUID>` database on `(localdb)\MSSQLLocalDB`, applies the
migrations, and drops only that database. To use another SQL Server, set `CEMS_TEST_SQLSERVER` to a
connection string that targets **`master`** of a disposable test server — never an application database.
Test hosts run in the `Testing` environment (`appsettings.Testing.json` raises the account rate limit
because every in-memory test request shares one "unknown" client address; the dedicated rate-limit tests
set their own small budget).

The suite covers catalog filtering/pagination, Identity, Organizer lifecycle and ownership, Registration
capacity (including the competing last-seat test), Administrator workflows, and the Lesson 09 hardening:
generic error page, account rate limiting (HTTP 429), metadata-only HTTP logging, security events, cookie
policy, application time zone, and SQL Server lock interleavings between Edit and
Publish/Cancel/Admin Cancel/Registration Cancel/Register.

## Final-seat verification

1. Automated: `CompetingRequests_ForLastSeat_OnlyOnePersists` and `RegisterAndCapacityEdit_*` (SQL Server).
2. Manual: with a capacity-1 Published Event, two Participants in two browsers press Register; exactly one
   succeeds and the other sees "No places are currently available."; `SELECT COUNT(*) FROM Registrations WHERE EventId = <id>` returns 1.

## Roles, security and error handling

- Participant = any signed-in user. `Organizer` and `Administrator` are independent roles assigned through
  `/AdminUsers` (or Development seeding). A role change appears after the user signs in again.
- Every protected action enforces the role **and** ownership on the server; every POST validates the
  antiforgery token; foreign resources return 404.
- Outside Development, unexpected faults show a generic page (HTTP 500) with a reference ID only.
- Login and Register POSTs are rate-limited (HTTP 429 with `Retry-After`). Identity lockout is intentionally off (see `docs/Production-Readiness.md`).
- HTTP logging records only method, path, status and duration. Security events record IDs, action, outcome and trace ID — never emails, passwords, cookies or rosters.
- Eligibility times use `Application:TimeZoneId` (`America/Puerto_Rico`, UTC−04, no DST), validated at startup.

## Dependency audit

```cmd
dotnet package list --project src\CampusEvents --vulnerable --include-transitive
dotnet package list --project tests\CampusEvents.Tests --vulnerable --include-transitive
```

Update an affected package to a patched **10.0.x** version, rebuild and rerun the tests; record the decision in `docs/Project1-Traceability.md`.

## Release and deployment

**Live application:** https://cems-gdiaz-frg0hqg7fwf4h5du.belgiumcentral-01.azurewebsites.net

**Catalog:** https://cems-gdiaz-frg0hqg7fwf4h5du.belgiumcentral-01.azurewebsites.net/Events

### Pipeline

| Workflow | Trigger | What it does |
| --- | --- | --- |
| `CEMS CI` (`cems-ci.yml`) | Pull request to `main`, manual, or called by CD | Restore → Release build → full SQL Server (LocalDB) test suite → TRX → `dotnet publish` → `cems-release.zip` + `cems-release.sha256` |
| `CEMS Azure Deploy` (`cems-deploy-azure.yml`) | Push to `main`, manual | Calls CI; **only if CI passes**: downloads that run's ZIP, verifies SHA-256, signs in to Azure with OIDC (no stored password), deploys to App Service, smoke-tests `$AZURE_WEBAPP_URL/Events` |

A failing test stops CI, so no Release artifact exists and the deploy job never starts. The pipeline
never runs database migrations.

### Azure environment (Azure for Students)

| Resource | Choice |
| --- | --- |
| Resource group | `rg-cems-gdiaz` (single group for everything) |
| Web App | `cems-gdiaz` — Windows, **Free F1**, .NET 10 runtime, HTTPS Only, region **Belgium Central** |
| Azure SQL | Logical server `cems-sql-gdiaz01.database.windows.net` (region **France Central**), database `cemsdb`, **free offer** (serverless, overage billing disabled, auto-pause when the monthly allowance is used) |
| Regions | The Azure for Students policy allows only European regions (spaincentral, norwayeast, belgiumcentral, francecentral, germanywestcentral). Free F1 quota was 0 in France Central, so the Web App runs in Belgium Central; the application time zone stays `America/Puerto_Rico`. |
| SQL network | Selected networks only: Web App outbound IPs (+ temporary operator IP during migrations) |
| SQL identities | Server admin (migrations only, never in the app) · contained user `cems_runtime` (`db_datareader` + `db_datawriter`) used by the app |
| GitHub → Azure | User-assigned managed identity with a federated credential for `main` (Deployment Center); secrets `AZURE_CLIENT_ID`, `AZURE_TENANT_ID`, `AZURE_SUBSCRIPTION_ID`; variables `AZURE_WEBAPP_NAME` (resource name) and `AZURE_WEBAPP_URL` (full `https://` default domain) |

App Service **App settings** (values never stored in Git or GitHub):

| Name | Value |
| --- | --- |
| `ASPNETCORE_ENVIRONMENT` | `Production` |
| `ConnectionStrings__DefaultConnection` | `Server=tcp:cems-sql-gdiaz01.database.windows.net,1433;Initial Catalog=cemsdb;User ID=cems_runtime;Password=<private>;Encrypt=True;TrustServerCertificate=False;Connection Timeout=60;` |
| `Bootstrap__AdministratorEmail` | Only temporarily, for the first Administrator (see below) |

### Schema migrations (operator step, never in the pipeline)

From the solution root, with your client IP temporarily allowed in the SQL firewall and the **SQL admin**
connection string set only in this terminal:

```cmd
dotnet ef migrations script --idempotent --project src\CampusEvents --startup-project src\CampusEvents -o artifacts\cems-idempotent.sql
set "ConnectionStrings__DefaultConnection=<admin connection string>"
dotnet ef database update --project src\CampusEvents --startup-project src\CampusEvents -- --environment Production
set ConnectionStrings__DefaultConnection=
```

Then remove the temporary firewall rule for your IP.

### First production Administrator (safe bootstrap)

There is no admin-creation endpoint and Development seeding never runs in Production.

1. Register a normal account on the live site (`/Account/Register`) with your own password.
2. In the Web App → Environment variables, add `Bootstrap__AdministratorEmail` = that email → Apply (the app restarts).
3. On startup CEMS creates the `Organizer`/`Administrator` roles and, **only if no Administrator exists yet**, grants Administrator to that existing account.
4. Sign out and in again; the **Administration** menu appears. Delete the `Bootstrap__AdministratorEmail` setting.

Organizer access is then granted from `/AdminUsers`.

### Manual alternative (Azure CLI)

```cmd
dotnet publish .\src\CampusEvents\CampusEvents.csproj -c Release -o .\artifacts\CampusEvents-Release
tar -a -cf .\artifacts\cems-release.zip -C .\artifacts\CampusEvents-Release .
certutil -hashfile .\artifacts\cems-release.zip SHA256
az login
az webapp deploy --resource-group <rg> --name <app-name> --src-path .\artifacts\cems-release.zip --type zip
```

Operational procedures: `docs/Operations-SOP.md`, `docs/Recovery-and-Incident-Response.md`.
After grading, delete the single resource group (this destroys the database) only once evaluation is complete.
