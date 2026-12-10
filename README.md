# Campus Events Management System (CEMS)

Course Project #1 — server-rendered ASP.NET Core MVC application.

## Prerequisites

- .NET 10.x SDK
- SQL Server Express **LocalDB** (Windows) — check with `sqllocaldb info MSSQLLocalDB`
  - macOS/Linux: use an instructor-approved SQL Server endpoint instead.

## First-time setup (from the solution folder)

Restore the local EF Core CLI tool (`dotnet-ef` 10.0.13):

```cmd
dotnet tool restore
```

Store the Development connection string in User Secrets (never in `appsettings.json`):

```cmd
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Server=(localdb)\MSSQLLocalDB;Database=CampusEventsDb;Trusted_Connection=True;MultipleActiveResultSets=true" --project src\CampusEvents
```

Configure the two Development classroom accounts (choose your own strong passwords: 8+ characters with upper, lower and a digit; never commit them):

```cmd
dotnet user-secrets set "SeedAccounts:Administrator:Email" "admin@campus.local" --project src\CampusEvents
dotnet user-secrets set "SeedAccounts:Administrator:Password" "<your-admin-password>" --project src\CampusEvents
dotnet user-secrets set "SeedAccounts:Organizer:Email" "organizer@campus.local" --project src\CampusEvents
dotnet user-secrets set "SeedAccounts:Organizer:Password" "<your-organizer-password>" --project src\CampusEvents
```

Apply the EF Core migrations to create the database schema:

```cmd
dotnet ef database update --project src\CampusEvents --startup-project src\CampusEvents -- --environment Development
```

In Development, the application seeds sample Categories, an organizer and five sample Events on startup, then creates the `Organizer` and `Administrator` roles and the two classroom accounts from User Secrets.

## Build, test and run

```cmd
dotnet build
dotnet test
dotnet run --project src/CampusEvents
```

The tests create their own temporary `CemsL02Test_<GUID>` databases on `(localdb)\MSSQLLocalDB`, apply the migrations and delete only those databases afterwards. To use another SQL Server for tests, set `CEMS_TEST_SQLSERVER` to a connection string that targets the `master` database.

If you want to use HTTPS run:

```cmd
dotnet dev-certs https --trust
```

once, from then on only this:

```cmd
dotnet run --project src/CampusEvents --launch-profile https
```

If dependency restore reports a vulnerability, inspect the package advisory. Update the affected direct dependency to a compatible patched version, then rebuild and retest.

```cmd
dotnet package update --vulnerable --project src/CampusEvents
```

Open the URL printed by the application and select Events.

## Current scope

- `/Events` lists Published upcoming Events from SQL Server in chronological order (start time, then Id), with title/location search, Category filter and pagination (10, 25 or 50 per page; default 10). Links keep the active criteria; an explicitly invalid `pageSize` returns HTTP 400 with an explanatory page.
- `/Events/Details/{id}` shows a Published Event with its Category, Organizer, schedule and configured capacity; missing or non-Published Events return a controlled HTTP 404 page.
- Relational model: `Event`, `Category`, `ApplicationUser` (organizer reference), with foreign keys, restricted deletes and check constraints (start before end, capacity > 0).
- Accounts (ASP.NET Core Identity): Register, Login, Logout (antiforgery-protected POST), AccessDenied, and the protected `/Participant` page. Roles: `Organizer`, `Administrator`; every signed-in user has Participant capabilities.
- Organizer workflow (role `Organizer`): `/Events/Manage` lists the signed-in Organizer's own Events; `/Events/Create` creates a Draft (owner and status assigned by the server); `/Events/Edit/{id}` edits owned Draft or Published Events (Cancelled cannot be edited). Lifecycle commands (POST): Publish (owned future Draft), Cancel (owned Published before start; the record is kept and its Details page shows "Cancelled"), and Delete Draft with a confirmation page.
- Participant registration (any signed-in user): Register from an Event's Details page, view `/Registrations/Mine`, and cancel before the Event starts. Details shows current registrations and remaining capacity. Capacity is enforced with a SQL Server transaction that locks the Event row, so two users cannot take the last place; a unique `(UserId, EventId)` index blocks duplicates.
- Organizer Registration oversight: `/Events/Registrations/{id}` lists participants, count and remaining capacity for owned Events (an Organizer who is also Administrator may view any Event).
- Administration (role `Administrator`): `/Admin/Events` pages through all Events (10/25/50) and cancels eligible Published Events; `/AdminUsers` grants/removes the Organizer role; `/AdminCategories` creates, renames and deletes unused Categories (names unique ignoring case).
- xUnit tests run against isolated, migration-created SQL Server databases with a fixed test clock, including HTTP-level tests through `WebApplicationFactory`.
