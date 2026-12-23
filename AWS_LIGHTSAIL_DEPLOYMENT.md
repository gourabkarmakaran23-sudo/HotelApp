# AWS Lightsail Deployment Runbook

This runbook deploys the Angular frontend and ASP.NET Core API as Docker containers on one AWS Lightsail Ubuntu instance. PostgreSQL runs as a separate managed AWS database, and Caddy obtains and renews HTTPS certificates for the domain.

```text
Browser -> Route 53 DNS -> Lightsail static IP -> Caddy (HTTPS)
                                                -> Angular/Nginx
                                                    -> /api -> .NET API
                                                                  -> managed PostgreSQL
```

The Angular app and API share one domain. The production API URL is `/api`, so browser CORS is not needed for this layout. Do not expose the API or database ports directly to the internet.

## 1. Decisions and AWS prerequisites

Before creating billable resources, decide:

- The AWS region closest to the hotel and its users. For Kolkata/West Bengal/Odisha, start with **Asia Pacific (Mumbai), `ap-south-1`**: it is the India region currently listed for Lightsail. Hyderabad (`ap-south-2`) is an AWS region, but is not on Lightsail's current supported-region list. Confirm availability for both Lightsail and its managed database in the console, and test latency from actual hotel locations. See [Lightsail Regions](https://docs.aws.amazon.com/lightsail/latest/userguide/understanding-regions-and-availability-zones-in-amazon-lightsail.html) and [AWS Regions](https://docs.aws.amazon.com/global-infrastructure/latest/regions/aws-regions.html).
- The production hostname. The domain `gsinfotech.online` is already registered; use `app.gsinfotech.online` for the application. Do not register or buy the domain again.
- Whether to create an empty production database or migrate existing PostgreSQL data. The migration paths are different; see section 7.
- A monthly budget that includes the instance, database, storage/backups, data transfer, domain renewal, and taxes.

Enable MFA on the AWS account, add a billing budget/alert, and use an SSH key. Prices and Lightsail/database availability vary by region; verify the current total in the AWS console before creating resources.

Route 53 can host DNS for `gsinfotech.online` even if another company registered it. Route 53 DNS is global; the app instance and database remain in `ap-south-1`.

### Approximate monthly budget for this setup

The estimate below uses the **$24/month 4 GB Lightsail instance shown in the Mumbai console**, AWS's listed standard managed database prices, and a rough conversion of **US$1 = ₹90**. It is an estimate, not an AWS quote; use the current Mumbai console price and your AWS invoice for the final amount.

| Item | Estimate |
|---|---:|
| Lightsail 4 GB instance (2 vCPU) | $24 ≈ ₹2,160/month |
| Lightsail managed PostgreSQL, standard 2 GB plan (encrypted, 80 GB SSD) | $30 ≈ ₹2,700/month |
| Route 53 standard hosted zone, if you move DNS to AWS | $0.50 ≈ ₹45/month, plus query charges (usually small at low traffic) |
| GoDaddy domain `gsinfotech.online` | ₹125 already paid for the first year; not another AWS charge. Check GoDaddy's renewal price. |
| Optional Lightsail snapshots | $0.05 per GB-month of snapshot data stored; amount depends on actual snapshot size/retention |

**Expected baseline:** about **₹4,860/month before tax**, using GoDaddy DNS and excluding optional snapshots. If you instead use Route 53 DNS, the baseline is about **₹4,905/month before tax**. A 40 GB snapshot would add roughly $2 (₹180) per month; actual snapshot storage can differ. The domain's ₹125 is already paid, so it is not part of the monthly AWS bill.

I recommend the 2 GB database tier for real hotel records because AWS lists its standard 1 GB tier as **not data-encrypted**, while the 2 GB standard tier is encrypted. The $30 estimate is for standard availability, not high availability. Lightsail high-availability database pricing is higher. The database includes its listed storage and 100 GB transfer allowance; excess outbound data transfer, larger plans, taxes/GST, and bank foreign-exchange fees can increase the bill. Mumbai Lightsail instance transfer allowance is region-adjusted; your screen shows 2 TB for the selected instance.

For the lowest DNS cost, keep DNS at GoDaddy and add the `app` A record there; you do not need a Route 53 hosted zone. Route 53's hosted-zone and query prices are listed at [Route 53 pricing](https://aws.amazon.com/route53/pricing/); Lightsail instance, database, and snapshot prices are listed at [Lightsail pricing](https://aws.amazon.com/lightsail/pricing/).

### Monthly AWS billing versus yearly domain renewal

- **AWS does not require you to manually renew the Lightsail plan each month.** AWS automatically charges the account's default payment method at the beginning of the month for billable usage from the previous month. Review the invoice under **Billing and Cost Management → Payments**. If a charge fails, update the payment method and pay any outstanding invoice there. See [AWS payment processing](https://docs.aws.amazon.com/awsaccountbilling/latest/aboutv2/manage-making-a-payment.html).
- Your instance and managed database continue to incur charges while they exist. Stopping the Lightsail instance does **not** stop its billing. To stop recurring AWS charges, first back up/export anything you need, then delete the AWS resources you no longer want. Deleting a database can permanently remove its data; retained snapshots, Route 53 hosted zones, or other resources may still incur charges, so check the resource lists and bill after cleanup.
- **GoDaddy domain renewal is separate from AWS.** Your ₹125 purchase covers the first year according to your order; check the renewal price and auto-renew setting in GoDaddy. If the domain expires, its DNS/name may stop working, so `app.gsinfotech.online` may no longer be reachable even while the Lightsail server is still running.

### After AWS signup: exact console sequence

Do these steps in order. AWS menu labels can change slightly; use the AWS Console search box if a service is not in the navigation. Do not send AWS passwords, MFA codes, access keys, database passwords, or private SSH keys in chat.

1. **Secure the account.**
   - Sign in at the AWS Management Console using the account owner's email.
   - Open the account menu and turn on MFA for the root user.
   - Create a separate administrator using IAM Identity Center, turn on MFA for that user, and use it for normal console work. Do not create root access keys or use the root login for deployments.
   - Add a payment method and confirm the account has no billing or identity-verification hold.
   - **Read the signup button carefully:** the page shown during signup says **Upgrade account** and explicitly agrees to AWS pay-as-you-go pricing. Selecting it changes/activates paid billing. AWS then bills for billable services/resources you create and use; it is not a fixed hosting-only charge. Adding a card for signup verification alone may result in a temporary bank authorization hold (AWS says typically about USD $1 or equivalent), which is pending rather than a final service charge and is released by the bank after verification. The page may also ask for bank/OTP verification. See [AWS payment validation and temporary holds](https://repost.aws/knowledge-center/accepted-payment-methods).
   - If you want to remain on an AWS Free plan, do not click **Upgrade account** until you have read the [current Free Tier terms](https://aws.amazon.com/free/free-tier-faqs/) and decided to switch. AWS Free-plan credits/limits are not a guarantee that every Lightsail, database, domain, backup, or usage charge will be free. If you choose UPI AutoPay instead of a card, review the recurring-payment mandate amount and terms before approving it.
2. **Set a spending alert before creating resources.**
   - Open **Billing and Cost Management → Budgets → Create budget**.
   - Choose a monthly cost budget, enter a limit you are comfortable with, and add your email for actual and forecasted spend notifications.
   - A budget alerts you; it does not automatically stop resources or guarantee a maximum bill.
3. **Choose the application region.**
   - In the console's region selector, choose **Asia Pacific (Mumbai), `ap-south-1`**.
   - Use this same region for the Lightsail VM and database. Route 53 registration/DNS is global.
4. **Configure the domain you already own.**
   - Use `app.gsinfotech.online` as the app address. You do not need to transfer the domain to AWS.
   - If you bought the domain in Route 53, open **Route 53 → Hosted zones** and check for `gsinfotech.online`. Route 53 may already have created its hosted zone. If the zone is missing, create one public hosted zone for `gsinfotech.online`, then make sure the registered domain's name servers match that zone.
   - If you bought it from another registrar and want AWS to manage DNS, create a **public hosted zone** named `gsinfotech.online` in Route 53. Copy the four Route 53 name servers shown for that zone, then sign in to the registrar and replace the domain's current name servers with those four values. Do not change nameservers until you have copied any existing DNS records you need (for example email/MX records).
   - **Recommended for your current setup:** keep DNS at GoDaddy to avoid the Route 53 hosted-zone fee. You do not need a Route 53 hosted zone. Add an `A` record in GoDaddy for host `app` pointing to the Lightsail static IPv4 after you create the static IP in step 6.
   - Route 53 charges separately for a hosted zone and DNS queries. See [creating a Route 53 public hosted zone](https://docs.aws.amazon.com/Route53/latest/DeveloperGuide/CreatingHostedZone.html).
5. **Create the Lightsail server.**
   - Open **Lightsail → Create instance** and confirm the location is Mumbai.
   - Choose **Linux/Unix → OS only → Ubuntu LTS**. Choose a plan with at least 4 GB RAM for the initial combined Angular/API/proxy deployment; review the current monthly charge before creating it.
   - Name it (for example `hotel-app-prod`), select an SSH key, and choose **Create instance**. See [AWS's Lightsail instance walkthrough](https://docs.aws.amazon.com/lightsail/latest/userguide/getting-started-with-amazon-lightsail.html).
6. **Give the server a stable IP and lock down its firewall.**
   - In Lightsail, open **Networking → Create static IP**, select the instance, attach the IP, and record its IPv4 address.
   - Open the instance's **Networking/Firewall** settings. Allow TCP 80 and 443 from the internet. Restrict SSH (TCP 22) to your own current public IP if possible.
   - Do not add inbound rules for API port 8080 or database port 5432. See [Lightsail static IPs](https://docs.aws.amazon.com/lightsail/latest/userguide/lightsail-create-static-ip.html).
7. **Create the managed PostgreSQL database.**
   - In Lightsail (still Mumbai), open **Databases → Create database** and select PostgreSQL.
   - Choose a PostgreSQL major version compatible with the database you will migrate, choose a plan and backup retention, and review the monthly price.
   - Prefer private mode so the database is reachable only from Lightsail resources in the same region. If the console requires public mode for your selected setup, restrict allowed IP addresses to the server's static IP and never allow all IPs.
   - Create the database, wait until its status is available, then record its endpoint, port, database name, TLS instructions, and credentials in a password manager. Treat the master password as an administrative credential; create a separate least-privilege app login for the API.
   - Enable automatic backups and schedule a restore test. If Lightsail does not offer a suitable PostgreSQL version/plan in the selected region, use Amazon RDS PostgreSQL in Mumbai instead. See [Lightsail managed databases](https://docs.aws.amazon.com/lightsail/latest/userguide/amazon-lightsail-databases.html).
8. **Point the domain to the static IP.**
   - In **Route 53 → Hosted zones → gsinfotech.online → Create record**, create a simple `A` record with record name `app` and value equal to the Lightsail static IPv4 address. This creates `app.gsinfotech.online`. If you kept DNS with your registrar, add the same `A` record there instead.
   - Do not create the record until the Lightsail static IP is attached. Do not use the instance's temporary IP.
   - Wait until `app.gsinfotech.online` resolves to the static IP before starting Caddy/HTTPS. DNS changes can take time to propagate. See [creating Route 53 records](https://docs.aws.amazon.com/Route53/latest/DeveloperGuide/resource-record-sets-creating.html).
9. **Pause and verify before deploying.**
   - Confirm the server is **Running**, its static IP is attached, the DNS `A` record points to that IP, the database is **Available**, and the database is not open to the public internet.
   - Check the AWS budget email and confirm the estimated recurring charges are acceptable.
   - Remember that a billing budget is an alert, not a spending cap. Stop/delete resources you are not using; deleting only the app container does not stop a running database or other billable AWS resource.
   - Then continue to sections 4–7 below to install Docker, migrate the existing PostgreSQL database, and start the app.

### Dependency security gate

Before exposing the app publicly, run `dotnet list HotelRestaurant.sln package --vulnerable --include-transitive` and resolve all high/critical findings. This branch replaces the vulnerable AutoMapper dependency with the MIT-licensed Mapster mapper and updates the affected Microsoft cryptography/OpenAPI dependencies. The latest local package scan reports no vulnerable NuGet packages; repeat the scan before each release.

## 2. Create AWS resources

1. In Lightsail, create an Ubuntu LTS instance in the chosen region. A 4 GB plan is a safer initial size when web, API, and proxy containers share one VM; monitor memory and resize if needed.
2. Attach a Lightsail static IP to the instance. Use the static IP for DNS, not the instance's temporary IP.
3. Create a managed PostgreSQL database in the same region if the required engine/version is available. Otherwise, use Amazon RDS for PostgreSQL. Prefer private connectivity and enable automated backups. Do not expose port 5432 to `0.0.0.0/0`.
4. Create a dedicated database and least-privilege application user. Save the endpoint and credentials in a password manager or AWS secret store; do not put them in the Angular app, Git, or a Docker image.
5. Restrict database access to the application instance/network. Require TLS and use the database provider's current CA/SSL instructions.
6. In the Lightsail networking/firewall settings, allow inbound TCP 80 and 443 from the internet. Allow SSH (TCP 22) only from trusted administrator IP addresses. Do not open the API's 8080 port or PostgreSQL's 5432 port publicly.

For ongoing deployments, use AWS Secrets Manager or Systems Manager Parameter Store with a supported least-privilege IAM retrieval mechanism. If the chosen Lightsail configuration cannot retrieve secrets using an instance role, use a root-owned, mode-600 `.env` file on the server as an interim option; do not place secrets in Git or shell history.

## 3. Verify the app hostname

1. Use `app.gsinfotech.online` consistently as the production hostname.
2. Confirm its `A` record points to the Lightsail static IP, either in Route 53 or in the registrar's DNS panel.
3. Check resolution from a terminal with `dig +short app.gsinfotech.online` (or `nslookup app.gsinfotech.online`). It should return the Lightsail static IP.
4. If using a DNS proxy service, use DNS-only mode during initial certificate setup. Caddy needs the hostname to resolve and inbound ports 80/443 to be reachable to obtain a certificate.

## 4. Prepare the Lightsail instance

1. Connect using the SSH key and update Ubuntu security packages.
2. Install Git, Docker Engine, and the Docker Compose plugin using their current official Ubuntu installation instructions. Keep Docker and the operating system patched.
3. Clone this repository and check out the deployment branch containing these Docker and configuration changes. Do not copy database credentials or private keys into the repository.
4. Create the production environment file from the template:

   ```sh
   cp .env.example .env
   chmod 600 .env
   ```

5. Edit `.env` on the server. Set `APP_DOMAIN=app.gsinfotech.online`, `CONNECTIONSTRINGS__DEFAULTCONNECTION` to the managed PostgreSQL Npgsql connection string, and `JWT_SIGNING_KEY` to a newly generated random secret (at least 64 characters). Keep the database TLS settings required by AWS. Do not use any previously committed database password or JWT key.
6. Restrict server access to trusted administrators. Users with Docker access can inspect container settings and environment; treat Docker administration as privileged access.

`.env.example` contains placeholders only. It is not a production secrets file. The root `.gitignore` excludes `.env` files.

For local development, store the local database connection and a development-only JWT signing key in .NET User Secrets (not in `appsettings.json`):

```sh
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "<local PostgreSQL connection string>" --project src/HotelRestaurant.Api/HotelRestaurant.Api.csproj
dotnet user-secrets set "JwtSettings:Key" "<new development-only random key>" --project src/HotelRestaurant.Api/HotelRestaurant.Api.csproj
```

Use separate, newly generated production credentials on AWS. Never reuse development secrets.

## 5. Build and container layout

The checked-in container configuration is:

- `Dockerfile.api`: builds the .NET 10 API runtime image and a separate EF migration image.
- `client-app/Dockerfile`: builds the Angular production bundle and serves it with Nginx.
- `client-app/nginx.conf`: serves Angular routes and proxies `/api/` to the API container.
- `compose.yaml`: runs the API, web server, Caddy gateway, and an opt-in one-shot database migration service.
- `deploy/Caddyfile`: enables HTTPS and proxies the domain to the web container.

Only Caddy publishes ports 80/443. The API listens on the private Compose network. A named volume keeps uploaded booking documents across container replacements, but it is not a backup and does not protect against loss of the server.

## 6. Database setup and migrations

The API reads `ConnectionStrings__DefaultConnection` and `JwtSettings__Key` from the process environment. The production `appsettings.json` contains no database password or JWT signing key. Development seed data and automatic migrations run only in Development. Production migrations are a deliberate one-time deployment step. Leave `CORS_ALLOWED_ORIGIN` empty for the default same-domain deployment; if the frontend is moved to another hostname, set it to that exact HTTPS origin.

### New, empty database

1. Confirm `.env` points to the new, empty production database.
2. From the repository directory, run the migration job before starting the API:

   ```sh
   docker compose --profile ops run --rm --build migrate
   ```

3. Confirm the command completes successfully. It applies the EF Core migrations included in the repository.

### Existing PostgreSQL data

1. Take a verified backup of the current database before changing anything.
2. Create an empty target database and application user in AWS.
3. Check that the AWS PostgreSQL major version is compatible with the source database. Stop app writes or schedule a maintenance window for the final export so the restored copy is consistent.
4. On a trusted machine with PostgreSQL client tools, create a custom-format export. These commands prompt for the password; do not add a password option or commit the dump:

   ```sh
   pg_dump --host <source-host> --port 5432 --username <source-user> --dbname <source-db> --format custom --file hotelapp.dump
   ```

5. Encrypt/protect the dump at rest and transfer it to the AWS target over SSH/SCP. Restore into the empty database using the AWS endpoint:

   ```sh
   pg_restore --host <aws-db-host> --port 5432 --username <aws-user> --dbname <aws-db> --no-owner --no-privileges hotelapp.dump
   ```

6. Confirm the restored database contains the expected tables, row counts, and `__EFMigrationsHistory`. Verify that the production code's EF migrations match that history.
7. Do **not** run the initial migration job against a restored schema unless you have checked that the migration history matches the code being deployed. If it does not match, stop and resolve the schema with a database backup and a migration plan first.
8. Test the restore against a separate database before pointing the live app to it. Remove temporary dumps securely after validation and retain the approved encrypted backup according to your retention policy.

Never run a migration against the only copy of production data. Take a managed snapshot/backup first and retain a rollback plan.

## 7. Start the application

1. Validate the Compose file without printing its resolved environment values:

   ```sh
   docker compose config --quiet
   ```

2. For a new empty database, complete the migration step in section 6.
3. Start the containers:

   ```sh
   docker compose up -d --build
   ```

4. Check status and logs. Review logs privately; do not paste logs containing tokens, connection strings, or guest data into tickets or public chats.

   ```sh
   docker compose ps
   docker compose logs --tail=100 api web gateway
   ```

5. Open `https://app.gsinfotech.online` in a browser and test login, reservations, check-in/out, room management, payments, and document uploads using test data.
6. Verify that HTTP redirects to HTTPS, the certificate is valid, API requests go to `/api`, and database port 5432 is not reachable from the public internet.

Swagger is enabled only in Development by the API. Do not enable it publicly in Production without an explicit access policy.

## 8. Backups and production data

- Enable managed PostgreSQL automated backups and snapshots, define a retention period, and regularly test restoring to a separate database.
- Booking documents are currently written to the API filesystem. The Compose volume survives container replacement but is stored on the Lightsail instance; back it up off-instance. Before relying on the app for live guest identity documents, plan a move to private S3 storage with encryption, access controls, retention rules, and backups.
- Do not store payment-card data in the application. Use a compliant payment provider and store only the provider's safe references/status.
- Add disk, memory, uptime, error, and database-capacity monitoring. Set an AWS billing budget and alerts.
- Keep SSH restricted, patch Ubuntu/Docker, and review access to the database, secret store, and Docker daemon.

## 9. Updating the app

For each release:

1. Review and test the code change and database migration in a non-production environment.
2. Back up the production database.
3. Pull the approved source revision onto the server.
4. Run the one-time migration job if the release contains new EF migrations:

   ```sh
   docker compose --profile ops run --rm --build migrate
   ```

5. Rebuild and restart services:

   ```sh
   docker compose up -d --build
   ```

6. Verify the app and logs, then retain the previous source revision and database backup until the release is stable.

## 10. Credential exposure and cleanup

Credentials previously committed to a public repository must be considered compromised. Rotate the database password and replace the JWT signing key before deployment; rotating the JWT key invalidates existing sessions. Removing a secret from the current branch does not remove it from old commits or other branches. Keep the old branch if needed, but revoke the old values; history rewriting is a separate coordinated cleanup and is not part of this deployment.

This branch removes the obsolete prompt file and alternative-hosting guides, adds ignore rules for local/generated files, and does not remove application features. Preserve existing business documents and feature code unless they are confirmed to be obsolete.

## 11. Go-live checklist

- [ ] AWS MFA and billing alerts are enabled.
- [ ] Lightsail static IP and domain DNS are configured.
- [ ] Only SSH from trusted IPs and public TCP 80/443 are open.
- [ ] Database is private/restricted, TLS is enabled, and backups/restores are tested.
- [ ] Database/JWT credentials are rotated and stored outside Git.
- [ ] `dotnet list HotelRestaurant.sln package --vulnerable --include-transitive` reports no unresolved high/critical advisories.
- [ ] Production build and EF migration job complete successfully.
- [ ] HTTPS and Angular-to-API requests work on the deployed hostname.
- [ ] Booking-document backups are off-instance; S3 migration is planned before live identity documents are relied on.
- [ ] Authentication, reservations, check-in/out, and tenant data access have been tested with non-production data.
- [ ] A rollback source revision and database restore procedure are available.
