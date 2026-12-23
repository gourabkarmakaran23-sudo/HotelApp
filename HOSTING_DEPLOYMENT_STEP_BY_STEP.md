# Step-by-Step Hosting Guide: Hotel App

**Reference date:** December 22, 2026. Prices, product availability, taxes, and exchange rates change; confirm the provider's final price before buying.

This guide is tailored to this repository: Angular 21 frontend, ASP.NET Core 10 API, and PostgreSQL. It describes a small production-style deployment for multiple hotel customers:

```text
Browser
  -> your domain and HTTPS (Caddy)
      -> Angular static app
      -> /api and /swagger -> ASP.NET Core API container
                               -> private managed PostgreSQL
                               -> object storage for guest documents
```

The recommended low-budget starting point is one small cloud VM running the web/reverse-proxy and API containers, plus a managed PostgreSQL database. The UI and API share one public domain, so production API requests can use `/api` and do not require browser CORS between two domains.

## 1. Understand the deployment choices

Docker is a way to package and run the application; it is not itself a server or hosting provider.

| Choice | Approximate cost | When it makes sense |
|---|---:|---|
| Dockerized API and web app on a cloud VM; managed PostgreSQL | About $30–45/month plus domain | **Recommended** for a small pilot with real hotel data |
| API, web app, and PostgreSQL containers on one VM | VM cost only, plus domain and backups | Lowest bill for demos or testing; one VM failure takes down everything |
| Physical server at an office | Hardware plus power, internet, backup, and maintenance | Usually not economical or reliable for a public booking product |
| One deployment/server per hotel | Multiplies hosting and maintenance costs | Only when a customer requires dedicated infrastructure or isolation |

For multiple customers, start with one application deployment and a shared database with server-enforced company/tenant isolation. Do not create a container or server for each hotel by default.

## 2. Expected costs

Example small deployment using listed DigitalOcean prices:

| Item | Example | Approximate listed cost |
|---|---|---:|
| Linux VM | Basic Droplet, 2 GiB RAM / 1 vCPU | $12/month |
| Managed PostgreSQL | 1 GiB node at $15.15/month + 10 GiB storage at $0.215/GiB/month | About $17.30/month |
| Angular static files and Caddy TLS proxy | Included in the VM for this guide | $0 additional |
| Domain | Porkbun `.in` | $7.83/year |
| Alternative domain | Porkbun `.com` | $11.81/year |
| Guest document storage | Cloudflare R2 | First 10 GB/month in the free tier; usage limits and request charges apply |

The VM plus database is about **$29.30/month**, before taxes, backups, monitoring/logging, extra storage, and usage-based costs. Budget **$30–45/month** for a small low-traffic pilot. At an illustrative ₹90/USD, this is roughly **₹2,700–₹4,050/month**, plus the domain. This is not a guaranteed quote.

A 4 GiB / 2 vCPU VM is listed at $24/month and gives more headroom. Upgrade if memory/CPU monitoring shows pressure. Gateway fees, WhatsApp/SMS charges, email, channel-manager subscriptions, and OTA commissions are separate.

For the cheapest demo, PostgreSQL can run in a separate container on the same VM with a persistent volume. Do not expose port 5432 publicly. This saves the managed-database fee but makes the VM a single failure point; configure encrypted off-site backups and test restores. The managed database option is a better balance for live hotel bookings.

Price references: [DigitalOcean Droplets](https://www.digitalocean.com/pricing/droplets), [DigitalOcean Managed Databases](https://www.digitalocean.com/pricing/managed-databases), [Porkbun `.in`](https://porkbun.com/tld/in), [Porkbun domain price list](https://porkbun.com/products/domains), [Cloudflare R2 pricing](https://developers.cloudflare.com/r2/pricing/).

## 3. Buy and connect a domain

1. Pick a name and check that it is available. For an India-focused business, compare `.in`; for a broader product brand, compare `.com`.
2. Compare the **renewal** price, taxes, transfer cost, DNS controls, and support across registrars. Do not select only by a first-year sale.
3. Register the domain using accurate contact details, verify the registration email, enable multi-factor authentication, and turn on auto-renew.
4. Create DNS records at the registrar or use Cloudflare DNS:
   - `A` record: host `@` -> the cloud VM's static IPv4 address.
   - Optional `CNAME`: host `www` -> the root domain.
5. If using Cloudflare DNS with Caddy/Let's Encrypt, start with the record set to **DNS only** while testing. Caddy needs the hostname to resolve to the VM and inbound ports 80/443 to be reachable.
6. Wait for DNS to propagate. Caddy will request and renew HTTPS certificates automatically once the hostname resolves correctly.

Porkbun lists `.in` at $7.83/year and warns that `.in` registrants need verifiable contact information. Check the current registrar price and requirements at checkout.

## 4. Create the cloud server and database

### Cloud VM

1. Create a cloud-provider account and add a billing alert.
2. Create an Ubuntu 24.04 LTS VM in the region closest to the hotels and guests. If available, put the VM and managed database in the same region/VPC.
3. For an initial low-traffic pilot, start with 2 GiB RAM / 1 vCPU. Use 4 GiB if you plan to run PostgreSQL on the same machine or the app has heavier usage.
4. Assign a static/reserved IP and add the domain's DNS `A` record.
5. Add an SSH public key. Restrict SSH to your own IP when possible. Do not use a password-only root login.
6. Configure the provider firewall and the VM firewall:
   - Allow inbound TCP 80 and 443 from the internet.
   - Allow SSH only from trusted admin IPs.
   - Do **not** allow public inbound PostgreSQL port 5432.
7. Install Docker Engine and the Docker Compose plugin using the [official Docker Engine installation instructions](https://docs.docker.com/engine/install/ubuntu/). Keep the OS and Docker packages patched.

### Managed PostgreSQL

1. Create a managed PostgreSQL cluster in the same region, using a small tier for the pilot.
2. Create a dedicated database and application user. Use a unique generated password, not a developer or sample password.
3. Restrict database trusted sources to the VM/VPC. Avoid allowing all IP addresses.
4. Copy the provider's PostgreSQL connection details and require TLS/SSL as specified by that provider.
5. Store the connection string as a server-side secret. Do not put it in Angular, source control, Docker build arguments, or a Docker image.
6. Enable the provider's backups/retention, and perform a restore test before relying on them.

The API connects to the managed database over its private network if the provider and VM support it. If private connectivity is unavailable, use the provider's TLS-protected endpoint and strict trusted-source allowlisting.

## 5. Production preparation required for this repository

Do these before putting real guest or payment data online:

### Remove secrets from configuration and files

- The current API [appsettings.json](</F:/1_Holel_Projects_Techno/Hotel_App_2026_Lattest/src/HotelRestaurant.Api/appsettings.json>) contains a literal database password and JWT signing key. Remove them from tracked configuration. If either value has ever been real or shared, rotate it.
- The repository includes a `Users.txt` file under the infrastructure SQL directory. Do not include real credentials there or in the container; remove/rotate any real credential in it.
- Provide production settings through protected environment variables or a cloud secret manager. Limit access to the deployment account.

ASP.NET Core maps double-underscore environment names to configuration sections. This guide uses:

- `ConnectionStrings__DefaultConnection`
- `JwtSettings__Key`
- `JwtSettings__Issuer`
- `JwtSettings__Audience`
- `ASPNETCORE_ENVIRONMENT=Production`

Generate a long random JWT key on a trusted machine or in a secret manager; do not reuse the development key.

### Prevent demo seeding and unsafe startup migrations

The current startup code invokes `DbInitializer.InitializeAsync` and `Database.Migrate()`. `DbInitializer` itself runs migrations and can insert sample company/hotel records when those tables are empty. Before production:

1. Make demo/sample seeding development-only, or remove it from production startup.
2. Move migrations to a controlled, one-time deployment step. Do not let several API replicas race to migrate the production database at startup.
3. Create the first real administrator through a protected setup process; do not use sample accounts.

For a disposable staging database, the current startup migration may be convenient, but understand that it can modify the database and seed sample records.

### Point Angular at the deployed API

The current [`app.config.ts`](</F:/1_Holel_Projects_Techno/Hotel_App_2026_Lattest/client-app/src/app/app.config.ts>) sets the API root to `http://localhost:5287/api`, and several other components/services contain hard-coded localhost URLs. Those URLs will point to each guest's own computer after deployment.

For the same-domain setup in this guide:

1. Change the shared API base URL in `client-app/src/app/app.config.ts` to the relative path `/api`:

   ```ts
   export const apiBaseUrl = '/api';
   ```

2. Replace all direct `http://localhost:5287/api` references with the shared API base URL or relative `/api` paths. Search `client-app/src` for `localhost:5287`; current examples include `house-keeping.service.ts`, `dashboard2.component.ts`, `checkin.component.ts`, and `booking-list.component.ts`.
3. Build the Angular app after the URL changes. The Angular build output is `client-app/dist/client-app/browser`.
4. Since the browser and API use the same domain, CORS is not needed for this route. If you instead host the API on a separate hostname, configure CORS for the exact frontend origin, not `*`.

### Reverse proxy and tenant checks

- The API runs behind Caddy in this setup. Configure ASP.NET Core forwarded-header handling before HTTPS redirection, and trust only the Caddy container/network. Do not trust arbitrary forwarded headers from the public internet.
- The current API has `UseHttpsRedirection()` and CORS configuration in `Program.cs`; review these for the reverse-proxy production setup.
- With the Compose network below, Caddy has the stable private address `172.30.0.2`. Add the forwarded-header configuration to `Program.cs` before `builder.Build()`, then call `app.UseForwardedHeaders()` before `app.UseHttpsRedirection()`:

  ```csharp
  using System.Net;
  using Microsoft.AspNetCore.HttpOverrides;

  builder.Services.Configure<ForwardedHeadersOptions>(options =>
  {
      options.ForwardedHeaders =
          ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
      options.KnownProxies.Add(IPAddress.Parse("172.30.0.2"));
  });
  ```

  Keep only one HTTPS-redirection middleware call. If you change the Docker subnet/address, update the trusted proxy IP. If the Caddy container is not the only trusted proxy, configure each trusted proxy explicitly.
- The production setup serves the UI and API on one origin, so browser CORS is unnecessary. Remove the current global `AllowAnyOrigin()` CORS middleware or replace it with an explicit allow-list if you later use separate frontend/API hostnames.
- Before selling access to multiple companies, test cross-company reads **and writes**. [`GenericRepository.cs`](</F:/1_Holel_Projects_Techno/Hotel_App_2026_Lattest/src/HotelRestaurant.Infrastructure/Repositories/GenericRepository.cs>) applies tenant scope in some read methods, but methods such as `ExistsAsync`, `Update`, and `Delete` do not enforce it there. Their callers must perform authorization correctly. Also verify controllers/services that query `AppDbContext` directly.

## 6. Docker files to add

The repository currently has no Docker deployment files. The following are templates to add and review:

```text
repository root/
  Dockerfile.api
  compose.yaml
  .dockerignore
  .env.production              # server only; never commit
  client-app/
    Dockerfile
    Caddyfile
    .dockerignore
```

### `Dockerfile.api` at repository root

The build context must be the repository root because the API references the other .NET projects.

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
ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080
ENTRYPOINT ["dotnet", "HotelRestaurant.Api.dll"]
```

The SDK image compiles the API; the smaller ASP.NET runtime image runs it. Keep the .NET 10 base images patched and rebuild regularly.

### `client-app/Dockerfile`

Angular 21 supports Node 24. This uses the checked-in lockfile for repeatable dependency installation and Caddy to serve the compiled SPA and proxy API requests.

```dockerfile
FROM node:24-alpine AS build
WORKDIR /app
COPY package.json package-lock.json ./
RUN npm ci
COPY . .
RUN npm run build

FROM caddy:2-alpine AS runtime
COPY Caddyfile /etc/caddy/Caddyfile
COPY --from=build /app/dist/client-app/browser /srv
EXPOSE 80 443 443/udp
```

### `client-app/Caddyfile`

```caddyfile
{$DOMAIN} {
    encode zstd gzip

    handle /api/* {
        reverse_proxy api:8080
    }

    handle /swagger* {
        reverse_proxy api:8080
    }

    handle {
        root * /srv
        try_files {path} /index.html
        file_server
    }
}
```

Caddy serves Angular routes with the SPA fallback, proxies `/api` and `/swagger` to the API container, and obtains/renews HTTPS certificates for `DOMAIN`.

### Root `.dockerignore`

```text
.git
.vs
**/bin
**/obj
**/node_modules
**/dist
**/.angular
**/.env*
**/Users.txt
```

### `client-app/.dockerignore`

```text
node_modules
dist
.angular
.git
.env*
```

### Root `compose.yaml`

This version uses managed PostgreSQL, so no database port or database container is exposed on the VM. The example uses a fixed private Docker subnet so the API can trust the Caddy proxy IP; confirm the subnet does not overlap another network on your host.

```yaml
services:
  api:
    build:
      context: .
      dockerfile: Dockerfile.api
    restart: unless-stopped
    environment:
      ASPNETCORE_ENVIRONMENT: Production
      ASPNETCORE_URLS: http://+:8080
      ConnectionStrings__DefaultConnection: ${DB_CONNECTION_STRING:?Set DB_CONNECTION_STRING}
      JwtSettings__Key: ${JWT_KEY:?Set JWT_KEY}
      JwtSettings__Issuer: ${JWT_ISSUER:?Set JWT_ISSUER}
      JwtSettings__Audience: ${JWT_AUDIENCE:?Set JWT_AUDIENCE}
    expose:
      - "8080"
    networks:
      app:
        ipv4_address: 172.30.0.10

  web:
    build:
      context: ./client-app
      dockerfile: Dockerfile
    restart: unless-stopped
    environment:
      DOMAIN: ${DOMAIN:?Set DOMAIN}
    depends_on:
      - api
    ports:
      - "80:80"
      - "443:443"
      - "443:443/udp"
    volumes:
      - caddy_data:/data
      - caddy_config:/config
    networks:
      app:
        ipv4_address: 172.30.0.2

networks:
  app:
    driver: bridge
    ipam:
      config:
        - subnet: 172.30.0.0/24

volumes:
  caddy_data:
  caddy_config:
```

In `Program.cs`, configure ASP.NET Core forwarded headers before `UseHttpsRedirection()` and trust the proxy at `172.30.0.2` only. If you change the Docker subnet or Caddy address, update that trust configuration too. Do not clear trusted proxy restrictions as a shortcut.

If you choose a PostgreSQL container for a demo instead, add it as a separate Compose service with a persistent volume, set the API host to the service name `db`, and keep `5432` un-published. Keep a second copy of backups off the VM. For real hotel bookings, prefer the managed database setup above.

## 7. Create the server environment file

On the VM, place `.env.production` beside `compose.yaml`. Use the actual values from the registrar/cloud database panel; the following is a template, not a working credential:

```dotenv
DOMAIN=your-real-domain.example
DB_CONNECTION_STRING=Host=YOUR_DB_HOST;Port=YOUR_DB_PORT;Database=YOUR_DB_NAME;Username=YOUR_DB_USER;Password=GENERATE_A_UNIQUE_PASSWORD;SSL Mode=Require
JWT_KEY=GENERATE_A_LONG_RANDOM_SIGNING_KEY
JWT_ISSUER=https://your-real-domain.example
JWT_AUDIENCE=hotel-app
```

Use the database provider's exact TLS/SSL connection details. If a password contains connection-string delimiters, follow Npgsql's connection-string escaping rules or generate a suitable secret. Protect the file with owner-only permissions (for example `chmod 600 .env.production`) and keep it out of Git backups and shared logs. Prefer a cloud secret manager for teams/production.

Add these patterns to the repository `.gitignore`:

```text
.env.production
.env.*.local
```

Never pass secrets as Docker build arguments: build arguments may be recorded in image metadata/layers. Compose runtime environment values are also readable by privileged server administrators, so limit VM access.

## 8. Deploy the application

These commands run on the Ubuntu VM. Use a private Git deploy key or a CI pipeline with a container registry for a private repository; do not paste a GitHub access token into shell history.

1. Connect over SSH and install Git and Docker/Compose.
2. Clone the repository into a deployment directory, such as `/opt/hotel-app`.
3. Create `.env.production` from the template above and add the production secrets.
4. Confirm DNS points to the VM and firewall ports 80/443 are open.
5. Validate Compose configuration without printing secrets:

   ```sh
   cd /opt/hotel-app
   sudo docker compose --env-file .env.production config --quiet
   ```

6. Build and start the services:

   ```sh
   sudo docker compose --env-file .env.production up -d --build
   ```

7. Inspect service status and startup logs:

   ```sh
   sudo docker compose ps
   sudo docker compose logs --tail=100 api web
   ```

8. Open `https://your-real-domain.example` in a browser. Caddy should obtain a certificate after DNS is correct and ports 80/443 are reachable.
9. Test sign-in, bookings, room management, file uploads, and one workflow for each tenant. Swagger is enabled only in Development in the current API; do not expose it publicly in Production without a deliberate access policy.

For a first deployment to a brand-new database, ensure the production migration/seed changes in Section 5 are completed. Do not point the deployment at a valuable database until the configuration and backup restore have been tested.

## 9. Backups, updates, and operations

- Configure database automated backups and test restoring one into a separate database.
- Put uploaded documents in private object storage, not in the container filesystem. Container files are replaceable and may disappear during updates.
- Add uptime/error monitoring, log retention, disk/memory alerts, and a monthly spend alert.
- Keep only ports 80/443 and restricted SSH reachable. The API container and database should not have public host ports.
- To deploy a reviewed update, pull the approved commit and run `docker compose ... up -d --build`. Keep the prior image/commit available for rollback.
- Review logs for startup errors, but do not publish logs containing connection strings, tokens, or guest data.
- For higher availability, add a second API instance and a load balancer only after the app is made safe for multiple replicas and migrations are separated from API startup.

## 10. Multiple hotel customers and data isolation

One shared deployment is the economical starting point: each company/hotel's records must be scoped by trusted server-side identity. A browser-supplied company/hotel header is context, not proof of authorization. The API must validate that the authenticated user may access the selected tenant, and every query/update/delete must enforce that scope.

Before onboarding independent customer organizations:

- Test that one customer's account cannot read, change, delete, export, or infer another customer's records.
- Audit controller/service code that accesses `AppDbContext` directly and repository methods that do not apply tenant scope themselves.
- Ensure database backups, uploaded files, audit logs, and background jobs preserve tenant identity.
- Consider separate databases or deployments for clients who require stronger isolation; budget more operational cost for that model.

## 11. Pre-launch checklist

- [ ] Domain is registered, verified, renewed automatically, and DNS resolves to the VM.
- [ ] HTTPS works and HTTP redirects to HTTPS.
- [ ] The .NET and Angular production builds complete using the checked-in package lock.
- [ ] No production API URL points to `localhost`.
- [ ] Database/JWT/payment/messaging credentials are not in source control or images; any previously exposed real secrets have been rotated.
- [ ] Production sample-data seeding is disabled and migrations are controlled.
- [ ] Database is private, TLS is enabled, and a restore has been tested.
- [ ] Tenant read/write isolation has been verified with separate test companies.
- [ ] Payment webhooks, refunds, and retries are tested in the provider sandbox before live keys are used.
- [ ] Monitoring, backups, rollback, access control, and spend alerts are ready.
- [ ] Known dependency audit/build warnings have been reviewed and updated before public launch.

## 12. Framework versions

The project files currently target **.NET 10** and declare **Angular 21.2.x**. SDK 10.0.405 is a local development SDK version; the Dockerfile builds with the .NET 10 SDK image and runs with the matching ASP.NET runtime image. Angular 21 is supported LTS, but Angular 22 is the latest major release as of this guide's reference date. Check the current [Microsoft .NET support policy](https://dotnet.microsoft.com/en-us/platform/support/policy/dotnet-core) and [Angular releases](https://angular.dev/reference/releases) before deployment.
