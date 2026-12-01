# SRS Requirement Traceability Matrix (RTM)

Statuses: `VERIFIED`, `IMPLEMENTED—UNVERIFIED`, `PARTIAL`, `DEFERRED`.
Evidence below is only what was actually observed; SQL Server-backed tests are skipped on machines without a SQL Server endpoint (`CEMS_TEST_SQLSERVER`) and must be run in CI.

## Lesson 01

| Requirement / Reference | Implementation / Artifact | Verification / Evidence | Status | Notes |
| --- | --- | --- | --- | --- |
| SRS §3.1‑3.2 | `Program.cs`, MVC project, `wwwroot/css/site.css`, `tests/CampusEvents.Tests`, Git repository | `dotnet build` succeeded | **PARTIAL** | MVC architecture contributes to the broader design constraints |
| SRS §9.2 | `GET /Events` → `EventsController` → Razor → HTML | Superseded by Lesson 02 catalog | **IMPLEMENTED—UNVERIFIED** | Manual HTTP response observation pending |

## Lesson 02

| Requirement / Reference | Implementation / Artifact | Verification / Evidence | Status | Notes |
| --- | --- | --- | --- | --- |
| UC-001 | `EventsController.Index`, `Details`; Events Razor Views | Catalog and Details browser scenarios | PARTIAL | Search, Category filtering, pagination, availability remain |
| FR-SRH-001 / BR-EVT-005 | `EventsController.Index`; `Views/Events/Index.cshtml` | `Index_ReturnsPublishedUpcomingEventsInChronologicalOrder` (SQL Server) | IMPLEMENTED—UNVERIFIED | Published/upcoming predicate evaluated in SQL |
| FR-SRH-002 | `EventsController.Index` | Same test (ordering + ID tie-breaker) | IMPLEMENTED—UNVERIFIED | |
| FR-SRH-003 | `EventsController.Details`; `Views/Events/Details.cshtml` | `Details_PublishedEvent_...`, `Details_DraftOrMissing_...404` | IMPLEMENTED—UNVERIFIED | |
| FR-SRH-004 | `Views/Events/Details.cshtml` | Displays fields and configured capacity | PARTIAL | Availability requires registration count |
| FR-SRH-008 | Published-only `Details` query | — | DEFERRED | Cancelled direct-link visibility |
| BR-EVT-001 / 003 / 004 | `ApplicationDbContext`; `InitialCemsCatalog` migration | `SaveChanges_ZeroCapacityEvent_IsRejectedBySqlServer`; migration reviewed | IMPLEMENTED—UNVERIFIED | Check constraints + FK |
| BR-CAT-001 | — | — | DEFERRED | Case-insensitive Category uniqueness |
| BR-CAT-002 | `DeleteBehavior.Restrict` | Migration FK inspection | IMPLEMENTED—UNVERIFIED | |
| NFR-SEC-004–005 / NFR-ACC-002–003 / NFR-COM-002 | User Secrets, 404 view, semantic HTML, responsive CSS | Manual checks pending | PARTIAL | |
| NFR-PER-001–002 | Composed public query | Generated SQL | PARTIAL | Result set unbounded until Lesson 03 |
| AC-001 / AC-005 / AC-008–011 / AC-013 | Models, migrations, tests, README | `dotnet build` ok; tests skipped without SQL Server | PARTIAL | |
