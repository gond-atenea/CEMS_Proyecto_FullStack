# CEMS — Requirements Traceability Matrix (RTM)

Source: CEMS SRS v1.4.0, Section 13. This matrix is updated at the end of every lesson.

Status values: **PLANNED**, **DEFERRED**, **PARTIAL**, **IMPLEMENTED—UNVERIFIED**, **VERIFIED**.

Record real results only after running the checks (date, environment, outcome). Do not mark a row **VERIFIED** from a planned or unexecuted check.

## Lesson 01 — SRS to MVC: First Vertical Slice

| Requirement / Reference | Implementation / Artifact | Verification / Evidence | Status | Notes |
| --- | --- | --- | --- | --- |
| SRS §3.1‑3.2 | `Program.cs`, MVC project `src/CampusEvents`, `wwwroot/css/site.css` (Bootstrap/jQuery removed), `tests/CampusEvents.Tests`, Git repository | Lesson 01 — `dotnet build`: _____ ; `dotnet test`: _____ (date: ____ , env: local Development) | **PARTIAL** | MVC architecture in place. Identity, CI/CD and deployment pending in later lessons. |
| SRS §9.2 | `GET /Events` → `EventsController.Index()` → Razor View → HTML | Manual: DevTools Network on `/Events` — status _____ , `Content-Type` _____ (date: ____ ) | **IMPLEMENTED—UNVERIFIED** | Change to **VERIFIED** after observing `200 OK` and `text/html`. The Lesson 01 temporary-title test was retired in Lesson 02. |

## Lesson 02 — Relational Data and the Public Event Catalog

Test environment: Windows, SQL Server Express LocalDB `(localdb)\MSSQLLocalDB`, isolated `CemsL02Test_<GUID>` databases. `dotnet test` result: discovered ___ / passed ___ / failed ___ / skipped ___ (date: ____ ).

| Requirement / Reference | Implementation / Artifact | Verification / Evidence | Status | Notes |
| --- | --- | --- | --- | --- |
| UC-001 | `EventsController.Index`, `Details`; `Views/Events/Index.cshtml`, `Details.cshtml` | Catalog and Details browser scenarios (date: ____ ) | **PARTIAL** | Public catalog and Details implemented. Pending: search, Category filtering, pagination, registration availability. |
| FR-SRH-001 / BR-EVT-005 | `EventsController.Index`; `Views/Events/Index.cshtml` | Automated: `EventsControllerTests.Index_ReturnsPublishedUpcomingEventsInChronologicalOrder` — _____ . Manual: `/Events` shows only Library Research Night and Career Networking Lunch — _____ | **IMPLEMENTED—UNVERIFIED** | Published + `StartDateTime > now` predicate evaluated in SQL. |
| FR-SRH-002 | `EventsController.Index` (`OrderBy(StartDateTime).ThenBy(Id)`) | Same automated test (ordering and equal-time tie) — _____ ; visible order in browser — _____ | **IMPLEMENTED—UNVERIFIED** | Id tie-breaker makes equal start times deterministic. |
| FR-SRH-003 | `EventsController.Details`; `Views/Events/Details.cshtml`; `Views/Events/EventNotFound.cshtml` | Automated: `Details_DraftOrMissing_ReturnsEventNotFoundWith404` — _____ ; `EventDetailsAndIntegrityTests.Details_PublishedEvent_ReturnsViewWithCategoryAndOrganizer` — _____ . Manual: `/Events/Details/999999` and a Draft id return 404 — _____ | **IMPLEMENTED—UNVERIFIED** | Missing and non-Published ids give the same 404 (no disclosure). |
| FR-SRH-004 | `Views/Events/Details.cshtml` | Manual: Details page shows title, description, Category, location, start/end, organizer, configured capacity — _____ | **PARTIAL** | Current availability needs the registration count (later lesson). |
| FR-SRH-008 | Published-only `Details` query | Direct-link Cancelled Event scenario | **DEFERRED** | Cancelled Events by direct link with visible cancelled status pending. |
| BR-EVT-001 / BR-EVT-003 / BR-EVT-004 | `ApplicationDbContext`; `InitialCemsCatalog` migration (`CK_Events_StartBeforeEnd`, `CK_Events_CapacityPositive`, FK to Categories) | Schema inspection in SQL Server — _____ ; Automated: `EventDetailsAndIntegrityTests.SaveChanges_ZeroCapacity_IsRejectedBySqlServer` — _____ | **IMPLEMENTED—UNVERIFIED** | Constraints enforced by the database. |
| BR-CAT-001 | Category relational mapping | Category-name uniqueness scenario | **DEFERRED** | Case-insensitive unique Category name pending. |
| BR-CAT-002 | Event → Category `DeleteBehavior.Restrict` | Migration FK inspection — _____ | **IMPLEMENTED—UNVERIFIED** | Restricted Category deletion configured. |
| Development seed (AC-013 support) | `Data/DbInitializer.cs`; Development-only call in `Program.cs` | Automated: `DevelopmentSeedTests.SeedAsync_IsIdempotentWithEmptyAndPartialDevelopmentData` (3 cases) — _____ | **IMPLEMENTED—UNVERIFIED** | Inserts only missing sample rows; never overwrites existing ones. |
| NFR-SEC-004–005 / NFR-ACC-002–003 / NFR-COM-002 | Connection string in User Secrets; controlled 404 page; semantic Views; `site.css` | Safe-config review, keyboard/focus check, 404 page without stack trace, narrow viewport — _____ | **PARTIAL** | Needs environment-specific observation. |
| NFR-PER-001–002 | Composed query in `EventsController.Index` | `ToQueryString()` and `Microsoft.EntityFrameworkCore.Database.Command` logs — _____ | **PARTIAL** | Eligibility in SQL; result count still unbounded (pagination in Lesson 03). |
| AC-001 / AC-005 / AC-008–011 / AC-013 | Models, migration, queries, tests, README setup | Migration/restart observations, test output, browser checks, README — _____ | **PARTIAL** | |

## Planned (later lessons)

| Requirement / Reference | Implementation / Artifact | Verification / Evidence | Status | Notes |
| --- | --- | --- | --- | --- |
| FR-SRH-009 | Planned: `EventsController.Index`, `EventSearchViewModel`, pagination CSS | Planned page-boundary, count and retained-filter checks | **PLANNED** — Lesson 3 | CR-003. Public catalog only. |
| FR-REG-004, BR-REG-003 | Planned: registration workflow with capacity enforcement | Planned capacity and final-seat regression evidence | **PLANNED** — Lesson 7 | |
| BR-AUT-004, FR-ADM-001 | Planned: server-enforced Organizer/Administrator operations | Planned authorization and ownership regression scenarios | **PLANNED** — Lessons 4–8 | |
| FR-ADM-003, UC-008 | Planned: `AdminController.Events`, `AdminEventsViewModel`, `Views/Admin/Events.cshtml` | Planned checks for 0, 10, 11, 50+ rows, invalid page size, page retention | **PLANNED** — Lesson 8 | CR-005 (proposed). |
