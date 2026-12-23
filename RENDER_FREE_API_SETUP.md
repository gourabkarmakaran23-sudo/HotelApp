# Deploy Hotel App .NET API to Render Free with Docker

**Checked:** December 22, 2026. Render can change free-plan rules; confirm [Render's current Free documentation](https://render.com/docs/free).

This guide deploys only the ASP.NET Core 10 API. The Angular site is deployed separately to Cloudflare Pages, and PostgreSQL is hosted on Neon.

## Render Free constraints

- Free web service compute is currently 512 MB RAM.
- The workspace receives 750 free instance-hours per calendar month. The allowance is shared by its free services.
- A free web service spins down after 15 minutes without inbound requests; waking can take about one minute.
- Its filesystem is ephemeral. Do not store guest uploads or database files in the container.
- Free service bandwidth/build usage is limited; monitor the Render dashboard.
- Free Render Postgres is not used by this setup; it expires 30 days after creation.

These limits make this a testing service, not reliable production hosting.

## 1. Prepare the repository

### Remove secrets before connecting the repository

This repository's tracked API `appsettings.json` contains literal database/JWT secret values. Do not connect or push the repo to an external build service with real credentials in it. Remove secrets from tracked files, use safe local development secrets, and rotate any values that were real or shared. Also exclude the user text file under `src/HotelRestaurant.Infrastructure/SQL` from the Docker build context.

Render environment variables override ASP.NET Core appsettings, but that does **not** make a secret safe if it is still copied into the Docker build context or image.

### Add a root-level `Dockerfile`

Create `Dockerfile` in the repository root. The build context must be the repository root because the API references sibling projects.

```dockerfile
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY . .
RUN dotnet restore src/HotelRestaurant.Api/HotelRestaurant.Api.csproj
RUN dotnet publish src/HotelRestaurant.Api/HotelRestaurant.Api.csproj \
    --configuration Release \
    --output /app/publish \
    --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
COPY --from=build /app/publish .
ENV ASPNETCORE_URLS=http://0.0.0.0:10000
EXPOSE 10000
ENTRYPOINT ["dotnet", "HotelRestaurant.Api.dll"]
```

Render routes web traffic to a service listening on `0.0.0.0`, default port `10000`. This container explicitly listens on that port.

### Add a root-level `.dockerignore`

```text
.git
.vs
**/bin
**/obj
**/node_modules
**/dist
**/.angular
.env*
**/.env*
**/Users.txt
```

Removing secrets from tracked appsettings remains required; `.dockerignore` cannot filter secrets embedded in files that are copied into publish output.

### Commit/push a deployable branch

1. Run the API build locally: `dotnet build HotelRestaurant.sln`.
2. Confirm the Dockerfile and `.dockerignore` are in the repository root.
3. Confirm no connection strings, JWT keys, real passwords, or customer data are in committed files.
4. Push the branch to the Git provider account you will authorize Render to access. Never add a Git access token to a command or commit.

## 2. Create the Render Web Service

1. Sign in at [Render](https://dashboard.render.com/).
2. Choose **New** -> **Web Service** and connect the Git provider/repository.
3. Configure:
   - **Name:** e.g. `hotelapp-test-api` (sets the `onrender.com` hostname).
   - **Branch:** the branch containing the Dockerfile and deployment-safe appsettings.
   - **Root Directory:** leave blank (repository root).
   - **Runtime/Language:** Docker.
   - **Dockerfile Path:** `Dockerfile`.
   - **Docker Build Context Directory:** repository root (`.`), if shown.
   - **Region:** choose the closest available region to Neon.
   - **Instance Type:** Free.
4. Leave the health check path blank unless you add the `/healthz` endpoint described below.
5. Create the service and let the initial build/deploy run.

Render's Docker field names can shift in the dashboard; see [Render Docker deployments](https://render.com/docs/docker). Render builds the image from the Dockerfile on each deploy.

## 3. Configure Render environment variables

In the service, open **Environment** -> **Add Environment Variable**. Add these server-side values:

| Key | Value |
|---|---|
| `ASPNETCORE_ENVIRONMENT` | `Production` |
| `ASPNETCORE_URLS` | `http://0.0.0.0:10000` |
| `ConnectionStrings__DefaultConnection` | Npgsql keyword/value connection string for the Neon DB; see [Neon guide](./NEON_FREE_POSTGRES_SETUP.md) |
| `JwtSettings__Key` | A newly generated random signing key; never reuse a committed development key |
| `JwtSettings__Issuer` | `HotelRestaurantApi` (or your chosen issuer, consistently used) |
| `JwtSettings__Audience` | `HotelRestaurantClient` (or your chosen audience, consistently used) |
| `FrontendOrigin` | Exact Cloudflare URL, e.g. `https://hotelapp-test.pages.dev`, with no trailing slash |

Use Render's secret/environment controls for values; do not add secrets to Docker build arguments. Change the example Pages host to your real assigned Pages hostname.

### Create a random signing key locally

Run this in PowerShell on your own machine, then paste the output directly into Render's `JwtSettings__Key` environment value. Do not commit it:

```powershell
$bytes = New-Object byte[] 48
[System.Security.Cryptography.RandomNumberGenerator]::Fill($bytes)
[Convert]::ToBase64String($bytes)
```

## 4. Restrict API CORS to Cloudflare Pages

The current `Program.cs` contains a global `AllowAnyOrigin()` CORS middleware and an older development-origin policy. For this cross-origin test deployment, replace the global policy with a named policy that allows only the Pages origin.

Register the policy before `builder.Build()`:

```csharp
var frontendOrigin = builder.Configuration["FrontendOrigin"]
    ?? throw new InvalidOperationException("FrontendOrigin is not configured.");

builder.Services.AddCors(options =>
{
    options.AddPolicy("Frontend", policy =>
        policy.WithOrigins(frontendOrigin)
              .AllowAnyHeader()
              .AllowAnyMethod());
});
```

In the middleware pipeline, use the normal order and remove the global `AllowAnyOrigin()` middleware:

```csharp
app.UseRouting();
app.UseCors("Frontend");
app.UseAuthentication();
app.UseAuthorization();
```

Render terminates public HTTPS at its edge and forwards HTTP to the container on port 10000. For this test service, remove/disable the API's `UseHttpsRedirection()` calls in the Render deployment; otherwise the app may not know the original request scheme. If you keep redirection, first configure and test trusted forwarded-header handling for Render's proxy. Do not blindly trust arbitrary forwarded headers. Render's public `onrender.com` URL is still HTTPS.

This app sends bearer tokens in headers, not cross-origin cookies, so do not add `AllowCredentials()` unless the authentication design intentionally changes.

## 5. Optional HTTP health endpoint

Render uses a TCP check by default. To enable an HTTP check, add this anonymous endpoint in `Program.cs` before `app.RunAsync()`:

```csharp
app.MapGet("/healthz", () => Results.Ok(new { status = "ok" }))
   .AllowAnonymous();
```

After this code is deployed, set the Render service **Health Check Path** to `/healthz`. The health endpoint verifies the process is responding; it does not prove every database query or integration is healthy. See [Render health checks](https://render.com/docs/health-checks).

## 6. Deploy and verify

1. Save the Render environment variables. Render will redeploy with the new settings.
2. Open the service's **Logs** page. Look for a successful start and the bound port. Do not share logs if they contain guest data or secrets.
3. If the API fails, inspect for missing `JwtSettings`/connection settings, database TLS/auth errors, startup migration errors, or memory restarts.
4. The API only enables Swagger in Development. Do not switch a public Render service to Development just to expose Swagger. Verify `/healthz` if added.
5. Copy the service URL from the Render dashboard, for example `https://hotelapp-test-api.onrender.com`.
6. Put that API URL plus `/api` into Angular's shared API base setting; replace all hard-coded localhost URLs and push the change so Cloudflare rebuilds the frontend.
7. Test login and a small set of read/write actions using fake test data. Wait for Neon/Render wake-up delays after idle.

## App-specific startup behavior

Current `Program.cs` calls both `DbInitializer.InitializeAsync` and `Database.Migrate()` during startup. The initializer itself applies migrations and seeds a demo company/hotel when the database is empty. On this **disposable Neon test DB**, that can create the initial schema and demo records. Do not point it at local/production data, and do not treat this startup migration/seed design as production-ready.

Also replace `localhost:5287` in the Angular shared API config and these hard-coded call sites before testing the deployed frontend:

- `client-app/src/app/services/house-keeping.service.ts`
- `client-app/src/app/pages/dashboard2/dashboard2.component.ts`
- `client-app/src/app/pages/checkin/checkin.component.ts`
- `client-app/src/app/pages/booking-list/booking-list.component.ts`

## Official references

- [Render Free plan details](https://render.com/docs/free)
- [Deploy with Docker](https://render.com/docs/docker)
- [Web services and port binding](https://render.com/docs/web-services)
- [Environment variables](https://render.com/docs/environment-variables)
- [HTTP health checks](https://render.com/docs/health-checks)
- [Neon connection setup](./NEON_FREE_POSTGRES_SETUP.md)
