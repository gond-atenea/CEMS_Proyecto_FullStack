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
- `.github/workflows/cems-ci.yml` — CI quality gate and Release artifact

## Prerequisites

| Tool | Version used | Check |
| --- | --- | --- |
| .NET SDK | 10.0.x (`TargetFramework` `net10.0`) | `dotnet --info` |
| EF Core CLI (local tool) | `dotnet-ef` 10.0.13 | `dotnet ef --version` |
| SQL Server Express LocalDB | 2025 (v17, `MSSQLLocalDB`) | `sqllocaldb info MSSQLLocalDB` |
| Browsers tested | ___ and ___ | |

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

CI (`.github/workflows/cems-ci.yml`) runs on every pull request to `main`: restore, Release build, the full
SQL Server test suite on LocalDB, TRX upload, `dotnet publish`, `cems-release.zip` and its SHA-256 in the job
summary. A failing test stops the job before any Release artifact is produced.

Local Release package:

```cmd
dotnet publish .\src\CampusEvents\CampusEvents.csproj -c Release -o .\artifacts\CampusEvents-Release
tar -cf .\artifacts\CampusEvents-Release.tar -C .\artifacts\CampusEvents-Release .
certutil -hashfile .\artifacts\CampusEvents-Release.tar SHA256
```

The host must provide `ASPNETCORE_ENVIRONMENT=Production` and `ConnectionStrings__DefaultConnection`
through its protected configuration. Deployment (CD), production migration and the live URL are added in
Lesson 10. **Deployed URL:** _pending Lesson 10_.
