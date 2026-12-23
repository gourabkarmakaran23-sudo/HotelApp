# Neon Free PostgreSQL Setup for Hotel App Testing

**Checked:** December 22, 2026. See [Neon's current pricing and quotas](https://neon.com/pricing) before creating the project.

Use Neon for the test database rather than Render's Free Postgres. Render says its Free Postgres database expires after 30 days; Neon currently lists its Free plan as $0/month, permanent, and without a credit card requirement, subject to its resource limits.

## Neon Free limits to plan around

Current listed Free allowances include:

- 100 CU-hours per project.
- 1 GB storage per project, 20 GB total per account.
- 5 GB public network transfer per project.
- One manual snapshot; a short 6-hour history window.
- Compute scales to zero after 5 minutes idle.

These are testing quotas, not a backup/availability guarantee. Export test data you want to retain. Do not store real guest or payment information here.

## 1. Create the Neon project

1. Open [Neon Console](https://console.neon.tech/) and create/sign into an account.
2. Select **New Project**.
3. Give the project a test name, for example `hotelapp-test`.
4. Choose a region as close as practical to the Render API region. Neon region is fixed at project creation; check [Neon's region list](https://neon.com/docs/introduction/regions).
5. Use the default branch for this disposable test, or create a separate development branch if you want to reset/test schema changes independently.
6. Create the project. Keep its password and connection details private.

## 2. Get the database connection details

1. In the Neon Console, open the project and click **Connect**.
2. Select the branch, database, and role to use for this test.
3. Copy the generated `postgresql://...` URI temporarily to a secure local place. Do not commit it, put it in Angular, or paste it into a public issue/chat.
4. For this repository's initial test deployment, select the **direct** connection (turn Connection pooling off if the console initially shows the pooled endpoint). Its API currently runs EF migrations during startup; Neon recommends a direct endpoint for schema migrations. Once migrations are run as a separate controlled step, you can evaluate the pooled endpoint for API traffic.

### Convert Neon URL for this API's Npgsql setting

This project's `DefaultConnection` is consumed by Npgsql as a **keyword/value connection string**, not the `postgresql://` URI form. Do not paste the URI unchanged into `ConnectionStrings__DefaultConnection`.

Use its decoded host, database, username, and password to form:

```text
Host=<Neon pooled host>;Port=5432;Database=<database>;Username=<role>;Password=<password>;SSL Mode=VerifyFull;Channel Binding=Require
```

Use the host shown for the direct endpoint. URL-decode percent-encoded username/password characters before forming the Npgsql string. If values contain semicolons/quotes, build the string with `NpgsqlConnectionStringBuilder` rather than hand-concatenating; Npgsql documents connection-string quoting [here](https://www.npgsql.org/doc/connection-string-parameters.html).

Neon's [official .NET guide](https://neon.com/docs/guides/dotnet-npgsql) shows converting its URI into Npgsql settings and uses `SSL Mode=VerifyFull` with channel binding. It distinguishes pooled runtime connections from direct connections used for schema migrations. Do not weaken TLS to work around connection errors.

## 3. Add the connection string to Render

After creating the Render API service:

1. Open the Render API service's **Environment** settings.
2. Add:
   - Key: `ConnectionStrings__DefaultConnection`
   - Value: the Npgsql keyword/value string from above.
3. Save the setting and let Render redeploy.
4. Never put this value in `appsettings.json`, Dockerfile, Docker build arguments, Angular settings, or Git.

ASP.NET Core maps the double underscore `__` to a configuration section separator, so this overrides `ConnectionStrings:DefaultConnection`.

## 4. Confirm it works

1. Open the Render service's logs and check that the API starts without a PostgreSQL connection or migration error.
2. The current API startup applies migrations and can seed demo records if the database has no companies/hotels. This should happen only on the disposable test database.
3. Confirm the database usage remains under the Neon Free storage, compute, and transfer quotas.
4. If deploying a schema change, take care not to reset the default branch or drop test data inadvertently. Export anything important first.

## Troubleshooting

- **Authentication failed:** Recheck the selected Neon role and URL-decode user/password values.
- **Name/host resolution or TLS errors:** Copy the host exactly from Connect; use port 5432 and TLS values from Neon. Do not include angle brackets in the actual value.
- **Migration/pooled connection error:** Try the direct connection option from Neon Console for this test. Neon recommends a direct endpoint for migrations; use the pooler for application traffic if appropriate.
- **It pauses after inactivity:** This is expected on Free; the first request may wait for compute to resume.
- **Quota or project limit reached:** Review the plan dashboard, export test data, or reduce test activity. Do not assume free quotas are unlimited.

## Official references

- [Neon pricing and limits](https://neon.com/pricing)
- [Connect from any application](https://neon.com/docs/connect/connect-from-any-app)
- [Neon .NET/Npgsql guide](https://neon.com/docs/guides/dotnet-npgsql)
- [Neon EF Core guide](https://neon.com/docs/guides/dotnet-entity-framework)
- [Neon regions](https://neon.com/docs/introduction/regions)
- [Npgsql connection string parameters](https://www.npgsql.org/doc/connection-string-parameters.html)
