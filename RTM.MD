# CEMS — Requirements Traceability Matrix (RTM)

Source: CEMS SRS v1.4.0, Section 13. This matrix is updated at the end of every lesson.

Status values: **PLANNED**, **PARTIAL**, **IMPLEMENTED—UNVERIFIED**, **VERIFIED**.

| Requirement / Reference | Implementation / Artifact | Verification / Evidence | Status | Notes |
| --- | --- | --- | --- | --- |
| SRS §3.1‑3.2 | `Program.cs`, MVC project `src/CampusEvents`, `wwwroot/css/site.css` (Bootstrap/jQuery removed), `tests/CampusEvents.Tests`, Git repository | Lesson 01 — `dotnet build`: _____ ; `dotnet test`: _____ (date: ____ , env: local Development) | **PARTIAL** | MVC architecture in place. EF Core, SQL Server, Identity, CI/CD and deployment pending in later lessons. |
| SRS §9.2 | `GET /Events` → `EventsController.Index()` → `Views/Events/Index.cshtml` → HTML | Automated: `EventsControllerTests.Index_ReturnsViewWithExpectedTemporaryTitle` — _____ . Manual: DevTools Network on `/Events` — status _____ , `Content-Type` _____ (date: ____ ) | **IMPLEMENTED—UNVERIFIED** | Change to **VERIFIED** after observing `200 OK` and `text/html` in the browser. |
| FR-ADM-003, UC-008 | Planned: `AdminController.Events`, `AdminEventsViewModel`, `Views/Admin/Events.cshtml` | Planned HTTP and browser checks (0, 10, 11, 50+ rows, invalid page size, page retention after cancellation) | **PLANNED** — Lesson 8 | CR-005 (proposed). |
| FR-SRH-009 | Planned: `EventsController.Index`, `EventSearchViewModel`, `Views/Events/Index.cshtml`, pagination CSS | Planned browser and regression checks of page boundaries, counts and retained filters | **PLANNED** — Lesson 3 | CR-003. Public catalog only. |
| FR-REG-004, BR-REG-003 | Planned: registration workflow with authoritative capacity enforcement | Planned capacity and final-seat regression evidence | **PLANNED** — Lesson 7 | |
| BR-AUT-004, FR-ADM-001 | Planned: server-enforced Organizer/Administrator operations | Planned request-level authorization and ownership regression scenarios | **PLANNED** — Lessons 4–8 | |
