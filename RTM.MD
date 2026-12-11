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

## Lesson 03 — Search, Filtering, Pagination, and View-Specific Models

Test environment: Windows, SQL Server Express LocalDB `(localdb)\MSSQLLocalDB`, isolated `CemsL02Test_<GUID>` databases, fixed clock 2026-04-15 12:00 (UTC−04). `dotnet test` result: discovered ___ / passed ___ / failed ___ / skipped ___ (date: ____ ).

| Requirement / Reference | Implementation / Artifact | Verification / Evidence | Status | Notes |
| --- | --- | --- | --- | --- |
| UC-001 | `EventsController.Index` (search, Category, page, pageSize) and retained `Details` | Browser catalog and Details scenarios — _____ | **PARTIAL** | Registration availability and Cancelled direct-link Details remain open. |
| FR-SRH-001–002 | `EventsController.Index` base predicate + `OrderBy(StartDateTime).ThenBy(Id)` | `Index_ReturnsPublishedUpcomingEventsInChronologicalOrder` — _____ ; `Index_Pagination_UsesAllowedSizesAndStablePageBoundaries` ordering assertion — _____ | **IMPLEMENTED—UNVERIFIED** | Eligibility kept in every search and page. |
| FR-SRH-003 | `EventsController.Details`; `Views/Events/Details.cshtml` | `Details_DraftOrMissing_ReturnsEventNotFoundWith404` — _____ ; Details link walk — _____ | **IMPLEMENTED—UNVERIFIED** | Unchanged from Lesson 02. |
| FR-SRH-004 / FR-SRH-008 | Details scope | Availability and Cancelled direct-link behavior pending | **PARTIAL** | |
| FR-SRH-005–006 | Title/location `Contains` + Category `Where` in `Index`; GET form in `Views/Events/Index.cshtml` | `Index_SearchAndCategory_ReturnsOnlyMatchingPublicEvents` — _____ ; browser: `Library`, `Student Center`, Academic, Library+Career — _____ | **IMPLEMENTED—UNVERIFIED** | Filters intersect with AND; never broaden eligibility. |
| FR-SRH-007 | Empty-state branch in `Index.cshtml` | `Index_NoPublicMatches_NormalizesPageAndReturnsEmptyState` — _____ ; `/Events?search=unmatched-value` HTTP 200 — _____ | **IMPLEMENTED—UNVERIFIED** | No range text or page links on zero matches. |
| FR-SRH-009 | `CountAsync` before `Skip/Take`; `EventSearchViewModel`; First/Previous/Next/Last links | Pagination theory (10/25/50) — _____ ; browser checks with 54-row practice dataset — _____ | **IMPLEMENTED—UNVERIFIED** | Links preserve search, Category and page size; form resets to page 1. |
| SRS §11 (public catalog page boundaries) | Page normalization in `Index` | `Index_PageNumber_NormalizesAgainstFilteredMatches` (4 cases) — _____ ; `EventsHttpTests` `page=abc` — _____ | **IMPLEMENTED—UNVERIFIED** | Missing/malformed/zero/negative → 1; above range → last filtered page. |
| pageSize contract (10/25/50, HTTP 400) | `AllowedPageSizes`; `ErrorPageViewModel`; `Views/Shared/BadRequest.cshtml` | `Index_UnsupportedPageSize_ReturnsBadRequestViewAnd400` (3 cases) — _____ ; `EventsHttpTests` `pageSize=abc`, `pageSize=0` — _____ | **IMPLEMENTED—UNVERIFIED** | Explicit invalid size → 400 with HTML explanation. |
| NFR-PER-002 | Composed query; `Take(pageSize)` ≤ 50 rows | SQL log shows `WHERE`, `ORDER BY`, `OFFSET … FETCH` — _____ | **PARTIAL** | No measured performance evidence yet. |
| NFR-ACC-001–003 / NFR-COM-002 | Labels, `<nav aria-label>`, `site.css` responsive grid | Keyboard and narrow-viewport inspection — _____ | **PARTIAL** | |
| AC-001 / AC-010 | Catalog and automated checks | Full acceptance evidence | **PARTIAL** | Final-system acceptance remains open. |

## Lesson 04 — Identity, Authentication, Roles, and Protected Access

Branch / commit: lesson-04 / ______ · Target: net10.0 · Database: Windows LocalDB (Development `CampusEventsDb`; tests use isolated `CemsL02Test_<GUID>` databases).
`dotnet test` result: discovered ___ / passed ___ / failed ___ / skipped ___ (date: ____ ).
Migration upgrade check (`AddIdentityAuthentication`): `seed-organizer-001` preserved — ___ ; `Events.OrganizerId` unchanged — ___ ; no `DropTable("AspNetUsers")` — ___ .

| Requirement / Reference | Implementation / Artifact | Verification / Evidence | Status | Notes |
| --- | --- | --- | --- | --- |
| UC-002, FR-ACC-001–002 | `AccountController.Register`, `RegisterViewModel`, Identity store (`RequireUniqueEmail`) | `AuthenticationHttpTests.DuplicateRegistration_IsRejectedWithoutCreatingSecondAccount` — _____ ; browser register + duplicate — _____ | **IMPLEMENTED—UNVERIFIED** | Registration does not sign in automatically; confirmation shown on `/Events`. |
| FR-ACC-003–004 | `AccountController.Login`, `SignInManager.PasswordSignInAsync` | `AuthenticatedParticipant_WithIdentityCookie_CanAccessParticipantPage` — _____ ; `UnknownEmail_AndWrongPassword_ShowSameGenericLoginError` — _____ | **IMPLEMENTED—UNVERIFIED** | Same `Invalid login attempt.` for unknown email and wrong password. |
| FR-ACC-005, NFR-SEC-003 | Logout POST with `[ValidateAntiForgeryToken]`; antiforgery on all account forms | `Logout_RejectsMissingToken_ThenEndsSignedInSession` — _____ | **IMPLEMENTED—UNVERIFIED** | Tokenless POST → 400; valid POST ends the session. |
| FR-ACC-006, BR-AUT-001 | `ParticipantController` `[Authorize]`; `UseAuthentication` before `UseAuthorization` | `Anonymous_ParticipantRequest_RedirectsToLoginWithLocalReturnUrl` — _____ | **IMPLEMENTED—UNVERIFIED** | |
| FR-ACC-007 | `Url.IsLocalUrl` + `LocalRedirect` in Login | `ExternalReturnUrl_FallsBackToLocalEventsPage` — _____ ; browser `?returnUrl=https://attacker.example/` — _____ | **IMPLEMENTED—UNVERIFIED** | Open-redirect protection. |
| BR-AUT-003–004, NFR-SEC-001 | `RoleNames`; `[Authorize(Roles = …)]`; `IdentitySeedData` (Development) | `AuthenticatedParticipant_RoleProtectedProbe_IsDenied` (403) — _____ ; `OrganizerRole_AllowsTestOnlyProtectedEndpoint` (200) — _____ | **IMPLEMENTED—UNVERIFIED** | Role enforced on the server, not by navigation visibility. |
| NFR-SEC-002 | ASP.NET Core Identity password hashing; password policy (8+, digit, upper, lower) | Source review; `PasswordHash` column populated — _____ | **IMPLEMENTED—UNVERIFIED** | |
| NFR-SEC-004 | Seed account credentials and connection string in User Secrets only | `git diff` / staged-file review shows no secrets — _____ | **IMPLEMENTED—UNVERIFIED** | |
| NFR-SEC-005 | AccessDenied page (403), generic errors | Browser `/Account/AccessDenied` — _____ | **PARTIAL** | Global exception handling reviewed in a later lesson. |
| NFR-USA-002, NFR-ACC-001–003 | Labeled Register/Login forms, validation summary and field messages | Keyboard + narrow viewport check — _____ | **PARTIAL** | |
| AC-002, AC-010 | 8 authentication HTTP tests + retained catalog suite | Full `dotnet test` — _____ | **PARTIAL** | |

## Lesson 05 — Organizer Event Forms, Validation, and Ownership

Branch / commit: lesson-05 / ______ · `dotnet test` result: discovered ___ / passed ___ / failed ___ / skipped ___ (date: ____ ). No new migration (`EventInputModel` is a request model, not an entity).

| Requirement / Reference | Implementation / Artifact | Verification / Evidence | Status | Notes |
| --- | --- | --- | --- | --- |
| UC-005, FR-EVT-001–003 | `EventsController.Create` (GET/POST), `EventInputModel`, `Views/Events/Create.cshtml` | `OrganizerEventHttpTests.Create_ValidPost_ForcesAuthenticatedOwnerAndDraft` — _____ ; browser valid Create → Manage — _____ | **PARTIAL** | Owner, `Draft` and `CreatedAt` assigned on the server; forged `OrganizerId`/`Status`/`CreatedAt` ignored. Publish/Cancel/Delete in Lesson 06. |
| FR-EVT-005, BR-AUT-002 | `EventsController.Manage` (owner-scoped query), `Views/Events/Manage.cshtml` | `Manage_RealRoleAndOwnerScoping_IsEnforced` — _____ | **IMPLEMENTED—UNVERIFIED** | Anonymous → Login; Participant → AccessDenied; Organizer sees only own Events (all statuses). |
| FR-EVT-004, BR-EVT-001, BR-EVT-003, BR-EVT-004 | `[Required]`, `[Range]`, `IValidatableObject` (end after start), `ValidateCategoryAsync` (`AnyAsync`), DB FK/check constraints | `Create_InvalidInput_RedisplaysFormWithoutWrite` (required, whitespace, time, capacity, category) — _____ | **PARTIAL** | Rejected input keeps attempted values, rebuilds Category options, inserts nothing. |
| FR-EVT-006, BR-AUT-004 | `EventsController.Edit` GET/POST re-query `Id + OrganizerId + Draft` | `Edit_ForeignOrIneligibleEvent_DoesNotMutate` (foreign, published, cancelled) — _____ ; `Edit_OwnedDraft_ValidAndInvalidPosts_PreserveBoundaries` — _____ | **PARTIAL** | Foreign/ineligible IDs → 404 on GET and POST; stored row unchanged. Published-capacity floor (BR-EVT-009) in Lesson 06+. |
| NFR-SEC-003, NFR-REL-001–002 | `[ValidateAntiForgeryToken]` on Create/Edit POST; validation before mutation; PRG redirect | Same HTTP tests (row snapshots before/after) — _____ | **IMPLEMENTED—UNVERIFIED** | |
| NFR-USA-002, NFR-ACC-001–003, NFR-COM-002 | Labeled controls, validation summary + field messages, responsive `site.css` | Keyboard focus, narrow viewport, retained values — _____ | **IMPLEMENTED—UNVERIFIED** | |
| FR-SRH-009, FR-ACC-001–007, AC-010 | Inherited catalog + Identity suites | Full `dotnet test` (catalog, auth, organizer) — _____ | **PARTIAL** | |

## Lesson 06 — Event Lifecycle, Business Rules, and Protected Mutations

Branch / commit: lesson-06 / ______ · Fixed test clock 2026-04-15 12:00 (UTC−04). `dotnet test` result: discovered ___ / passed ___ / failed ___ / skipped ___ (date: ____ ). No new migration.

| Requirement / Reference | Implementation / Artifact | Verification / Evidence | Status | Notes |
| --- | --- | --- | --- | --- |
| UC-005, FR-EVT-007, BR-EVT-002 | `EventsController.Publish` (POST, antiforgery, owner query, Draft + `StartDateTime > now`); Publish form in `Manage.cshtml` | `Publish_OwnedFutureDraft_UpdatesStateAndPublicDiscovery` — _____ ; `Publish_RejectedStatesOrTimes_NeverWrite` (published, cancelled, at-start, past-start) — _____ | **IMPLEMENTED—UNVERIFIED** | Exact start time is refused (strict comparison). |
| FR-EVT-008, BR-EVT-005, FR-SRH-001–002, FR-SRH-009 | Inherited `Index` (Published + upcoming, search, Category, 10/25/50) | Same Publish test: Event absent → present → absent in `/Events?search=…&pageSize=25` — _____ | **IMPLEMENTED—UNVERIFIED** | Public catalog unchanged. |
| FR-EVT-009, BR-EVT-006 | `EventsController.Cancel` (Published + before start) | `Cancel_RefusesIneligibleStateOrStart` (draft, cancelled, at-start, past-start) — _____ | **IMPLEMENTED—UNVERIFIED** | Refusals redirect with `error-message`; row unchanged. |
| FR-EVT-010, FR-SRH-008, BR-EVT-007 | Cancel keeps the row; `Details` accepts Published or Cancelled and shows "This Event has been cancelled." | Publish test: Cancelled Details HTTP 200 with notice — _____ ; republish refused (`Publish_…("cancelled")`) — _____ | **IMPLEMENTED—UNVERIFIED** | Cancelled is terminal; Draft Details still 404. |
| FR-EVT-011, BR-EVT-008 | `Delete` GET (read-only confirmation) + `DeleteConfirmed` POST (owner + Draft) | `Delete_ConfirmationGetIsSafe_AndPostDeletesDraft` — _____ ; `Delete_RefusesPublishedCancelledAndForeign` — _____ | **PARTIAL** | Zero-current-Registration condition added in Lesson 07. |
| FR-EVT-004, FR-EVT-006, BR-EVT-009–010 | Edit GET/POST accept owned Draft or Published; Cancelled → refusal redirect | `Edit_Published_ValidAndInvalidChanges` — _____ ; `Edit_CancelledIsRefused` — _____ ; `Edit_ForeignOrIneligibleEvent_DoesNotMutate` (foreign, cancelled) — _____ | **PARTIAL** | Capacity floor (current Registrations) added in Lesson 07. |
| FR-EVT-005, FR-ACC-006, BR-AUT-001–002, BR-AUT-004, NFR-SEC-001, NFR-SEC-003 | `[Authorize(Roles = Organizer)]` + owner query on every command; `[ValidateAntiForgeryToken]` | `LifecyclePosts_RequireRoleAndAntiforgery` (Publish, Cancel, DeleteConfirmed, Edit) — _____ ; `Lifecycle_ForeignOwnerCannotMutate` (Publish, Cancel) — _____ | **IMPLEMENTED—UNVERIFIED** | Anonymous → Login; Participant → AccessDenied; no token → 400; foreign ID → 404. |
| NFR-USA-003–004, NFR-ACC-001–003 | Delete confirmation page; `TempData` `status-message` (role=status) / `error-message` (role=alert) | Keyboard, focus and narrow-viewport checks — _____ | **IMPLEMENTED—UNVERIFIED** | |
| NFR-REL-001–002, AC-003, AC-005, AC-009–010 | Guarded mutations + row snapshots before/after | Full `dotnet test` — _____ | **PARTIAL** | Registration/capacity coverage in Lesson 07. |

## Lesson 07 — Participant Registration, Capacity, and Reliability

Branch / commit: lesson-07 / ______ · Migration `AddParticipantRegistrations` (table `Registrations`, FKs Restrict, index `EventId`, unique `(UserId, EventId)`) — inspected ___ / applied ___ . `dotnet test` result: discovered ___ / passed ___ / failed ___ / skipped ___ (date: ____ ).

| Requirement / Reference | Implementation / Artifact | Verification / Evidence | Status | Notes |
| --- | --- | --- | --- | --- |
| UC-003, FR-REG-001–005, BR-REG-001–004 | `Registration` entity; `RegistrationService.TryRegisterAsync` (transaction + `UPDLOCK, HOLDLOCK` on the Event row, re-check status/start/duplicate/count); `RegistrationsController.Register` (`[Authorize]`, antiforgery) | `RegistrationServiceTests` (Draft, Cancelled, duplicate, competing last seat) — _____ ; `Register_ValidPost_PersistsAndConfirms`, `Register_DraftPost_ExplainsUnavailability`, `Register_RequiresAuthenticationAndAntiforgery` — _____ | **IMPLEMENTED—UNVERIFIED** | Last seat: exactly one `Success`, one `Full`; count ≤ Capacity. |
| FR-REG-003 (defense in depth) | Application duplicate check + SQL Server unique index `(UserId, EventId)`; SQL errors 2601/2627 mapped to `Duplicate` | `SameUser_CannotRegisterTwice` — _____ | **IMPLEMENTED—UNVERIFIED** | |
| UC-004, FR-REG-006–008, BR-REG-005–006 | `RegistrationsController.Mine` (owner-scoped), `Cancel` (Id + UserId, before start, deletes row) | `OwnCancellation_DoesNotDeleteAnotherUsersRegistration` — _____ | **IMPLEMENTED—UNVERIFIED** | Foreign Registration ID → 404, row kept; own cancel releases the place. |
| FR-SRH-004, FR-SRH-008 | `EventDetailsViewModel`; Details shows Capacity, current registrations, remaining capacity | `Details_PublishedEvent_ProvidesCurrentAvailabilityModel` — _____ ; browser — _____ | **IMPLEMENTED—UNVERIFIED** | Counts derived from rows, not stored. Cancelled Details still visible. |
| FR-EVT-011, BR-EVT-008 | `DeleteConfirmed` inside a transaction with the Event lock; refuses when Registrations exist | `DraftDelete_WithRegistration_IsRefused` — _____ | **IMPLEMENTED—UNVERIFIED** | Completes the Lesson 06 PARTIAL. |
| FR-EVT-004, FR-EVT-006, BR-EVT-009 | Edit POST under the same Event lock; Capacity floor = current count | `PublishedCapacity_BelowCurrentCount_IsRejected` — _____ ; `RegisterAndCapacityEdit_OrderedWritesPreserveInvariant` (2) — _____ ; `RegisterAndCapacityEdit_CompetingPostsPreserveInvariant` — _____ | **IMPLEMENTED—UNVERIFIED** | Completes the Lesson 06 PARTIAL. |
| NFR-REL-001–003, AC-005, AC-009 | Transactions, constraints, controlled refusals | Relational + HTTP tests above; optional two-session SQL lock observation — _____ | **PARTIAL** | Cancel vs. Edit start-time race coordinated in Lesson 09. |
| AC-004 | Register, Mine, Cancel end-to-end | Browser + database scenarios — _____ | **IMPLEMENTED—UNVERIFIED** | |
| AC-010 | Cumulative suite incl. registration eligibility/capacity and authorization tests | Full `dotnet test` — _____ | **PARTIAL** | |

## Lesson 08 — Organizer Oversight and Administrator Workflows

Branch / commit: lesson-08 / ______ · Migration `EnforceCategoryNameUniqueness` (`Categories.Name` → `nvarchar(100)`, collation `SQL_Latin1_General_CP1_CI_AS`, unique `IX_Categories_Name`) — preflight duplicate/length queries ___ ; inspected ___ ; applied ___ . `dotnet test` result: discovered ___ / passed ___ / failed ___ / skipped ___ (date: ____ ).

| Requirement / Reference | Implementation / Artifact | Verification / Evidence | Status | Notes |
| --- | --- | --- | --- | --- |
| UC-006, FR-REG-009, FR-REG-010 | `EventsController.Registrations` (`[Authorize(Roles = Organizer)]`, Event predicate `owner OR Administrator`), `OrganizerRegistrationViewModel`, `Views/Events/Registrations.cshtml`; link on every owned Manage card | `OrganizerOversight_OwnerForeignAndDualRoleScopesAreEnforced` — _____ ; `RegistrationLinks_ReflectIndependentRolesAndOwnerScope` — _____ | **IMPLEMENTED—UNVERIFIED** | Foreign Event → 404 with no participant data; Administrator-only cannot use this Organizer endpoint. |
| FR-ADM-001, BR-AUT-003, BR-AUT-004 | Class-level `[Authorize(Roles = Administrator)]` on `AdminController`, `AdminUsersController`, `AdminCategoriesController` | `AdminRoutes_RequireAdministrator` (4 routes) — _____ | **IMPLEMENTED—UNVERIFIED** | Navigation link is discoverability only. |
| FR-ADM-002, UC-007 | `AdminUsersController.GrantOrganizer` / `RemoveOrganizer` (existing users, Organizer role only) | `OrganizerRole_GrantAndRemoveChangeMembershipOnly` — _____ | **IMPLEMENTED—UNVERIFIED** | New session reflects the change; `Event.OrganizerId` unchanged. |
| FR-ADM-003, UC-008 | `AdminController.Events`: all owners/statuses, `(StartDateTime, Id)` order, `CountAsync` + `Skip/Take`, 10/25/50, HTTP 400 for invalid size, page normalization | `AdminEvents_EmptyAndFirstPageBoundaries_AreExplicit` (0, 1, 10, 11) — _____ ; `AdminEvents_PaginatesAcrossAllOwnersAndStatuses_WithStablePageState` (57 Events) — _____ | **IMPLEMENTED—UNVERIFIED** | CR-005. Page state kept after cancellation (`page=2&pageSize=25`). |
| FR-ADM-004, FR-EVT-010, UC-008 | `AdminController.CancelEvent` (POST, antiforgery, Published + `StartDateTime > now`) | `AdminCancel_FuturePublishedOtherOwnersEvent_RetainsOrganizerId` — _____ ; `AdminCancel_MissingAntiforgeryTokenIsRejected` — _____ ; `AdminCancel_RejectsInvalidStateAndTime` (4) — _____ | **IMPLEMENTED—UNVERIFIED** | Status changes only; owner retained. Event-row lock with Edit in Lesson 09. |
| FR-ADM-005, FR-ADM-006, BR-CAT-001 | `CategoryInputModel` (`[Required]`, `[StringLength(100)]`), collation-aware pre-check, unique index, narrow 2601/2627 handler | `Categories_CaseVariantNamesConflict` — _____ ; `CategoryDatabase_UniqueIndexRejectsCaseVariants` — _____ | **IMPLEMENTED—UNVERIFIED** | Completes the Lesson 02 DEFERRED row. |
| FR-ADM-007, BR-CAT-002 | Delete confirmation GET; `DeleteConfirmed` POST re-checks usage; Restrict FK + narrow 547 handler | `CategoryDelete_ReferencedRefusedAndUnusedSucceeds` — _____ | **IMPLEMENTED—UNVERIFIED** | |
| FR-ACC-006, AC-006, AC-007 | Participant, Organizer and Administrator protections | Cross-role HTTP matrix above — _____ | **PARTIAL** | Reconcile with earlier lessons in Lesson 09. |
| AC-005, AC-009, AC-010 | Constraints, controlled refusals, cumulative suite | Full `dotnet test` — _____ | **PARTIAL** | |

## Lesson 09 — Hardening, Regression Testing, and Release Engineering

Branch / commit: lesson-09 / ______ · `dotnet test` result: discovered ___ / passed ___ / failed ___ / skipped ___ (date: ____ , Windows + LocalDB). CI run URL: ______ · Release ZIP SHA-256: ______ . Evidence context and release record: `docs/Project1-Traceability.md`; operational controls: `docs/Production-Readiness.md`.

### New Lesson 09 rows

| Requirement / Reference | Implementation / Artifact | Verification / Evidence | Status | Notes |
| --- | --- | --- | --- | --- |
| NFR-SEC-005, SRS §11, AC-009 | `HomeController.Error` (HTTP 500, `no-store`), `Views/Shared/Error.cshtml` (neutral text, Return to Events, Reference ID), `UseExceptionHandler("/Home/Error")` outside Development | `UnexpectedFault_NonDevelopment_ReturnsGeneric500WithoutDetails` (GET, POST) — _____ ; `ErrorRoute_DirectRequest_IsGeneric500` — _____ ; `ExpectedRefusals_KeepTheirEstablishedResponses` — _____ ; manual Production-mode temporary fault — _____ | **IMPLEMENTED—UNVERIFIED** | Fault route exists only in the test assembly. |
| NFR-REL-002, NFR-REL-003, AC-005 (lifecycle coordination) | `Services/EventWriteLock` (one lock protocol) used by Register, Edit, DeleteConfirmed, Publish, Organizer Cancel, Admin CancelEvent, Registration Cancel | `LifecycleConcurrencyTests` — 5 pairs × both orders (10 cases), SQL Server lock observed through `sys.dm_exec_requests` — _____ | **IMPLEMENTED—UNVERIFIED** | Selected schedules only, not every interleaving. Missing lock observation = INCONCLUSIVE. |
| BR-EVT (time rules), FR-REG eligibility | `ApplicationTimeProvider` + `Application:TimeZoneId` (validated at startup) | `LocalNow_UsesApplicationZone_NotHostZone` — _____ ; `ConfiguredZone_IsValid_AndHasNoDaylightSavingShift` — _____ ; `Registration_AtExactStartBoundary_UsesApplicationZone` (−1/0/+1 min) — _____ | **IMPLEMENTED—UNVERIFIED** | Zone `America/Puerto_Rico` (UTC−04, no DST) pending instructor approval. |
| NFR-SEC-002 (account abuse) | `AddRateLimiter` policy `account-post` on Login/Register POST; lockout decision documented | `AccountPosts_RateLimit_AllowRefuseAndRecover` — _____ ; `RateLimitPolicy_AppliesOnlyToAccountFormPosts` — _____ ; `FailedLogin_IsGeneric_AndDoesNotEnumerateAccounts` — _____ | **IMPLEMENTED—UNVERIFIED** | Operational control OPS-ACCOUNT. |
| NFR-SEC-004 (diagnostics, sessions) | Metadata-only `AddHttpLogging`; cookie `HttpOnly`/`Secure`/`SameSite=Lax`; nosniff / X-Frame-Options / Referrer-Policy | `HttpLogging_RecordsMetadataOnly_ForNormal429And500` — _____ ; `SessionCookieAndSecurityHeaders_MatchPolicy` — _____ | **IMPLEMENTED—UNVERIFIED** | OPS-HTTP-LOG, OPS-SECRETS. Host sink pending Lesson 10. |
| Security events (operational) | `Security/SecurityEventLog`; OrganizerGrant/Remove, AdminCancelEvent, RosterRead, ForeignRosterRead, LoginFailed | `SecurityEvents_RoleGrantAndForeignRoster_AreBoundedAndRedacted` — _____ ; `DualRoleForeignRosterRead_IsAllowedAndAudited` — _____ | **IMPLEMENTED—UNVERIFIED** | OPS-DATA. IDs only; no names, emails, rosters or secrets. |
| CI (rubric) | `.github/workflows/cems-ci.yml` (windows-2025, LocalDB, Release build, tests, TRX, publish, ZIP + SHA-256) | PR run URL — _____ ; deliberate failing-assertion run URL — _____ | **IMPLEMENTED—UNVERIFIED** | CD workflow added in Lesson 10. |

### Final SRS reconciliation (Lessons 1–9)

| Requirement / Reference | Implementation / Artifact | Verification / Evidence | Status | Notes |
| --- | --- | --- | --- | --- |
| UC-001, FR-SRH-001–FR-SRH-009, AC-001 | Public `EventsController.Index/Details`, `EventSearchViewModel`, Index/Details Razor, composed SQL query | Catalog tests (L02–L03) — _____ ; local browser 10/25/50 + boundaries — _____ ; deployed — NOT EXECUTED (Lesson 10) | **PARTIAL** | |
| UC-002, FR-ACC-001–FR-ACC-007, AC-002 | `AccountController`, Identity cookie config, Logout POST | `AuthenticationHttpTests` — _____ ; deployed login — NOT EXECUTED | **PARTIAL** | Generic invalid-login message; local ReturnUrl only. |
| UC-005, FR-EVT-001–FR-EVT-011, BR-EVT-001–BR-EVT-010, AC-003 | Event forms, owner-scoped actions, lifecycle transitions under Event lock | `OrganizerEventHttpTests` lifecycle cases — _____ ; local browser — _____ | **PARTIAL** | |
| UC-003, UC-004, FR-REG-001–FR-REG-008, AC-004 | `RegistrationService`, `RegistrationsController`, My Registrations | `RegistrationServiceTests` + HTTP cases — _____ ; refresh check — _____ | **PARTIAL** | |
| BR-REG-002–BR-REG-004, BR-EVT-009, BR-CAT-001–BR-CAT-002, AC-005 | SQL constraints, Registration transaction, Category index/FK | Relational tests — _____ | **PARTIAL** | |
| UC-006, FR-REG-009, FR-REG-010, AC-006 | `EventsController.Registrations` (owner OR dual-role) | Owner/foreign/dual-role HTTP tests — _____ ; browser — _____ | **PARTIAL** | |
| UC-007, UC-008, FR-ADM-001–FR-ADM-007, AC-007 | Admin Events, AdminUsers, AdminCategories | Admin tests — _____ ; browser — _____ | **PARTIAL** | |
| NFR-REL-001, AC-008 | EF Core persisted state, migrations | Refresh / restart persistence — _____ | **PARTIAL** | |
| SRS §11, NFR-SEC-005, AC-009 | Controlled refusals + generic Error handler | Hardening tests + manual Production-mode fault — _____ | **PARTIAL** | |
| AC-010 | `tests/CampusEvents.Tests/` | Full run: discovered ___ / passed ___ / failed ___ (date ___) | **IMPLEMENTED—UNVERIFIED** | Expected 122 cases. |
| NFR-SEC-001 | Role + owner guards on every protected route | Direct-URL HTTP matrix — _____ | **IMPLEMENTED—UNVERIFIED** | |
| NFR-SEC-002 | Identity password hashing, password policy, rate limit | Config review + auth tests — _____ | **IMPLEMENTED—UNVERIFIED** | |
| NFR-SEC-003 | `[ValidateAntiForgeryToken]` on every POST; tokens in every form | Missing-token tests + `grep` audit — _____ | **IMPLEMENTED—UNVERIFIED** | |
| NFR-SEC-004 | User Secrets locally; host settings in production; `git ls-files` review | Secret review — _____ | **PARTIAL** | |
| NFR-PER-001 | Browse and Details routes | 500 Events / 2,000 Registrations timing — NOT EXECUTED | **PARTIAL** | |
| NFR-PER-002 | Filter → `CountAsync` → `OrderBy/ThenBy` → `Skip/Take` in SQL | Query review + logged SQL — _____ | **IMPLEMENTED—UNVERIFIED** | |
| NFR-USA-001–NFR-USA-004 | Role navigation, validation, confirmations, TempData feedback | Actor/browser matrix — _____ | **PARTIAL** | |
| NFR-ACC-001–NFR-ACC-003 | Labels, headings, keyboard, pagination state | Keyboard + markup check — _____ | **PARTIAL** | |
| NFR-REL-002, NFR-REL-003 | Validation guards, transactions, Event lock | Negative + concurrency tests — _____ | **PARTIAL** | |
| NFR-COM-001, NFR-COM-002 | Razor + project-owned responsive CSS | Two browsers (versions ___) and widths (___) — _____ | **PARTIAL** | |
| AC-011 | All NFR checks above | Combined results — NOT EXECUTED | **PARTIAL** | |
| AC-012 | Release artifact (CI) and approved host | CI artifact + SHA-256 — _____ ; live URL/migration/smoke — NOT EXECUTED (Lesson 10) | **PARTIAL** | |
| AC-013 | Root `README.md` | Fresh-clone walkthrough — _____ | **IMPLEMENTED—UNVERIFIED** | |

## Lesson 10 — Cloud Deployment, DevOps, and Midterm Delivery

Deployment paths executed: Manual ___ (yes/no) · Hybrid (Portal + GitHub Actions) ___ · Automated IaC: NOT EXECUTED · AI agent-assisted: NOT EXECUTED.
Live URL: https://______.azurewebsites.net · Deployed commit: ______ · CD run URL: ______ · Release ZIP SHA-256: ______ · Last migration in `__EFMigrationsHistory`: ______ · `dotnet test`: discovered ___ / passed ___ (expected 128).

| Requirement / Reference | Implementation / Artifact | Verification / Evidence | Status | Notes |
| --- | --- | --- | --- | --- |
| AC-012 | `cems-deploy-azure.yml` (CI → checksum → OIDC → ZIP deploy → smoke test); Azure Web App F1 + Azure SQL free | CD run ___ ; live checklist below ___ | **PARTIAL** → **VERIFIED** only after the deployed workflows are demonstrated | |
| UC-001, AC-001 (deployed) | Public catalog on HTTPS | Search, Category, 10/25/50, Details on live URL — _____ | **IMPLEMENTED—UNVERIFIED** | |
| UC-002–UC-004, AC-002, AC-004 (deployed) | Register/Login, Registration, My Registrations, cancel | Live register + refresh persistence — _____ | **IMPLEMENTED—UNVERIFIED** | |
| UC-005, UC-006, AC-003, AC-006 (deployed) | Organizer lifecycle; foreign roster 404; dual-role read | Live checks — _____ | **IMPLEMENTED—UNVERIFIED** | |
| UC-007, UC-008, AC-007 (deployed) | `ProductionBootstrap` (first Administrator); Admin Events/Users/Categories | `ProductionBootstrapTests` (6) — _____ ; live checks — _____ | **IMPLEMENTED—UNVERIFIED** | No endpoint, no password in settings; one-time, only while no Administrator exists. |
| AC-008, NFR-REL-001 (deployed) | Azure SQL persistence independent of the ZIP | Record survives redeploy/restart — _____ | **IMPLEMENTED—UNVERIFIED** | |
| AC-009 (deployed) | Production error handling, refusals | One controlled refusal on live URL — _____ | **IMPLEMENTED—UNVERIFIED** | No live fault injection. |
| AC-010 | CI test results for the deployed commit | CI TRX artifact — _____ | **IMPLEMENTED—UNVERIFIED** | |
| NFR-SEC-004 (deployed) | Secrets in App Service settings; runtime SQL user; OIDC without stored Azure secret | Settings review (names only) — _____ ; `cems_runtime` cannot CREATE TABLE — _____ | **IMPLEMENTED—UNVERIFIED** | |
| AC-013 | README deployment section, SOP | Reproduced by a classmate/fresh clone — _____ | **IMPLEMENTED—UNVERIFIED** | |

## Planned (later lessons)

Project 1 complete after the midterm demonstration. Delete the resource group only after grading.
