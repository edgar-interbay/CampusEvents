# Azure Deployment (hybrid path)

You create the Azure resources once by hand. After that, every push to `main` runs CI and, if it passes, deploys the tested ZIP. Keep every password out of GitHub, screenshots, and videos.

## 1. Resources (Azure portal, Azure for Students subscription)

1. **Resource group:** `rg-cems-<alias>` in one region that offers both App Service F1 and the Azure SQL free offer.
2. **Azure SQL database** `cemsdb` on a new logical server. Use SQL authentication with an admin login that is not `sa`. Choose the **Free offer** with **Auto-pause until next month**. If no free offer appears, stop and ask; do not create a billable tier.
3. **SQL networking:** Public endpoint, **Selected networks**. Add your own client IP. Do not enable "Allow Azure services" broadly.
4. **Web App:** Publish *Code*, Runtime *.NET 10 (LTS)*, OS *Windows*, plan **Free F1**. Turn on **HTTPS Only**.
5. Back in SQL networking, add each of the Web App's **outbound IP addresses** (Web App → Properties).

## 2. Schema (run from your own computer, solution root)

Review the script first, then apply it with the **SQL admin** login. Supply that connection only for this one command; do not save it.

```bash
dotnet tool restore
dotnet ef migrations script --idempotent --project src/CampusEvents --startup-project src/CampusEvents -o artifacts/cems-idempotent.sql
```

Run `artifacts/cems-idempotent.sql` in the Azure portal **Query editor** (signed in as the SQL admin). Then create the limited runtime user in `cemsdb`:

```sql
CREATE USER [cems_runtime] WITH PASSWORD = '<unique strong password>';
ALTER ROLE db_datareader ADD MEMBER [cems_runtime];
ALTER ROLE db_datawriter ADD MEMBER [cems_runtime];
```

## 3. Web App settings (Settings → Environment variables → App settings)

| Name | Value |
| --- | --- |
| `ASPNETCORE_ENVIRONMENT` | `Production` |
| `ConnectionStrings__DefaultConnection` | `Server=tcp:<server>.database.windows.net,1433;Initial Catalog=cemsdb;User ID=cems_runtime;Password=<runtime password>;Encrypt=True;TrustServerCertificate=False;Connection Timeout=30;` |
| `Application__TimeZoneId` | `America/Puerto_Rico` (or the zone your course approves) |
| `Bootstrap__AdministratorEmail` | First Administrator's email (temporary) |
| `Bootstrap__AdministratorPassword` | Strong password, 8+ chars with upper, lower, digit (temporary) |

On start the app creates the Organizer and Administrator roles and the first Administrator account. **Delete both `Bootstrap__*` settings** after you sign in once as that Administrator. From then on, use **Administration → Organizer Access** to grant Organizer to registered accounts.

## 4. GitHub → Azure (OIDC, no stored Azure password)

1. Web App → **Deployment Center** → Source *GitHub*, repository, branch `main`, build provider *GitHub Actions*, authentication **User-assigned identity (OpenID Connect)**. Save.
2. Azure may commit its own workflow file to the repository. Delete it so only `cems-ci.yml` and `cems-deploy-azure.yml` remain.
3. GitHub → Settings → Secrets and variables → Actions. Confirm secrets `AZURE_CLIENT_ID`, `AZURE_TENANT_ID`, `AZURE_SUBSCRIPTION_ID`. Add the **variable** `AZURE_WEBAPP_NAME` set to the Web App name.
4. Push to `main` (or **Actions → CEMS Azure Deploy → Run workflow**). CI runs first; the deploy job runs only if CI passed, verifies the ZIP checksum, deploys, and checks `https://<app>.azurewebsites.net/Events`.
5. Put the live URL in `README.md`.

## 5. Demo data

Production does not seed sample data. Before recording: sign in as the Administrator, create Categories, register two or three accounts, grant Organizer to two of them, and have each Organizer create and publish a few future Events.

## Troubleshooting

- **HTTP 500 right after deploy:** usually the SQL firewall (add the Web App outbound IPs) or a wrong connection string. The error page shows a reference id; find it in **Log stream**.
- **`azure/login` subject mismatch:** the federated credential must trust this exact repository and `main`.
- **Free SQL database paused:** the first request after inactivity can be slow; retry.
