# Render Test Deployment Runbook

This runbook deploys the Angular frontend as a Render Static Site, the .NET 10 API as a Docker Web Service, and PostgreSQL as a Render Postgres database.

```text
Browser -> Render Static Site (global CDN)
        -> Angular calls the Render API URL
             -> .NET API Web Service -> Render PostgreSQL (private network)
```

Use the **Free** plans for a short test with fake data. This is not a production setup: the free API sleeps when idle, free Postgres expires, and uploaded files are not durable. Do not store real guest, payment, or identity-document data here.

## 1. Check before creating services

- Push the deployment branch to GitHub so Render can access it. Select the same branch for the frontend and API.
- Prefer making the repository private before connecting it. If credentials were ever committed while the repository was public, rotate them; deleting them from the current files does not remove them from Git history.
- Do not paste Render/GitHub credentials, database passwords, or JWT keys into chat or commit them to the repository.
- This guide uses Render's **Singapore** region for the API and database, the closest Render region currently listed for users in India. Keep the API and database in the same region so they can use Render's private network. Static Sites use a global CDN.
- Do not create AWS resources for this Render test. You can leave `gsinfotech.online` at GoDaddy and use Render's generated URLs initially.

## 2. Understand the test cost and free-plan limits

Render's Hobby workspace is $0/month, and Static Sites are free. The current service prices and limits can change, so confirm the plan and price shown in the Render dashboard before creating anything.

| Resource | Free test option | Important limit |
|---|---:|---|
| Angular Static Site | $0 | Counts toward included bandwidth and build usage |
| .NET API Web Service | $0 | 512 MB RAM; sleeps after 15 minutes without traffic and takes about a minute to wake |
| PostgreSQL | $0 | 256 MB RAM, 1 GB storage, expires 30 days after creation, and has no Render backups |

Only one Free Render Postgres database can be active in a workspace. After a Free database expires, it is inaccessible; there is a 14-day grace period to upgrade it, after which Render deletes it and its data. Export anything you need before then.

The Hobby workspace currently includes 5 GB of outbound bandwidth. Free web services also share 750 instance hours per workspace per calendar month; spun-down time does not consume those hours. If included usage is exceeded, Render may suspend free services when no payment method is on file, or bill supplementary usage when one is on file. Monitor **Dashboard → Billing → Monthly Included Usage** and review billing/spend-limit settings before adding a payment method.

For an always-on API, the current entry web-service plan is $7/month (512 MB RAM), and the smallest paid PostgreSQL compute plan is $6/month (256 MB RAM), plus PostgreSQL storage currently priced from $0.30/GB-month. For example, 1 GB storage brings the total to about **$13.30/month ≈ ₹1,197** at ₹90/USD, before taxes, foreign-exchange fees, bandwidth, and other usage. These smallest plans remain resource-constrained; test memory and database capacity before relying on them.

See [Render pricing](https://render.com/pricing), [Free plan limits](https://render.com/docs/free), [regions](https://render.com/docs/regions), and [Postgres backups](https://render.com/docs/postgresql-backups).

## 3. Create the Free PostgreSQL database

1. Sign in at [Render Dashboard](https://dashboard.render.com).
2. Select **New → PostgreSQL**.
3. Give it a name such as `hotel-test-db`.
4. Choose **Singapore** and the **Free** compute plan. Choose a PostgreSQL major version compatible with the database you are migrating; for a new empty test database, the current default is suitable.
5. Create the database and wait for its status to become **Available**.
6. On the database **Info** page, save the internal host, port, database name, username, and password in a password manager. The API will use the **internal** host. The local one-time migration in section 5 uses the **external** host.
7. Record the Free database's expiry date. It has no Render-managed backups; export test data you want to keep before expiry.

The API connection string uses Npgsql's key/value format, not a `postgresql://` URL. In the API service's Environment settings, build it from the database's internal connection details:

```text
Host=<internal-host>;Port=5432;Database=<database-name>;Username=<username>;Password=<password>;SSL Mode=Require
```

If the password contains `;` or `"`, quote its value using Npgsql connection-string escaping rules. Do not use the external database host for the deployed API when the internal host is available.

## 4. Deploy the .NET API

1. In Render, select **New → Web Service**, connect GitHub, and select this repository and deployment branch.
2. Configure the service:
   - **Name:** for example, `hotel-test-api`
   - **Region:** Singapore (same region as PostgreSQL)
   - **Language:** Docker
   - **Root Directory:** leave blank (repository root)
   - **Dockerfile Path:** `Dockerfile.api`
   - **Docker Build Context Directory:** `.`
   - **Docker Command:** leave blank
   - **Plan:** Free
3. Add these Environment variables in the service's **Environment** page:

   | Key | Value |
   |---|---|
   | `ASPNETCORE_ENVIRONMENT` | `Production` |
   | `ConnectionStrings__DefaultConnection` | Npgsql connection string assembled in section 3, using the internal database details |
   | `JwtSettings__Key` | A newly generated random secret of at least 64 characters |
   | `JwtSettings__Issuer` | `HotelRestaurantApi` |
   | `JwtSettings__Audience` | `HotelRestaurantClient` |
   | `AllowedHosts` | `*` |

   Leave `Cors__AllowedOrigins__0` unset until the Static Site has its URL; then set it to the exact frontend origin as described in section 7.

4. Save the environment and deploy. The API image listens on Render's default HTTP port `10000`. The Render Docker build uses the API runtime image by default; the separate migration image remains available for the AWS Compose workflow.
5. Wait for the first deployment to finish and copy the API's HTTPS URL, for example `https://hotel-test-api.onrender.com`. Keep that URL for the Angular configuration.

Render stores these environment values in the service configuration. Do not put database credentials or JWT secrets in Angular files, GitHub, or this runbook.

## 5. Create the database schema

The API intentionally does not automatically migrate a production database at startup. Apply EF Core migrations once to the test database before testing API features.
The reservation-operation screens use the `20261001120000_AddReservationOperations` migration for their menu entries and the due-transfer audit ledger; ensure this migration is applied before using those screens.

From the repository root on a trusted Windows machine:

1. Install the .NET 10 SDK if needed and install the matching EF command-line tool:

   ```powershell
   dotnet tool install --global dotnet-ef --version 10.0.16
   ```

2. In the same PowerShell window, set `ASPNETCORE_ENVIRONMENT` to `Production`, set `ConnectionStrings__DefaultConnection` to an Npgsql connection string made with the database's **external** host and `SSL Mode=Require`, and set a temporary local `JwtSettings__Key` (the EF startup project requires it). You can assemble the connection string from the database's external host, port, database name, username, and password. The following PowerShell prompts hide the connection string as you paste it and generate a temporary key without putting either secret in shell history:

   ```powershell
   $secureConnection = Read-Host "Paste the external Npgsql connection string" -AsSecureString
   $pointer = [Runtime.InteropServices.Marshal]::SecureStringToBSTR($secureConnection)
   try {
     $env:ConnectionStrings__DefaultConnection = [Runtime.InteropServices.Marshal]::PtrToStringBSTR($pointer)
   } finally {
     [Runtime.InteropServices.Marshal]::ZeroFreeBSTR($pointer)
   }
   $random = [System.Security.Cryptography.RandomNumberGenerator]::Create()
   $bytes = New-Object byte[] 64
   $random.GetBytes($bytes)
   $env:JwtSettings__Key = [Convert]::ToBase64String($bytes)
   $random.Dispose()
   $env:ASPNETCORE_ENVIRONMENT = "Production"
   ```

   Keep Production environment so the Development-only sample-data initializer does not run.
3. Run the existing migrations:

   ```powershell
   dotnet ef database update `
     --project src\HotelRestaurant.Infrastructure\HotelRestaurant.Infrastructure.csproj `
     --startup-project src\HotelRestaurant.Api\HotelRestaurant.Api.csproj `
     --configuration Release
   ```

4. Remove the temporary environment variables when finished:

   ```powershell
   Remove-Item Env:\ConnectionStrings__DefaultConnection, Env:\JwtSettings__Key, Env:\ASPNETCORE_ENVIRONMENT
   ```

The external connection is for this one-time local operation only. Keep the deployed API on the database's internal connection. If migrating existing PostgreSQL data, first create and verify a source backup, restore to the Render database, and check `__EFMigrationsHistory` before applying migrations. Never experiment on the only copy of production data.

## 6. Create the first SuperAdmin account

The Production API does not seed a login account, and the user-creation endpoint requires an existing SuperAdmin. After applying the database migrations, add these temporary variables to the API Web Service's Render **Environment** settings:

| Key | Value |
|---|---|
| `BootstrapAdmin__Email` | Email address you will use to sign in |
| `BootstrapAdmin__Password` | A new, unique password of at least 12 characters |
| `BootstrapAdmin__FullName` | Your name |
| `BootstrapAdmin__UserName` | Optional; defaults to the part of the email before `@` |

Save and deploy the API. On startup, it creates the SuperAdmin only if the database has no SuperAdmin already. It also creates an initial company and hotel only if those tables have no records; update those placeholder records in the app afterward. The password is BCrypt-hashed, and the bootstrap values are not written to logs.

After the deploy reports that the API is live, remove all `BootstrapAdmin__...` variables from Render and save the changes. Then sign in using the configured email and password. If a SuperAdmin already exists, bootstrap creation is skipped.

## 7. Deploy the Angular Static Site

The Render build has its own Angular environment so the existing AWS production URL (`/api`) remains unchanged.

1. Edit [environment.render.ts](./client-app/src/environments/environment.render.ts) and replace `https://REPLACE_WITH_RENDER_API_HOST.onrender.com/api` with the API URL from section 4, including `/api`. This URL is public configuration, not a secret.
2. Commit and push that change to the deployment branch.
3. In Render, select **New → Static Site**, connect the same GitHub repository and branch, and configure:
   - **Root Directory:** `client-app`
   - **Build Command:** `npm ci && npm run build -- --configuration render`
   - **Publish Directory:** `dist/client-app/browser`
4. Create the Static Site and wait for its deployment. Copy its HTTPS `onrender.com` URL.
5. In the Static Site's **Redirects/Rewrites** settings, add an SPA fallback so Angular routes load directly:
   - **Source:** `/*`
   - **Destination:** `/index.html`
   - **Action:** Rewrite (HTTP 200)

The Angular Render build is static; no database password, JWT key, or other server secret belongs in it.

## 8. Configure CORS and test

1. Open the API Web Service's **Environment** settings.
2. Add `Cors__AllowedOrigins__0` with only the exact Static Site origin, such as `https://hotel-test-site.onrender.com`. Do not include an API path or trailing slash, and do not use `*`.
3. Save and redeploy the API.
4. Open the Static Site URL and test sign-in and core flows using fake test records. The API may need about a minute to wake after inactivity on the Free plan.
5. Check the browser developer console for CORS or failed API requests. Confirm the Angular requests use the Render API URL and end in `/api/...`.
6. Verify that database features work after the schema migration. Do not test guest identity-document uploads with real documents: the API's local filesystem is ephemeral on Free services, so uploaded files are lost on restarts, redeploys, or idle spin-down.

## 9. Optional: use `app.gsinfotech.online`

Initially, keep DNS unchanged and test with Render's generated URLs. When ready to use the domain:

1. Add `app.gsinfotech.online` under the Static Site's **Settings → Custom Domains**.
2. Copy the exact DNS record Render displays into the GoDaddy DNS page for host `app`. Do not change nameservers; preserve existing email/MX records. Remove conflicting `AAAA` records if Render's instructions request it.
3. Wait for Render to verify the domain and issue HTTPS.
4. Change `Cors__AllowedOrigins__0` to `https://app.gsinfotech.online` and redeploy the API. The Angular API URL remains the Render API URL unless you separately configure a custom API domain.

Render manages the custom-domain TLS certificate without a separate Route 53 hosted-zone fee. See [Render custom domains](https://render.com/docs/custom-domains).

## 10. Tear down the test safely

When finished, export any test records you need, then delete the Render Static Site, API Web Service, and PostgreSQL database from the dashboard. Deleting the database permanently removes its data. Do not assume that merely stopping or leaving the services idle cancels every possible charge; check the Render dashboard and billing page after cleanup. Keep GoDaddy's domain registration as-is unless you decide to change DNS.

## Test deployment checklist

- [ ] Correct GitHub branch is connected to both Render services.
- [ ] API is in Singapore and uses the PostgreSQL internal hostname.
- [ ] API secrets are stored only in Render Environment settings.
- [ ] Database schema was migrated deliberately; no production data was overwritten.
- [ ] Angular Render build uses the Render API URL; AWS `/api` configuration is unchanged.
- [ ] API CORS allows only the exact frontend origin.
- [ ] Test data is fake; no real guest or payment information is stored.
- [ ] Free Postgres expiry date and any data export deadline are recorded.
- [ ] Render billing and monthly included usage have been checked.
