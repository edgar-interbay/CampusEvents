# Campus Events Management System (CEMS)

Course Project #1 — server-rendered ASP.NET Core MVC application.

## Prerequisites

- .NET 10.x SDK

## Run from the solution folder

```cmd
dotnet build
dotnet test
dotnet run --project src/CampusEvents
```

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

The application serves Home, Privacy, and Events pages through MVC, with shared navigation, project-owned CSS, and a controller-provided event title. It also includes an xUnit test project.

## Database (Lesson 02)

CEMS uses SQL Server through EF Core. Provide the Development connection with User Secrets (never commit it):

```cmd
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "<your SQL Server connection string>" --project src/CampusEvents
dotnet tool restore
dotnet ef database update --project src/CampusEvents --startup-project src/CampusEvents -- --environment Development
```

In Development the app seeds sample Categories, an Organizer, and five Events on startup.

SQL Server-backed tests create and drop their own GUID-named databases. On Windows they use `(localdb)\MSSQLLocalDB`. Elsewhere set `CEMS_TEST_SQLSERVER` to a `Database=master` connection string; otherwise those tests are reported as skipped.

## Accounts and roles (Lesson 04)

Authentication uses ASP.NET Core Identity. In Development the app seeds two classroom accounts from User Secrets (never commit these):

```cmd
dotnet user-secrets set "SeedAccounts:Administrator:Email" "admin@campus.local" --project src/CampusEvents
dotnet user-secrets set "SeedAccounts:Administrator:Password" "<strong password>" --project src/CampusEvents
dotnet user-secrets set "SeedAccounts:Organizer:Email" "organizer@campus.local" --project src/CampusEvents
dotnet user-secrets set "SeedAccounts:Organizer:Password" "<strong password>" --project src/CampusEvents
```

Anyone who registers is a Participant. Organizer and Administrator are Identity roles.
