# Campus Events Management System (CEMS)

Course Project #1. CEMS is a server-rendered ASP.NET Core MVC/Razor application with ASP.NET Core Identity, EF Core, SQL Server, project-owned CSS, and an xUnit test project.

**Deployed URL:** <https://cems-emalave-6j5q.azurewebsites.net>

Hosting: Azure for Students. Windows App Service **Free F1** (Spain Central) and Azure SQL Database **free offer** with auto-pause (France Central). The two regions differ because the subscription's allowed regions offered the free database and the free web plan in different places. The first request after idle time can take several seconds while the free host and database wake up.

## Repository layout

- `CampusEvents.slnx`: solution file
- `src/CampusEvents/`: MVC application (controllers, services, views, EF Core migrations)
- `tests/CampusEvents.Tests/`: relational and authenticated HTTP tests
- `.github/workflows/`: CI (`cems-ci.yml`) and CD (`cems-deploy-azure.yml`) workflows
- `RTM.md`: requirements traceability matrix with the evidence actually observed
- `docs/`: [Azure deployment](docs/Azure-Deployment.md), [Production readiness](docs/Production-Readiness.md), [Deployment SOP](docs/Operations-SOP.md), [Recovery and incident response](docs/Recovery-and-Incident-Response.md)

## Prerequisites

- .NET 10 SDK (`dotnet --version`; the projects target `net10.0`, EF Core 10.0.13)
- A SQL Server instance you may create databases on. Windows can use LocalDB. macOS and Linux need a reachable SQL Server (for example a container).
- `dotnet tool restore` installs `dotnet-ef` 10.0.13 from `dotnet-tools.json`.

## Clone, restore, build, test

```bash
git clone <repository url>
cd <repository folder>
dotnet restore
dotnet build
dotnet test
```

SQL Server-backed tests create and drop their own GUID-named databases. On Windows they use `(localdb)\MSSQLLocalDB`. Elsewhere set `CEMS_TEST_SQLSERVER` to a connection string whose `Database` is `master`, for example:

```bash
export CEMS_TEST_SQLSERVER='Server=localhost,1433;Database=master;User Id=sa;Password=<password>;TrustServerCertificate=True'
dotnet test
```

On Windows with SQL Server Express instead of LocalDB, set it the same way, for example `Server=localhost\SQLEXPRESS;Database=master;Integrated Security=True;TrustServerCertificate=True`.

Without it those tests are reported as **skipped**, not passed. CI always runs them against a SQL Server container.

## Run in Development

Keep all secrets in User Secrets. Never commit them.

```bash
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "<your SQL Server connection string>" --project src/CampusEvents
dotnet user-secrets set "SeedAccounts:Administrator:Email" "admin@campus.local" --project src/CampusEvents
dotnet user-secrets set "SeedAccounts:Administrator:Password" "<strong password>" --project src/CampusEvents
dotnet user-secrets set "SeedAccounts:Organizer:Email" "organizer@campus.local" --project src/CampusEvents
dotnet user-secrets set "SeedAccounts:Organizer:Password" "<strong password>" --project src/CampusEvents

dotnet tool restore
dotnet ef database update --project src/CampusEvents --startup-project src/CampusEvents -- --environment Development
dotnet run --project src/CampusEvents --launch-profile https
```

In Development the app seeds sample Categories, five Events, and the two classroom accounts (Organizer id `seed-organizer-001`, Administrator id `seed-administrator-001`). Anyone who registers is a Participant. Organizer and Administrator are Identity roles.

If you want HTTPS locally, run `dotnet dev-certs https --trust` once.

## Production configuration

Set these as protected host settings, not in source control:

| Setting | Purpose |
| --- | --- |
| `ASPNETCORE_ENVIRONMENT=Production` | Generic error page, HSTS, no seed accounts |
| `ConnectionStrings__DefaultConnection` | SQL Server connection (runtime principal) |
| `Application__TimeZoneId` | Campus time zone used for Event start/eligibility (for example `America/Puerto_Rico`) |
| `DataProtection__KeysPath` (optional) | Persistent folder for the cookie key ring |
| `Bootstrap__AdministratorEmail` / `Bootstrap__AdministratorPassword` | Temporary: create the first Administrator, then delete both |

Schema changes use reviewed EF Core migrations. See the [Deployment SOP](docs/Operations-SOP.md).

## Features by use case

| Use case | Where |
| --- | --- |
| UC-001 Browse, search, filter, page, details | `/Events`, `/Events/Details/{id}` |
| UC-002 Register, log in, protected pages, log out | `/Account/*`, `/Participant` |
| UC-003 Register for an Event | Details page > Register |
| UC-004 My Registrations, cancel | `/Registrations/Mine` |
| UC-005 Organizer Event management | `/Events/Manage` (create, edit, publish, cancel, delete Draft) |
| UC-006 Organizer registration roster | `/Events/Registrations/{id}` |
| UC-007 Administrator roles and Categories | `/Admin`, `/AdminUsers`, `/AdminCategories` |
| UC-008 Administrator Event oversight and cancel | `/Admin/Events` |

## Quality and security notes

- Server-side authorization on every protected action; anti-forgery tokens on every POST.
- Event-row locking (`UPDLOCK, HOLDLOCK`) coordinates registration, cancellation, edit, publish, and delete. A unique `(UserId, EventId)` index backs the duplicate check.
- Account forms are rate limited (HTTP 429). Unexpected errors show a generic page with a reference id.
- HTTP logging records only method, path, status, and duration.

## Continuous integration

`.github/workflows/cems-ci.yml` restores, builds in Release, runs the full test suite against a SQL Server container, publishes, and uploads a Release ZIP with its SHA-256 in the run summary.

## Continuous deployment

`.github/workflows/cems-deploy-azure.yml` runs on every push to `main` and from the Actions tab. It calls the CI workflow, then (only if CI passed and `AZURE_WEBAPP_NAME` is configured) downloads that run's Release ZIP, checks its SHA-256, signs in to Azure with OpenID Connect, deploys to App Service, and requests `/Events` on the live URL. It never runs database migrations. Setup steps are in [docs/Azure-Deployment.md](docs/Azure-Deployment.md).

