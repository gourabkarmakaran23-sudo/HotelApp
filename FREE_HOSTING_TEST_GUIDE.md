# Free Cloud Testing Plan for Hotel App

**Checked:** December 22, 2026. Provider quotas and signup requirements can change; check the linked official pages before you deploy.

This is a no-custom-domain, free-tier setup for a **temporary test/demo**, not a production hotel system:

```text
Angular frontend: Cloudflare Pages  -> https://<project>.pages.dev
.NET 10 API:      Render Free       -> https://<service>.onrender.com
PostgreSQL:       Neon Free          -> managed PostgreSQL connection
```

Expected provider charge: **$0/month while each service stays within its free limits**. You do not buy a domain: Cloudflare and Render provide their own subdomains. Choose free plans explicitly and monitor usage.

## Provider setup walkthroughs

Follow these separate guides:

1. [Create a free Neon PostgreSQL database](./NEON_FREE_POSTGRES_SETUP.md)
2. [Deploy Angular to Cloudflare Pages Free](./CLOUDFLARE_PAGES_FREE_SETUP.md) to reserve its URL.
3. [Deploy the .NET API to Render Free with Docker](./RENDER_FREE_API_SETUP.md), using the exact Pages URL for CORS.
4. Set Angular's API base URL to the Render URL and push again so Pages rebuilds.

Cloudflare's current Angular framework page points new projects toward Workers, while Pages still supports static-site Git deployments. This guide uses Pages because you specifically want the Pages `pages.dev` static-hosting setup; if its dashboard now routes a new project to Workers, use the Workers static-assets route or a Render static site instead.

## What the free plans mean

| Provider | Free allowance/limits that matter for this test |
|---|---|
| Cloudflare Pages | Free static hosting; up to 500 builds/month, one concurrent build, and 20,000 files per site. It supplies a `pages.dev` URL. |
| Render Web Service | 512 MB RAM on Free; 750 free instance-hours per workspace/month. A service spins down after 15 minutes without inbound traffic and can take about a minute to wake. Files on the service's local filesystem are ephemeral. |
| Neon PostgreSQL | Free plan is listed as $0/month and does not require a credit card: 100 CU-hours/project, 1 GB/project storage (20 GB/account total), 5 GB public network transfer/project; compute suspends after 5 minutes idle. |

Render's **free PostgreSQL database expires after 30 days** (with a limited upgrade/grace period before deletion). This plan instead uses Neon for the database, so the Render Postgres expiration does not apply. Neon is still a free-tier test database: export any data you need to keep.

Limits can change. Read [Render Free](https://render.com/docs/free), [Neon pricing](https://neon.com/pricing), and [Cloudflare Pages limits](https://developers.cloudflare.com/pages/platform/limits/).

## Prepare this repository before publishing it

The repository is not cloud-ready just because the frameworks build. Complete these test-deployment changes first:

1. **Do not push credentials to a connected cloud build.** The checked-in API `appsettings.json` has literal database/JWT secret values, and the repository contains a user text file under `src/HotelRestaurant.Infrastructure/SQL`. Remove any real passwords/tokens from tracked files; rotate them if they were ever real or shared. Keep the real values only in Render's server-side environment variables. Treat the repo as sensitive until this is done.
2. **Replace frontend localhost API URLs.** Angular's shared `apiBaseUrl` and several pages/services contain `http://localhost:5287`. In a visitor's browser, `localhost` points to that visitor's computer. Set the shared API base URL to the Render API URL plus `/api`, and replace remaining hard-coded URLs with the shared value. The provider guide lists the affected files.
3. **Set CORS to the exact Pages origin.** The current API uses a permissive `AllowAnyOrigin()` policy. Configure one named CORS policy for `https://<project>.pages.dev`, then use it in the middleware pipeline. The Render guide includes the matching configuration pattern.
4. **Use only a disposable test database.** API startup runs EF migrations and `DbInitializer.InitializeAsync`; on an empty database it may create demo company/hotel data. Do not connect this deployment to your local or production database.
5. **Test only fake data.** Free tiers can pause, restart, or exceed quota. Do not use real guest records, production credentials, live payments, or production OTA accounts.

## Order of work

1. Create the Neon project/database and keep the connection details private.
2. Prepare the repository and add the API Dockerfile following the Render guide.
3. Create the Cloudflare Pages project to reserve its final `pages.dev` URL. The first page build may not reach the API yet.
4. Create the Render web service, set CORS to the exact Pages URL, and add the Neon connection string and JWT settings as Render environment variables.
5. Set Angular's API base URL to the Render service URL, replace all remaining localhost API URLs, and push the change to trigger the final Pages rebuild.
6. Verify the Pages URL, API health endpoint, login, and basic booking reads/writes using test-only data.

## Expected limitations

- First API visit after idle may take about a minute while Render wakes.
- Neon may need a few seconds to wake after being idle.
- A small API instance can be memory constrained; failed builds or restarts are possible.
- Render free services have no persistent filesystem. Do not save uploaded documents to the API container. For a narrow UI/API smoke test, skip uploads; object storage has separate setup/quotas.
- Free hosting has no production availability guarantee. This setup is for development review and demonstrations only.
- The free subdomain is not a domain you own and may have provider branding/URL changes if you rename or delete the project.

When ready for real hotel users, replace free compute/database with a paid plan, buy a custom domain, add tested backups and monitoring, externalize uploaded files, and complete a tenant-isolation/security review.

## Official references

- [Render free services and Postgres limits](https://render.com/docs/free)
- [Render Docker deployment](https://render.com/docs/docker)
- [Neon Free plan quotas](https://neon.com/pricing)
- [Neon .NET/Npgsql connection guide](https://neon.com/docs/guides/dotnet-npgsql)
- [Cloudflare Pages limits](https://developers.cloudflare.com/pages/platform/limits/)
- [Cloudflare Pages Git integration](https://developers.cloudflare.com/pages/get-started/git-integration/)
- [Cloudflare Pages build configuration](https://developers.cloudflare.com/pages/configuration/build-configuration/)
- [Cloudflare Pages SPA routing](https://developers.cloudflare.com/pages/configuration/serving-pages/)
