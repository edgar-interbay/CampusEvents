# Recovery Runbook and Incident Playbook

## Runbook: HTTP 500, lost database connection, migration mismatch, or empty catalog

Start with non-destructive checks, using the least database privilege that works.

1. Open the public catalog (`/Events`). Note the HTTP status and the "Reference" id on the error page.
2. Find the same trace id in the host's application log. Read the exception type and message there. The browser never shows them.
3. Confirm the deployed artifact matches the approved SHA-256 and commit.
4. Confirm the database identity: server name, database name, and that the runtime credential is current.
5. Compare `__EFMigrationsHistory` with the migrations in the deployed commit. A mismatch means the code and schema disagree.
6. If the database is unreachable, check the SQL firewall rule for the app, the server state, and the credential expiry before changing anything.
7. Escalate to the DBA or host operator (owner: **to be named**) if steps 1 to 6 do not identify the cause.

## Runbook: restore into an isolated database

Performed by the DBA or host operator.

1. Restore the chosen backup to a **separate** database. Never overwrite the live one first.
2. Check sample Events, current Registrations per Event against Event capacity, Identity accounts and role memberships, Categories, and `__EFMigrationsHistory`.
3. Treat the restored copy as sensitive participant data. Restrict access and dispose of it when finished.
4. RPO and RTO targets: **pending** the institution's approved values. Owner: to be named.

No restore rehearsal has been performed. A tabletop is the minimum: an operator walks through the steps above, naming the responsible person, the evidence they need, and the expected result.

## Playbook: an Administrator grants themselves Organizer and reads a foreign roster

**Detect.** Review `OrganizerGrant` security events where the actor id equals the target id, followed by access to `/Events/Registrations/{id}` for an Event the actor does not own.

**Contain.**
1. Remove the account's `Organizer` membership (Admin > Organizer Access) or, if the account is untrusted, disable sign-in at the identity level.
2. Rotate the account password. Because role changes only reach existing cookies at the next sign-in, rotate the Data Protection key ring if the session must be invalidated immediately.

**Preserve.** Export only the bounded audit lines (time, actor id, action, target, outcome, trace id). Do not copy rosters into the incident record.

**Investigate.** Owner: security/operations owner (**to be named**). Establish which Event rosters were opened and whether any other privileged grants occurred.

**Escalate.** Tell the data/privacy owner, who decides notification and retention under institutional policy. The developer does not set recipients or deadlines.

**Recover and review.** Confirm roles and Event ownership are unchanged (`Event.OrganizerId` is not modified by role changes), record the cause, and update controls. A possible control is requiring a second authority for privileged grants.
