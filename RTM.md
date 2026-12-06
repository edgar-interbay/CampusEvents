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

## Lesson 03

| Requirement / Reference | Implementation / Artifact | Verification / Evidence | Status | Notes |
| --- | --- | --- | --- | --- |
| UC-001; FR-SRH-005/006 (search, Category filter) | `EventsController.Index`, `EventSearchViewModel`, `Views/Events/Index.cshtml` | `Index_SearchAndCategory_IntersectWithinPublicEvents` (SQL Server) | IMPLEMENTED—UNVERIFIED | Eligibility applied before optional predicates |
| FR-SRH-007 / SRS §11 (pagination) | `Skip/Take` after `CountAsync`, page normalization | `Index_PermittedPageSizes_*`, `Index_PageNumbersNormalizeAgainstFilteredTotal`, `Index_ZeroMatches_*` | IMPLEMENTED—UNVERIFIED | Sizes 10/25/50, default 10 |
| Invalid page size → HTTP 400 | `BadRequest.cshtml`, `ErrorPageViewModel` | `Index_InvalidPageSize_Returns400WithErrorView` | IMPLEMENTED—UNVERIFIED | |
| NFR-PER-001–002 | Count + bounded page in SQL | Generated SQL | PARTIAL | |
| NFR-ACC-002–003 / NFR-COM-002 | Labels, nav landmark, responsive CSS | Manual checks pending | PARTIAL | |

## Lesson 04

| Requirement / Reference | Implementation / Artifact | Verification / Evidence | Status | Notes |
| --- | --- | --- | --- | --- |
| UC-002 (register, login, logout) | `AccountController`, Register/Login view models and views | `DuplicateRegistration_*`, `UnknownEmail_AndWrongPassword_*`, `Logout_RejectsMissingToken_*` (HTTP, SQL Server) | IMPLEMENTED—UNVERIFIED | ASP.NET Core Identity; 8+ chars with digit/upper/lower |
| Protected access | `[Authorize]` on `ParticipantController`; cookie login path | `Anonymous_ParticipantRequest_RedirectsToLoginWithLocalReturnUrl`, `AuthenticatedParticipant_*` | IMPLEMENTED—UNVERIFIED | |
| Roles (Organizer, Administrator) | `RoleNames`, `IdentitySeedData` | `OrganizerRole_AllowsTestOnlyProtectedEndpoint`, `AuthenticatedParticipant_RoleProtectedProbe_IsDenied` | IMPLEMENTED—UNVERIFIED | Dev seed from user secrets |
| NFR-SEC (open redirect, CSRF) | `Url.IsLocalUrl`, `[ValidateAntiForgeryToken]` | `ExternalReturnUrl_FallsBackToLocalEventsPage` | IMPLEMENTED—UNVERIFIED | |
| Migration `AddIdentityAuthentication` | `src/CampusEvents/Migrations` | Reviewed Up/Down; keeps `AspNetUsers.Id` | IMPLEMENTED—UNVERIFIED | Not applied to a database locally |

## Lesson 05

| Requirement / Reference | Implementation / Artifact | Verification / Evidence | Status | Notes |
| --- | --- | --- | --- | --- |
| UC-005 / FR-EVT-005 (owned Event list) | `EventsController.Manage`, `Views/Events/Manage.cshtml` | `Participant_CannotOpenOrganizerManagePage` | IMPLEMENTED—UNVERIFIED | Query scoped by `OrganizerId` |
| UC-005 (create Draft) | `Create` GET/POST, `EventInputModel` | `Organizer_Create_PersistsDraftOwnedByCurrentOrganizer` (over-posting ignored) | IMPLEMENTED—UNVERIFIED | Owner, status, CreatedAt are server-assigned |
| BR-EVT-001/003/004 (validation) | `EventInputModel`, `ValidateCategoryAsync`, DB constraints | `Organizer_Create_RejectsEndBeforeStart_WithoutPersisting` | IMPLEMENTED—UNVERIFIED | |
| UC-005 (edit Draft, ownership) | `Edit` GET/POST re-query by id + owner + Draft | `Organizer_Edit_OtherOrganizersDraft_Returns404` | IMPLEMENTED—UNVERIFIED | 404, not 403, to avoid disclosure |
| NFR-SEC (CSRF, role boundary) | `[Authorize(Roles)]`, `[ValidateAntiForgeryToken]` | Same tests | IMPLEMENTED—UNVERIFIED | |

## Lesson 06

| Requirement / Reference | Implementation / Artifact | Verification / Evidence | Status | Notes |
| --- | --- | --- | --- | --- |
| UC-005 (publish Draft) | `EventsController.Publish` (owner + Draft + future start) | `Publish_FutureOwnedDraft_BecomesPublished_AndPastDraftIsRefused` | IMPLEMENTED—UNVERIFIED | POST + antiforgery |
| UC-005 (cancel Published) | `EventsController.Cancel` | `Cancel_PublishedFutureEvent_*`, `Cancel_AlreadyStartedEvent_*` | IMPLEMENTED—UNVERIFIED | Record retained |
| FR-SRH-008 (Cancelled direct link) | `Details` allows Published or Cancelled; cancelled notice | `Cancel_PublishedFutureEvent_KeepsRecord_AndDetailsShowsCancelled` | IMPLEMENTED—UNVERIFIED | Catalog still excludes Cancelled |
| UC-005 (delete Draft) | `Delete` GET confirmation, `DeleteConfirmed` POST; GET to `DeleteConfirmed` answers 405 with `Allow: POST` | `DeleteConfirmed_RemovesDraft_ButPreservesPublished_AndGetIs405` passed on SQL Server Express (Windows) | VERIFIED | Zero-registration guard added in Lesson 07 |
| UC-005 (edit Draft/Published) | `Edit` accepts Draft or Published, refuses Cancelled | Manual | IMPLEMENTED—UNVERIFIED | |

## Lesson 07

| Requirement / Reference | Implementation / Artifact | Verification / Evidence | Status | Notes |
| --- | --- | --- | --- | --- |
| UC-003 (register as Participant) | `RegistrationsController.Register`, `RegistrationService.TryRegisterAsync`, Details Register form | `TryRegister_Eligible_Succeeds_*`, `TryRegister_IneligibleEvent_IsUnavailable` | IMPLEMENTED—UNVERIFIED | Transactional, `UPDLOCK, HOLDLOCK` on Event row |
| BR duplicate registration | Service duplicate check + unique index `(UserId, EventId)` | `TryRegister_Eligible_Succeeds_ThenDuplicateIsRejectedWithoutNewRow`, `Database_UniqueIndex_RejectsDuplicateUserEventPair` | IMPLEMENTED—UNVERIFIED | Defense in depth |
| Capacity / NFR-REL (last seat) | Event-row lock inside transaction | `TryRegister_FullEvent_IsRejected`, `TryRegister_TwoCompetitorsForLastSeat_ExactlyOneSucceeds` | IMPLEMENTED—UNVERIFIED | |
| FR-SRH-004 (availability) | `EventDetailsViewModel`, Details view | `Details_PublishedEvent_ReturnsEventWithCategoryAndOrganizer` | IMPLEMENTED—UNVERIFIED | Count derived from Registration rows |
| UC-004 (list/cancel own registration) | `Mine`, `Cancel` (owner + before start) | Manual | IMPLEMENTED—UNVERIFIED | Foreign ID → 404 |
| UC-005/006 dependent rules | `DeleteConfirmed` refuses with registrations; `Edit` capacity floor | Manual | IMPLEMENTED—UNVERIFIED | Same lock discipline |
| Migration `AddParticipantRegistrations` | `src/CampusEvents/Migrations` | Reviewed | IMPLEMENTED—UNVERIFIED | |

## Lesson 08

| Requirement / Reference | Implementation / Artifact | Verification / Evidence | Status | Notes |
| --- | --- | --- | --- | --- |
| UC-006 (Organizer views registrations) | `EventsController.Registrations`, `Registrations.cshtml` | `OrganizerOversight_OwnerForeignAndDualRoleScopesAreEnforced` | IMPLEMENTED—UNVERIFIED | Foreign ID → 404; dual-role exception |
| UC-008 (Administrator Event list, cancel) | `AdminController.Events/CancelEvent` | `AdminCancel_*`, `AdminEvents_InvalidPageSize_Returns400_AndLastPageClamps`, `AdminRoutes_RequireAdministrator` | IMPLEMENTED—UNVERIFIED | Paged 10/25/50, owner retained |
| UC-007 (Organizer membership) | `AdminUsersController` | `OrganizerRole_GrantAndRemoveChangeMembershipOnly` | IMPLEMENTED—UNVERIFIED | Only Organizer role changes |
| UC-007 / BR-CAT-001 (Category CRUD, case-insensitive unique) | `AdminCategoriesController`, collation + unique index migration `EnforceCategoryNameUniqueness` | `Categories_CaseVariantNamesConflict`, `CategoryDatabase_UniqueIndexRejectsCaseVariants` | IMPLEMENTED—UNVERIFIED | Closes Lesson 02 DEFERRED row |
| BR-CAT-002 (protect referenced Category) | `DeleteConfirmed` pre-check + FK restrict | `CategoryDelete_ReferencedRefusedAndUnusedSucceeds` | IMPLEMENTED—UNVERIFIED | |
| FR-SRH-008 | Details allows Cancelled (Lesson 06) | `Cancel_PublishedFutureEvent_KeepsRecord_AndDetailsShowsCancelled` | IMPLEMENTED—UNVERIFIED | Closes Lesson 02 DEFERRED row |

## Lesson 09

| Requirement / Reference | Implementation / Artifact | Verification / Evidence | Status | Notes |
| --- | --- | --- | --- | --- |
| NFR-SEC-005 (safe unexpected errors) | `UseExceptionHandler`, `HomeController.Error` (500), generic `Error.cshtml` | `UnexpectedFault_ReturnsGeneric500_WithoutLeakingDetails_AndLogsAreMetadataOnly` | IMPLEMENTED—UNVERIFIED | |
| Abuse prevention | `account-post` rate limiter on Login/Register POST | `AccountPost_ExceedingBudget_Returns429_AndRejectedCreateDoesNotPersist` | IMPLEMENTED—UNVERIFIED | Lockout decision pending (see Production-Readiness) |
| HTTP logging (OPS-HTTP-LOG) | `AddHttpLogging` metadata fields only | Same fault test checks the captured log | IMPLEMENTED—UNVERIFIED | Sink/retention pending |
| NFR-REL-001–003 (concurrency) | `EventWriteLock`; Publish, Cancel, Admin cancel, Register, Participant cancel, Edit, Delete share one lock protocol | `TryRegister_TwoCompetitorsForLastSeat_ExactlyOneSucceeds`; lifecycle tests | IMPLEMENTED—UNVERIFIED | Bonus scenario "Concurrent Last Seat" |
| Time policy | `ConfiguredTimeZoneTimeProvider` (`Application:TimeZoneId`) | `ConfiguredTimeZoneTimeProviderTests` (3 tests executed locally, passed) | PARTIAL | Zone choice is **BLOCKED—POLICY UNDECIDED** until the policy owner approves it |
| Security events | `OrganizerGrant`, `OrganizerRemoval`, `AdminEventCancel` log entries | Manual review | IMPLEMENTED—UNVERIFIED | |
| Cookie hardening | `HttpOnly`, `SameSite=Lax`, `Secure` outside Development | Manual check on deployed host | PARTIAL | |
| AC-010 / AC-013 (tests, setup docs) | `.github/workflows/cems-ci.yml`, README, `docs/*` | CI run result (pending first run) | PARTIAL | Record the workflow URL and SHA-256 after the first green run |

## Lesson 10

| Requirement / Reference | Implementation / Artifact | Verification / Evidence | Status | Notes |
| --- | --- | --- | --- | --- |
| CD (deploy tested artifact) | `.github/workflows/cems-deploy-azure.yml` (needs CI, checksum check, OIDC login, ZIP deploy, live `/Events` smoke test) | YAML parsed locally; not yet run | PARTIAL | Needs Azure resources, OIDC secrets, `AZURE_WEBAPP_NAME` |
| Schema deployment | Idempotent migration script (`dotnet ef migrations script --idempotent`) applied by SQL admin; runtime user `db_datareader`/`db_datawriter` | Script generated locally: 10 tables, all migrations | IMPLEMENTED—UNVERIFIED | Never run by the web app or the pipeline |
| Hosted Administrator bootstrap | `Data/ProductionBootstrap.cs` (roles always; first Administrator from temporary `Bootstrap:*` settings) | Builds; not run against a database | IMPLEMENTED—UNVERIFIED | No HTTP endpoint; operator deletes settings after first start |
| AC-012 (deployed environment, end-to-end demo) | Azure App Service F1 + Azure SQL free offer, `docs/Azure-Deployment.md` | NOT EXECUTED | PARTIAL | Record live URL, deploy run URL, commit, and SHA-256 here |
| UC-001 – UC-008 on deployed URL | All controllers above | NOT EXECUTED | PARTIAL | Run the demo checklist on the live URL, not `localhost` |

## Evidence still to record

| Evidence | Value |
| --- | --- |
| First green CI run URL / commit / test counts | Pending |
| Release ZIP SHA-256 | Pending |
| CD run URL / deployed commit | Pending |
| Live URL | Pending |
| Local SQL-backed test run (Windows) | 60 passed, 0 failed, 0 skipped against SQL Server 2022 Express (`localhost\SQLEXPRESS`, via `CEMS_TEST_SQLSERVER`). Two defects found and fixed in that run: GET `DeleteConfirmed` returned 404 instead of 405; the Organizer grant test did not create the Organizer role |
