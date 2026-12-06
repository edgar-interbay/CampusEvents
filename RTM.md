# SRS Requirement Traceability Matrix (RTM)

Statuses: `VERIFIED`, `IMPLEMENTED—UNVERIFIED`, `PARTIAL`, `DEFERRED`, `SUPERSEDED`.
Evidence below is only what was actually observed. SQL Server-backed tests are skipped on machines without a SQL Server endpoint (`CEMS_TEST_SQLSERVER`).

**Verification baseline (2026-12-06).** All 60 tests passed with 0 skipped in two independent environments:

- Locally on Windows against SQL Server 2022 Express.
- In GitHub Actions against a SQL Server container: [run 47709882672](https://github.com/edgar-interbay/CampusEvents/actions/runs/47709882672), commit `bb22033`.

A row is `VERIFIED` only when a named test in that run asserts the behavior, or when the behavior was observed on the deployed host (marked "live"). Rows that rely only on manual review stay `IMPLEMENTED—UNVERIFIED`.

Earlier lesson rows that later lessons replaced are marked `SUPERSEDED`, with a pointer to the row that covers them now.

## Lesson 01

| Requirement / Reference | Implementation / Artifact | Verification / Evidence | Status | Notes |
| --- | --- | --- | --- | --- |
| SRS §3.1‑3.2 | `Program.cs`, MVC project, `wwwroot/css/site.css`, `tests/CampusEvents.Tests`, Git repository | `dotnet build` (Release) and the full test suite pass in CI run 47709882672 | VERIFIED | MVC/Razor, EF Core, SQL Server, Identity |
| SRS §9.2 | `GET /Events` → `EventsController` → Razor → HTML | Live: `GET /Events` on the deployed URL returned 200 with the catalog | VERIFIED | Also the CD smoke test step |

## Lesson 02

| Requirement / Reference | Implementation / Artifact | Verification / Evidence | Status | Notes |
| --- | --- | --- | --- | --- |
| UC-001 | `EventsController.Index`, `Details`; Events Razor Views | Lesson 02–03 tests below; live: catalog, page 2, search, Category filter and Details all returned 200 on the deployed URL | VERIFIED | Search, filter and paging completed in Lesson 03; availability in Lesson 07 |
| FR-SRH-001 / BR-EVT-005 | `EventsController.Index`; `Views/Events/Index.cshtml` | `Index_ReturnsPublishedUpcomingEventsInChronologicalOrder` passed | VERIFIED | Published/upcoming predicate evaluated in SQL; live catalog shows 12 of 14 Events (2 Drafts hidden) |
| FR-SRH-002 | `EventsController.Index` | Same test (ordering + ID tie-breaker) passed | VERIFIED | |
| FR-SRH-003 | `EventsController.Details`; `Views/Events/Details.cshtml` | `Details_PublishedEvent_ReturnsEventWithCategoryAndOrganizer`, `Details_DraftOrMissing_ReturnsEventNotFoundWith404` passed; live: Draft #8 returns 404 anonymously | VERIFIED | |
| FR-SRH-004 | `Views/Events/Details.cshtml` | See Lesson 07 FR-SRH-004 row | SUPERSEDED | Availability completed in Lesson 07 |
| FR-SRH-008 | Published-only `Details` query | See Lesson 06/08 FR-SRH-008 rows | SUPERSEDED | Cancelled direct-link visibility completed in Lesson 06 |
| BR-EVT-001 / 003 / 004 | `ApplicationDbContext`; `InitialCemsCatalog` migration | `SaveChanges_ZeroCapacityEvent_IsRejectedBySqlServer` passed | VERIFIED | Check constraints + FK enforced by SQL Server |
| BR-CAT-001 | — | See Lesson 08 UC-007 / BR-CAT-001 row | SUPERSEDED | Case-insensitive uniqueness completed in Lesson 08 |
| BR-CAT-002 | `DeleteBehavior.Restrict` | `CategoryDelete_ReferencedRefusedAndUnusedSucceeds` passed | VERIFIED | FK restrict plus controller pre-check (Lesson 08) |
| NFR-SEC-004–005 | User Secrets, generic 404/500 views | Secret scan of all tracked files and full history before publishing (no credentials found); `UnexpectedFault_ReturnsGeneric500_WithoutLeakingDetails_AndLogsAreMetadataOnly` passed | VERIFIED | Production secrets live only in App Service settings |
| NFR-ACC-002–003 / NFR-COM-002 | Semantic HTML, labels, landmarks, responsive CSS | Manual review only | IMPLEMENTED—UNVERIFIED | No automated accessibility audit was run |
| NFR-PER-001–002 | Composed public query | See Lesson 03 NFR-PER row | SUPERSEDED | Bounded in Lesson 03 |
| AC-001 / AC-005 / AC-008–011 / AC-013 | Models, migrations, tests, README | Clean clone builds and tests in CI run 47709882672 (60 passed, 0 skipped) | VERIFIED | |

## Lesson 03

| Requirement / Reference | Implementation / Artifact | Verification / Evidence | Status | Notes |
| --- | --- | --- | --- | --- |
| UC-001; FR-SRH-005/006 (search, Category filter) | `EventsController.Index`, `EventSearchViewModel`, `Views/Events/Index.cshtml` | `Index_SearchAndCategory_IntersectWithinPublicEvents` passed; live: `?search=jazz` → 1 of 1, `?categoryId=5` (Sports) → 2 of 2 | VERIFIED | Eligibility applied before optional predicates |
| FR-SRH-007 / SRS §11 (pagination) | `Skip/Take` after `CountAsync`, page normalization | `Index_PermittedPageSizes_ReturnBoundedPage`, `Index_PageNumbersNormalizeAgainstFilteredTotal`, `Index_ZeroMatches_ReturnsEmptyModelWithPageOne` passed; live: page 1 shows 1–10, page 2 shows 11–12 of 12 | VERIFIED | Sizes 10/25/50, default 10 |
| Invalid page size → HTTP 400 | `BadRequest.cshtml`, `ErrorPageViewModel` | `Index_InvalidPageSize_Returns400WithErrorView` (4 cases) passed | VERIFIED | |
| NFR-PER-001–002 | Count + bounded page in SQL | Paging tests confirm a bounded page; no load or latency measurement was run | PARTIAL | Response-time targets not measured |
| NFR-ACC-002–003 / NFR-COM-002 | Labels, nav landmark, responsive CSS | Manual review only | IMPLEMENTED—UNVERIFIED | No automated accessibility audit was run |

## Lesson 04

| Requirement / Reference | Implementation / Artifact | Verification / Evidence | Status | Notes |
| --- | --- | --- | --- | --- |
| UC-002 (register, login, logout) | `AccountController`, Register/Login view models and views | `DuplicateRegistration_IsRejectedWithoutCreatingSecondAccount`, `UnknownEmail_AndWrongPassword_ShowSameGenericLoginError`, `Logout_RejectsMissingToken_ThenEndsSignedInSession` passed; live: 4 accounts registered and signed in through the forms | VERIFIED | ASP.NET Core Identity; 8+ chars with digit/upper/lower |
| Protected access | `[Authorize]` on `ParticipantController`; cookie login path | `Anonymous_ParticipantRequest_RedirectsToLoginWithLocalReturnUrl`, `AuthenticatedParticipant_WithIdentityCookie_CanAccessParticipantPage` passed; live: anonymous `GET /Admin` → 302 to `/Account/Login?ReturnUrl=%2FAdmin` | VERIFIED | |
| Roles (Organizer, Administrator) | `RoleNames`, `IdentitySeedData`, `ProductionBootstrap` | `OrganizerRole_AllowsTestOnlyProtectedEndpoint`, `AuthenticatedParticipant_RoleProtectedProbe_IsDenied` passed | VERIFIED | Dev seed from user secrets; hosted roles from `ProductionBootstrap` |
| NFR-SEC (open redirect, CSRF) | `Url.IsLocalUrl`, `[ValidateAntiForgeryToken]` | `ExternalReturnUrl_FallsBackToLocalEventsPage`, `Logout_RejectsMissingToken_ThenEndsSignedInSession`, `AdminCancel_MissingAntiforgeryTokenIsRejected` passed | VERIFIED | |
| Migration `AddIdentityAuthentication` | `src/CampusEvents/Migrations` | Applied to local SQL Express and to Azure SQL `cemsdb` (all migrations, 11 tables); every SQL test creates its database from migrations | VERIFIED | Keeps `AspNetUsers.Id` |

## Lesson 05

| Requirement / Reference | Implementation / Artifact | Verification / Evidence | Status | Notes |
| --- | --- | --- | --- | --- |
| UC-005 / FR-EVT-005 (owned Event list) | `EventsController.Manage`, `Views/Events/Manage.cshtml` | `Participant_CannotOpenOrganizerManagePage` passed; live: each demo Organizer's Manage page lists only its own Events | VERIFIED | Query scoped by `OrganizerId` |
| UC-005 (create Draft) | `Create` GET/POST, `EventInputModel` | `Organizer_Create_PersistsDraftOwnedByCurrentOrganizer` (over-posting ignored) passed; live: 14 Events created as Draft through the form | VERIFIED | Owner, status, CreatedAt are server-assigned |
| BR-EVT-001/003/004 (validation) | `EventInputModel`, `ValidateCategoryAsync`, DB constraints | `Organizer_Create_RejectsEndBeforeStart_WithoutPersisting` passed | VERIFIED | |
| UC-005 (edit Draft, ownership) | `Edit` GET/POST re-query by id + owner + Draft | `Organizer_Edit_OtherOrganizersDraft_Returns404` passed | VERIFIED | 404, not 403, to avoid disclosure |
| NFR-SEC (CSRF, role boundary) | `[Authorize(Roles)]`, `[ValidateAntiForgeryToken]` | Same tests passed | VERIFIED | |

## Lesson 06

| Requirement / Reference | Implementation / Artifact | Verification / Evidence | Status | Notes |
| --- | --- | --- | --- | --- |
| UC-005 (publish Draft) | `EventsController.Publish` (owner + Draft + future start) | `Publish_FutureOwnedDraft_BecomesPublished_AndPastDraftIsRefused` passed; live: 12 Drafts published through the Manage form | VERIFIED | POST + antiforgery |
| UC-005 (cancel Published) | `EventsController.Cancel` | `Cancel_PublishedFutureEvent_KeepsRecord_AndDetailsShowsCancelled`, `Cancel_AlreadyStartedEvent_IsRefusedWithoutChange` passed | VERIFIED | Record retained |
| FR-SRH-008 (Cancelled direct link) | `Details` allows Published or Cancelled; cancelled notice | `Cancel_PublishedFutureEvent_KeepsRecord_AndDetailsShowsCancelled` passed | VERIFIED | Catalog still excludes Cancelled |
| UC-005 (delete Draft) | `Delete` GET confirmation, `DeleteConfirmed` POST; GET to `DeleteConfirmed` answers 405 with `Allow: POST` | `DeleteConfirmed_RemovesDraft_ButPreservesPublished_AndGetIs405` passed (Windows and CI); live: `GET /Events/DeleteConfirmed/8` returned 405 | VERIFIED | Zero-registration guard added in Lesson 07 |
| UC-005 (edit Draft/Published) | `Edit` accepts Draft or Published, refuses Cancelled | Ownership covered by `Organizer_Edit_OtherOrganizersDraft_Returns404`; editing a Published Event and refusing a Cancelled one are manual only | IMPLEMENTED—UNVERIFIED | No test edits a Published or Cancelled Event |

## Lesson 07

| Requirement / Reference | Implementation / Artifact | Verification / Evidence | Status | Notes |
| --- | --- | --- | --- | --- |
| UC-003 (register as Participant) | `RegistrationsController.Register`, `RegistrationService.TryRegisterAsync`, Details Register form | `TryRegister_Eligible_Succeeds_ThenDuplicateIsRejectedWithoutNewRow`, `TryRegister_IneligibleEvent_IsUnavailable` (3 cases) passed; live: 4 registrations made through the Details form | VERIFIED | Transactional, `UPDLOCK, HOLDLOCK` on Event row |
| BR duplicate registration | Service duplicate check + unique index `(UserId, EventId)` | `TryRegister_Eligible_Succeeds_ThenDuplicateIsRejectedWithoutNewRow`, `Database_UniqueIndex_RejectsDuplicateUserEventPair` passed | VERIFIED | Defense in depth |
| Capacity / NFR-REL (last seat) | Event-row lock inside transaction | `TryRegister_FullEvent_IsRejected`, `TryRegister_TwoCompetitorsForLastSeat_ExactlyOneSucceeds` passed | VERIFIED | Live Event "Last Seat Robotics Demo" (capacity 1) is prepared for the bonus scenario |
| FR-SRH-004 (availability) | `EventDetailsViewModel`, Details view | `Details_PublishedEvent_ReturnsEventWithCategoryAndOrganizer` passed (asserts `CurrentRegistrationCount` and `RemainingCapacity`) | VERIFIED | Count derived from Registration rows |
| UC-004 (list/cancel own registration) | `Mine`, `Cancel` (owner + before start) | No automated test; to be shown on the deployed URL in the demo video | IMPLEMENTED—UNVERIFIED | Foreign ID → 404 |
| UC-005/006 dependent rules | `DeleteConfirmed` refuses with registrations; `Edit` capacity floor | No automated test for either rule | IMPLEMENTED—UNVERIFIED | Same lock discipline |
| Migration `AddParticipantRegistrations` | `src/CampusEvents/Migrations` | Applied locally and to Azure SQL; used by every SQL-backed registration test | VERIFIED | |

## Lesson 08

| Requirement / Reference | Implementation / Artifact | Verification / Evidence | Status | Notes |
| --- | --- | --- | --- | --- |
| UC-006 (Organizer views registrations) | `EventsController.Registrations`, `Registrations.cshtml` | `OrganizerOversight_OwnerForeignAndDualRoleScopesAreEnforced` passed | VERIFIED | Foreign ID → 404; dual-role exception |
| UC-008 (Administrator Event list, cancel) | `AdminController.Events/CancelEvent` | `AdminCancel_FuturePublishedOtherOwnersEvent_RetainsOrganizerId`, `AdminCancel_RejectsInvalidStateAndTime` (3 cases), `AdminCancel_MissingAntiforgeryTokenIsRejected`, `AdminEvents_InvalidPageSize_Returns400_AndLastPageClamps`, `AdminRoutes_RequireAdministrator` (4 routes) passed; live: list shows 14 Events across 2 pages | VERIFIED | Paged 10/25/50, owner retained |
| UC-007 (Organizer membership) | `AdminUsersController` | `OrganizerRole_GrantAndRemoveChangeMembershipOnly` passed (fixed: the test now creates the Organizer role, as hosted startup does); live: Organizer granted to 2 accounts | VERIFIED | Only Organizer role changes |
| UC-007 / BR-CAT-001 (Category CRUD, case-insensitive unique) | `AdminCategoriesController`, collation + unique index migration `EnforceCategoryNameUniqueness` | `Categories_CaseVariantNamesConflict`, `CategoryDatabase_UniqueIndexRejectsCaseVariants` passed; live: 6 Categories created | VERIFIED | Closes Lesson 02 DEFERRED row |
| BR-CAT-002 (protect referenced Category) | `DeleteConfirmed` pre-check + FK restrict | `CategoryDelete_ReferencedRefusedAndUnusedSucceeds` passed | VERIFIED | |
| FR-SRH-008 | Details allows Cancelled (Lesson 06) | `Cancel_PublishedFutureEvent_KeepsRecord_AndDetailsShowsCancelled` passed | VERIFIED | Closes Lesson 02 DEFERRED row |

## Lesson 09

| Requirement / Reference | Implementation / Artifact | Verification / Evidence | Status | Notes |
| --- | --- | --- | --- | --- |
| NFR-SEC-005 (safe unexpected errors) | `UseExceptionHandler`, `HomeController.Error` (500), generic `Error.cshtml` | `UnexpectedFault_ReturnsGeneric500_WithoutLeakingDetails_AndLogsAreMetadataOnly` passed | VERIFIED | Bonus scenario "Safe Unexpected-Error Response" |
| Abuse prevention | `account-post` rate limiter on Login/Register POST | `AccountPost_ExceedingBudget_Returns429_AndRejectedCreateDoesNotPersist` passed | VERIFIED | Lockout decision pending (see Production-Readiness) |
| HTTP logging (OPS-HTTP-LOG) | `AddHttpLogging` metadata fields only | Same fault test asserts the captured log holds metadata only | VERIFIED | Sink/retention decision pending |
| NFR-REL-001–003 (concurrency) | `EventWriteLock`; Publish, Cancel, Admin cancel, Register, Participant cancel, Edit, Delete share one lock protocol | `TryRegister_TwoCompetitorsForLastSeat_ExactlyOneSucceeds` and lifecycle tests passed | VERIFIED | Concurrency is tested for registration; the other operations share the lock but have no race test |
| Time policy | `ConfiguredTimeZoneTimeProvider` (`Application:TimeZoneId`) | `ConfiguredTimeZoneTimeProviderTests` (3 tests) passed; deployed host runs with `Application__TimeZoneId=America/Puerto_Rico` | PARTIAL | Zone set for the course demo; formal approval by a policy owner is still pending |
| Security events | `OrganizerGrant`, `OrganizerRemoval`, `AdminEventCancel` log entries | Manual review only | IMPLEMENTED—UNVERIFIED | No test asserts these log entries |
| Cookie hardening | `HttpOnly`, `SameSite=Lax`, `Secure` outside Development | Live: sign-in on the deployed host set `.AspNetCore.Identity.Application` with `secure; samesite=lax; httponly`; HSTS header present; plain HTTP → 301 to HTTPS | VERIFIED | |
| AC-010 / AC-013 (tests, setup docs) | `.github/workflows/cems-ci.yml`, README, `docs/*` | CI [run 47709882672](https://github.com/edgar-interbay/CampusEvents/actions/runs/47709882672): 60 passed, 0 failed, 0 skipped; Release ZIP SHA-256 recorded below | VERIFIED | |

## Lesson 10

| Requirement / Reference | Implementation / Artifact | Verification / Evidence | Status | Notes |
| --- | --- | --- | --- | --- |
| CD (deploy tested artifact) | `.github/workflows/cems-deploy-azure.yml` (needs CI, checksum check, OIDC login, ZIP deploy, live `/Events` smoke test) | [Run 47709882672](https://github.com/edgar-interbay/CampusEvents/actions/runs/47709882672): CI succeeded, then "Deploy tested Release ZIP" succeeded (checksum verified, OIDC login, ZIP deploy, live `/Events` check) | VERIFIED | OIDC user-assigned identity with Website Contributor on the Web App only; no stored Azure password |
| Schema deployment | Reviewed EF Core migrations applied by the SQL admin principal from the operator workstation; runtime user `cems_runtime` has `db_datareader`/`db_datawriter` only | Azure SQL `cemsdb`: all migrations applied, 11 user tables; the app connects as `cems_runtime` | VERIFIED | Never run by the web app or the pipeline |
| Hosted Administrator bootstrap | `Data/ProductionBootstrap.cs` (roles always; first Administrator from temporary `Bootstrap:*` settings) | Live: first start created both roles and the Administrator; sign-in reached `/Admin`; both `Bootstrap__*` settings then deleted from App Service | VERIFIED | No HTTP endpoint |
| AC-012 (deployed environment, end-to-end demo) | Windows App Service **Free F1** (Spain Central) + Azure SQL **free offer**, auto-pause (France Central), `docs/Azure-Deployment.md` | Live URL <https://cems-emalave-6j5q.azurewebsites.net>; deployed commit `bb22033`; demo data prepared through the live forms | VERIFIED | The two regions differ because of subscription region and quota limits (see README) |
| UC-001 – UC-008 on deployed URL | All controllers above | Live checks completed: catalog, search, filter, paging, Details, Draft 404, login redirect, account registration and sign-in, Category create, Organizer grant, Event create and publish, Participant registration, Admin list paging, 405 on GET `DeleteConfirmed`. Full use-case walkthrough is recorded in the demo video | PARTIAL | Becomes VERIFIED once the demo video records all eight use cases on this URL |

## Recorded evidence

| Evidence | Value |
| --- | --- |
| First green CI run | [run 47697345215](https://github.com/edgar-interbay/CampusEvents/actions/runs/47697345215), commit `4c4d19d`; deploy job skipped because `AZURE_WEBAPP_NAME` was not yet set |
| CI + CD run that deployed | [run 47709882672](https://github.com/edgar-interbay/CampusEvents/actions/runs/47709882672), commit `bb22033a241badf78a155f93f45867e163250cf1`; 60 passed, 0 failed, 0 skipped |
| Release ZIP SHA-256 | `ba6bb19b37eb46ba03d8ccec037275ff64cb8f2ac709bea89cad281618633691` (verified by the deploy job before upload) |
| Live URL | <https://cems-emalave-6j5q.azurewebsites.net> |
| Local SQL-backed test run (Windows) | 60 passed, 0 failed, 0 skipped against SQL Server 2022 Express (`localhost\SQLEXPRESS`, via `CEMS_TEST_SQLSERVER`). Two defects found and fixed in that run: GET `DeleteConfirmed` returned 404 instead of 405; the Organizer grant test did not create the Organizer role |
