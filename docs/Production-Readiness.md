# Production-Readiness Register

This register records the operating decisions and evidence CEMS needs to run safely. It holds names and owners, never secret values. Items marked **PENDING** need a decision from the named owner. Nothing here is marked VERIFIED unless it was observed; see `RTM.md` for requirement status.

## Configuration inventory

| Configuration or asset | Development source | Production owner or source | Required review |
| --- | --- | --- | --- |
| `ConnectionStrings:DefaultConnection` | User Secrets | Host application settings / secret store (App Service connection string) | Correct target, encrypted transport, least-privilege account |
| `SeedAccounts:*` | User Secrets (Development only) | Not deployed. Seeding runs only when `ASPNETCORE_ENVIRONMENT=Development` | Never set these in production |
| `ASPNETCORE_ENVIRONMENT` | Launch profile | Host setting (`Production`) | Selects the generic error handler and HSTS |
| `Application:TimeZoneId` | Unset (host zone) | Host setting `Application__TimeZoneId=America/Puerto_Rico` on the Azure Web App (course demo) | **PENDING**: formal approval of the campus zone and DST policy by the policy owner. Puerto Rico observes no DST |
| Identity cookie | `HttpOnly`, `SameSite=Lax`, `Secure` outside Development, 8 h sliding | Application owner | Re-checked on the deployed host over HTTPS on 2026-12-06: `secure; samesite=lax; httponly` |
| Data Protection key ring | Per-user profile | `DataProtection:KeysPath` pointing at persistent protected storage | **PENDING**: custodian and key-encryption choice. Without persistence, restarts can invalidate sessions |
| Proxy, TLS, ports, SQL firewall | Local host | Infrastructure operator | Only trusted forwarding sources; HTTPS only; SQL reachable only from the app |

## Privilege matrix

| Authority | CEMS responsibility | Privileges that belong elsewhere |
| --- | --- | --- |
| Application runtime SQL principal | Read and write the tables the web requests use | Schema changes, `db_owner`, `sa` |
| Migration/deployment SQL principal | Apply reviewed EF Core migrations during releases | Everyday request processing |
| SQL Server instance administrator / DBA | Provision accounts, backups, restores | Being the application's connection identity |
| Identity/security authority | Approve who receives Organizer or Administrator | Automatic equivalence with SQL administration |
| Data/privacy owner | Approve access to participant names and emails, retention, disclosure | Authority from knowing a database password |

`Administrator` in CEMS governs web-application operations. It is unrelated to the SQL Server `sa` login or `sysadmin` role. An Administrator can grant Organizer membership, including to themselves; the grant is logged (see below), and the review of self-grants belongs to the identity/security authority.

## Abuse control (OPS-RATE)

- `POST /Account/Login` and `POST /Account/Register` share the `account-post` policy: 5 requests per minute per path and client IP, no queue, HTTP 429 with a `Retry-After` header.
- These numbers are lab values. Shared campus networks share an IP, so the operator should tune them.
- Identity lockout is **not** enabled (`lockoutOnFailure: false`). Decision pending with the security owner: lockout reduces password guessing but lets an attacker lock out other people.
- Forwarded headers are not trusted. If a reverse proxy is used, configure known proxies explicitly before relying on client IPs.

## HTTP logging (OPS-HTTP-LOG)

- Category `Microsoft.AspNetCore.HttpLogging.HttpLoggingMiddleware` at `Information`.
- Fields: method, path, status code, duration. No query strings, headers, cookies, or bodies.
- A test (`UnexpectedFault_ReturnsGeneric500_WithoutLeakingDetails_AndLogsAreMetadataOnly`) checks that a secret query value and exception text do not reach the log or the response.
- **PENDING**: production log sink, who can read it, and retention.

## Security events

Privileged actions write a structured entry: `Security action {Action} by {ActorId} on {TargetType}/{TargetId}: {Outcome}; trace {TraceId}`. Currently logged: `OrganizerGrant`, `OrganizerRemoval`, `AdminEventCancel`. No participant lists, passwords, or cookies are written. **PENDING**: retention, alerting, and tamper resistance.

## Data inventory

| Data | Used for | Ordinary audience | Exposure and retention question |
| --- | --- | --- | --- |
| `DisplayName`, `Email` | Account identity, registration roster | Account holder; the Organizer who owns the Event; an Organizer who is also Administrator | Do screenshots or exports keep participant details? Owner: data/privacy owner |
| Role membership | Authorization | Server, Administrators | Who reviews grants and removals? |
| `Event.OrganizerId` | Ownership checks | Server authorization | Not shown in debug output |
| `Registration` rows | Capacity, My Registrations | Participant (own rows); authorized Organizer | **PENDING**: retention after an Event ends. Cancelling deletes the row |
| SQL backups, diagnostics, evidence | Recovery, operations | Designated operators | Where stored, encrypted, and disposed? |

## Dependency audit (OPS-DEPS)

`dotnet package update --vulnerable` raised `System.Security.Cryptography.Pkcs` from 9.0.11 to 9.0.21 during Lesson 02. Re-run `dotnet list package --vulnerable --include-transitive` before each release and record the result. EF Core is pinned to 10.0.13 because EF Core 11 does not support `net10.0`.

## Readiness decisions

| Control | Owner | Evidence | Decision or outstanding action |
| --- | --- | --- | --- |
| HTTP/account abuse control | Application maintainer | `HardeningHttpTests` | Lab rate budget in place; lockout decision pending |
| Application and SQL privileges | Deployment operator / DBA | Privilege matrix above | Done (Lesson 10): migrations applied by the SQL admin principal from the operator workstation; the app connects as `cems_runtime` (`db_datareader` + `db_datawriter`); the GitHub deploy identity holds Website Contributor on the Web App only |
| Sessions and key ring | Host security owner | Cookie settings in `Program.cs` | Key storage pending |
| Participant information | Data/privacy owner | Data inventory | Retention pending |
| Database recovery | DBA/backup operator | `docs/Recovery-and-Incident-Response.md` | RPO/RTO pending; no restore has been rehearsed |
| Incident response | Security/operations owner | Playbook | Contacts pending |

## Hosted Administrator bootstrap (Lesson 10)

Outside Development (and the `Testing` test host), startup ensures the Organizer and Administrator roles exist. If `Bootstrap:AdministratorEmail` and `Bootstrap:AdministratorPassword` are set as protected host settings, it creates that account (or adds the role to an existing one) and logs a warning with the user id only. There is no HTTP endpoint for this. The operator deletes both settings after the first successful sign-in. The runtime SQL user needs only `db_datareader` and `db_datawriter` for this.
