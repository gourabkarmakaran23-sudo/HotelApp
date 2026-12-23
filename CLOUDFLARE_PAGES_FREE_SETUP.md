# Cloudflare Pages Free Setup for Angular

**Checked:** December 22, 2026. Verify the [Cloudflare Pages limits](https://developers.cloudflare.com/pages/platform/limits/) and current dashboard before deployment.

Cloudflare Pages hosts the compiled Angular static files and provides a free `pages.dev` subdomain. The .NET API runs separately on Render; the browser calls it over HTTPS.

## Current Pages free limits

Cloudflare currently lists the Free Pages plan with:

- Up to 500 builds per month.
- One build at a time.
- Up to 20,000 files per site.
- Up to 100 custom domains per project.

This test uses the provider subdomain, so no purchased domain is needed. See the current [Pages limits](https://developers.cloudflare.com/pages/platform/limits/).

## 1. Make sure the repository is safe to build remotely

Before connecting GitHub, remove real database/JWT/password values from tracked appsettings and other files. A connected build service can access the repository source. Rotate any secrets that were already committed/shared. Never put database or JWT secrets in Angular: browser bundles are public.

Make sure the current repository changes you need are pushed to a branch in GitHub. Cloudflare Pages deploys from the connected branch when commits arrive.

## 2. Create the Pages project

Cloudflare's current Angular page points new projects toward Workers. Pages still documents Git integration and remains suitable for publishing this app's static output. If Cloudflare routes a new Git-connected app to Workers in your account, choose the Pages workflow if available, or use the Workers static-assets route and its current Angular setup instead.

1. Sign in to the [Cloudflare dashboard](https://dash.cloudflare.com/).
2. Open **Workers & Pages**.
3. Select **Create application**, then continue to **Pages** / **Get started**.
4. Choose **Connect to Git** / **Import an existing Git repository**.
5. Authorize Cloudflare to access only the repository needed for this test.
6. Select the HotelApp repository and the branch to deploy.

Cloudflare may change the exact menu labels. Follow [Pages Git integration](https://developers.cloudflare.com/pages/get-started/git-integration/) if the UI differs.

## 3. Enter Angular build settings

This repository is a monorepo. Set the Pages project's settings to:

| Setting | Value |
|---|---|
| Framework preset | Angular, if offered; otherwise None/Other |
| Root directory (advanced) | `client-app` |
| Build command | `npm ci && npm run build` |
| Build output directory | `dist/client-app/browser` |
| Environment variable `NODE_VERSION` | `24` |

The root directory is relative to the repository root. The output path is relative to `client-app`. It matches this repo's `angular.json` output path and Angular application builder output.

If the dashboard uses a project-root-relative build command instead, keep the root directory at the repository root and use:

```sh
cd client-app && npm ci && npm run build
```

with the output directory:

```text
client-app/dist/client-app/browser
```

Use one of those two configurations, not both root path interpretations. Cloudflare's [build configuration documentation](https://developers.cloudflare.com/pages/configuration/build-configuration/) explains root and output directories.

## 4. Set the API URL in Angular

The current app uses `http://localhost:5287/api` in [app.config.ts](</F:/1_Holel_Projects_Techno/Hotel_App_2026_Lattest/client-app/src/app/app.config.ts>) and has more hard-coded localhost API calls. Those URLs refer to the visitor's own computer and will fail after deployment.

1. Copy the Render API URL from the [Render deployment guide](./RENDER_FREE_API_SETUP.md), for example `https://hotelapp-test-api.onrender.com`.
2. In `client-app/src/app/app.config.ts`, set:

   ```ts
   export const apiBaseUrl = 'https://YOUR-RENDER-SERVICE.onrender.com/api';
   ```

3. Replace remaining literal `http://localhost:5287/api` call sites with the shared `apiBaseUrl`. The current files to check are:
   - `client-app/src/app/services/house-keeping.service.ts`
   - `client-app/src/app/pages/dashboard2/dashboard2.component.ts`
   - `client-app/src/app/pages/checkin/checkin.component.ts`
   - `client-app/src/app/pages/booking-list/booking-list.component.ts`
4. Follow the existing components/services that import `apiBaseUrl` from `app.config.ts`, or put the URL in a small dedicated config module if you prefer to avoid importing app setup from a component.
5. Search before committing:

   ```powershell
   Get-ChildItem client-app\src -Recurse -File | Select-String 'localhost:5287'
   ```

6. Commit and push the frontend URL changes. Cloudflare will automatically rebuild and publish the new bundle.

Angular values are compiled into static JavaScript at build time. Changing a Render environment variable will not change the already built frontend. Do not put Neon connection strings, JWT signing keys, payment secrets, or other private credentials in Cloudflare build variables.

## 5. Set CORS on the API

After Pages creates the project, copy its exact production URL, for example `https://hotelapp-test.pages.dev`. In Render, set the API `FrontendOrigin` variable to that exact origin (scheme included, no trailing slash), then configure the API to allow only that origin.

The current API uses a global `AllowAnyOrigin()` rule; replace it with the named exact-origin policy in the [Render API guide](./RENDER_FREE_API_SETUP.md). This Angular app sends bearer tokens in headers; do not enable cross-origin cookies unless you intentionally configure them.

Preview deploys have different hostnames. For this test, use the production Pages URL. If you later test preview URLs, add only the exact trusted preview origins that are needed.

## 6. Deploy and verify

1. Save Pages build settings and select **Save and Deploy**.
2. Watch the build logs. A successful Angular production build should publish the directory `dist/client-app/browser`.
3. Open the assigned URL, such as `https://<project-name>.pages.dev`.
4. Use browser developer tools -> Network to confirm API requests go to the Render URL, not localhost.
5. Test after the Render API is awake. The first request after inactivity can take about a minute.
6. Try client-side routes directly in a new tab. Pages falls back to `index.html` for SPAs when no top-level `404.html` is present; do not add a top-level 404 file unless you intend to change that behavior. See [Pages SPA routing](https://developers.cloudflare.com/pages/configuration/serving-pages/).

## Troubleshooting

- **Build cannot find package files:** check the root directory and lockfile are both under `client-app`.
- **No output files found:** check the output directory is `dist/client-app/browser`, relative to the configured Pages root.
- **Angular CLI/Node engine error:** set `NODE_VERSION` to `24` and redeploy.
- **CORS error:** check the browser's actual Pages origin and make Render `FrontendOrigin` match it exactly; redeploy the API after changing it.
- **Network request still targets localhost:** search all of `client-app/src`, replace every occurrence, and push to trigger a rebuild.
- **Pages loads but API is slow once:** Render's Free web service may be waking from idle; wait and retry.

## Official references

- [Cloudflare Pages limits](https://developers.cloudflare.com/pages/platform/limits/)
- [Pages Git integration](https://developers.cloudflare.com/pages/get-started/git-integration/)
- [Pages build configuration](https://developers.cloudflare.com/pages/configuration/build-configuration/)
- [Pages SPA routing](https://developers.cloudflare.com/pages/configuration/serving-pages/)
- [Cloudflare Angular deployment guidance](https://developers.cloudflare.com/pages/framework-guides/deploy-an-angular-site/)
