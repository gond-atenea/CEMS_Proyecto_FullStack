# Project 1 — CEMS traceability and acceptance evidence

The requirement-by-requirement matrix lives in the root **`RTM.MD`** (one section per lesson, plus the
"Final SRS reconciliation" table in the Lesson 09 section). This file records the **evidence context**
and the **release record** that those rows refer to. Operational controls are tracked separately in
`docs/Production-Readiness.md`.

## Requirement status legend

- PLANNED: requirement-related implementation is scheduled.
- DEFERRED: requirement-related work has an explicit approved deferral.
- PARTIAL: only part of the required scope is complete or supported by observed results.
- IMPLEMENTED—UNVERIFIED: implementation exists; the relevant observed check is outstanding.
- VERIFIED FOR LESSON SLICE: a bounded behavior has been observed successfully.
- FAILED: an executed check did not meet its expected result.

Place pending procedures in the verification/evidence field and enter their observed results after execution.

## Requirement and acceptance records (summary)

| Requirement / Reference | Implementation / Artifact | Verification / Evidence | Status | Notes |
| --- | --- | --- | --- | --- |
| AC-010 | tests/CampusEvents.Tests/ | `dotnet test --list-tests` discovered ___ ; executed ___ ; passed ___ / failed ___ / skipped ___ | IMPLEMENTED—UNVERIFIED | Expected 122 cases after Lesson 09. Record date and machine. |
| AC-012 | Release publication (CI artifact); approved host | CI run ___ ; commit ___ ; SHA-256 ___ ; host/URL/migration/live smoke: NOT EXECUTED | PARTIAL | Completed in Lesson 10. |
| AC-013 | Root README.md | Fresh-clone walkthrough: ___ | IMPLEMENTED—UNVERIFIED | |

## Evidence context

| Field | Value |
| --- | --- |
| Date | Pending |
| Environment / dataset | Windows ___ ; .NET SDK ___ ; SQL Server LocalDB ___ ; isolated `CemsL02Test_<GUID>` databases (tests) / `CampusEventsDb` (Development seed) |
| Procedure / command or scenario | `dotnet restore .\CampusEvents.slnx` → `dotnet build .\CampusEvents.slnx --no-restore` → `dotnet test .\tests\CampusEvents.Tests\CampusEvents.Tests.csproj --list-tests` → `dotnet test ... --no-restore` |
| Observed outcome | Not executed |
| Commit / repository reference | Pending |

## Manual Production-mode fault check (NFR-SEC-005)

| Field | Value |
| --- | --- |
| Date / machine | ___ |
| Disposable database | `CemsL9Err` on `(localdb)\MSSQLLocalDB` |
| Temporary change | `throw new InvalidOperationException(...)` at the start of `HomeController.Index()` |
| Observed status / content | ___ (expected: HTTP 500, "Something went wrong", Return to Events, Reference; no exception text) |
| `/Home/Error` direct | ___ (expected: HTTP 500) |
| Cleanup | Throw removed ___ ; env vars cleared ___ ; `git diff -- src/CampusEvents/Controllers/HomeController.cs` empty ___ |

## Dependency and release-input record (OPS-SUPPLY)

| Item | Value |
| --- | --- |
| `dotnet --info` SDK | ___ |
| Vulnerability command | `dotnet package list --project src\CampusEvents --vulnerable --include-transitive` (and tests project) |
| Findings (package, version, advisory, severity) | ___ |
| Decision (updated to / exception + next review date) | ___ |
| Re-test after update | `dotnet test` ___ |
| Tracked-file review | `git status --short` and `git ls-files` — no secrets, `.mdf`, exports, `artifacts/`, `publish/` ___ |

## Release record

| Item | Value |
| --- | --- |
| Source commit (`git rev-parse HEAD`) | ___ |
| Local publish | `dotnet publish .\src\CampusEvents\CampusEvents.csproj -c Release -o .\artifacts\CampusEvents-Release` |
| Local archive SHA-256 (`certutil -hashfile ... SHA256`) | ___ |
| CI workflow run URL | ___ |
| CI test counts | ___ |
| CI `cems-release.zip` SHA-256 (job summary) | ___ |
| Failure-gate evidence (deliberately failing assertion run URL) | ___ (expected: job failed, no release artifact) |

## Deployment record (Lesson 10)

| Item | Value |
| --- | --- |
| Deployment path(s) executed | Manual ___ / Hybrid ___ / Automated: NOT EXECUTED / AI agent: NOT EXECUTED |
| Subscription | Azure for Students (ID kept private) |
| Region | ___ |
| Resource inventory | `rg-cems-___`: App Service plan (F1), Web App `___`, SQL server `___`, database `cemsdb` (free offer) |
| Approved cost | $0 (F1 + SQL free offer); budget alerts at $5 / $10 ___ |
| Live URL | https://___.azurewebsites.net |
| Deployed commit | ___ |
| CD run URL | ___ |
| Release ZIP SHA-256 (CI summary / deploy log) | ___ |
| Schema (last `__EFMigrationsHistory` row) | ___ |
| Temporary operator firewall rule removed | ___ (date) |

## Live acceptance checklist (fictional accounts and Events)

| Scenario | Expected result | Observed evidence |
| --- | --- | --- |
| Public catalog and Details | HTTPS; eligible Events; preserved filters and paging | Pending |
| Participant registration and cancellation | Correct eligibility, capacity and persistence | Pending |
| Organizer management and foreign ownership | Authorized mutations; foreign access refused (404) | Pending |
| Administrator and dual-role workflows | Bootstrap Admin; Organizer grant; Category; Admin cancel keeps owner | Pending |
| Rejected mutation | No unauthorized or partial write | Pending |
| Normal redeploy/restart | Persisted records remain; session policy observed | Pending |
| Runtime SQL authority | DML works through the app; `CREATE TABLE` as `cems_runtime` refused | Pending |
| Recovery rehearsal | Azure SQL point-in-time restore to a separate DB, or tabletop | Pending |
