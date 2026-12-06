# Deployment Standard Operating Procedure

Use this procedure for every release of CEMS. Record each step's outcome in the change record.

| Stage | Operator action | Handoff information |
| --- | --- | --- |
| Approve | Confirm change owner, reviewer, target, and window. | Approval, release commit SHA, artifact SHA-256 |
| Preflight | Confirm the SQL target identity, migration state, protected configuration, and a recovery point (backup). | Configuration references, backup decision, recovery owner |
| Change | Apply the reviewed migration with the migration principal, then promote the approved Release artifact. | Ordered steps, change record |
| Verify | Check startup, the public catalog, Organizer and Participant workflows, role permissions, and persisted records. | Smoke-test outcomes, schema version |
| Respond | If promotion fails, decide rollback, redeploy, recovery, or escalation. | Trigger, responsible operator, evidence, communications |

## Go / no-go checklist

- [ ] CI is green for the release commit (workflow URL recorded).
- [ ] The Release ZIP SHA-256 in the CI run summary matches the artifact being promoted.
- [ ] Runtime and migration SQL identities are distinct and stored in the host's protected settings.
- [ ] `ASPNETCORE_ENVIRONMENT=Production`; no `SeedAccounts:*` settings exist on the host.
- [ ] `Application:TimeZoneId` is set to the approved zone.
- [ ] A backup or restore point exists and its owner is named.
- [ ] HTTPS only; Data Protection key location decided.

## Release record

| Field | Value |
| --- | --- |
| Release commit | `bb22033a241badf78a155f93f45867e163250cf1` |
| CI run URL | <https://github.com/edgar-interbay/CampusEvents/actions/runs/47709882672> |
| Artifact SHA-256 | `ba6bb19b37eb46ba03d8ccec037275ff64cb8f2ac709bea89cad281618633691` |
| Deployed URL | <https://cems-emalave-6j5q.azurewebsites.net> |
| Operator / date | Edgar Y. Malave Rivera / 2026-12-06 |
| Smoke-test result | Pipeline `/Events` check passed. Manual live checks passed: catalog, search, filter, paging, Details, Draft 404, anonymous `/Admin` → login redirect, Identity cookie `secure; samesite=lax; httponly`, HSTS, HTTP → HTTPS 301 |

## Rollback

Rolling back the application code does not restore rows removed by a destructive migration. Before applying a migration that drops or narrows columns, take a backup, and prefer a forward fix. Never use `EnsureCreated` or drop and recreate a production database.
