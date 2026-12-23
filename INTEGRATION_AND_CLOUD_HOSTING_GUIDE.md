# Hotel App Integrations and Cloud Hosting Guide

**Pricing reference date:** December 20, 2026. Provider prices, taxes, exchange rates, and product availability can change; confirm them before purchasing.

For the complete domain-to-Docker deployment walkthrough tailored to this repository, see [HOSTING_DEPLOYMENT_STEP_BY_STEP.md](./HOSTING_DEPLOYMENT_STEP_BY_STEP.md).

For a no-custom-domain free-tier test deployment, see [FREE_HOSTING_TEST_GUIDE.md](./FREE_HOSTING_TEST_GUIDE.md) and its separate [Neon](./NEON_FREE_POSTGRES_SETUP.md), [Render](./RENDER_FREE_API_SETUP.md), and [Cloudflare Pages](./CLOUDFLARE_PAGES_FREE_SETUP.md) setup guides.

## 1. Recommended architecture

The application currently uses an Angular frontend, an ASP.NET Core API, and PostgreSQL. Keep the provider-specific integrations behind application interfaces so booking and billing logic does not depend directly on Razorpay, Meta, or an OTA:

```text
Guest / hotel staff
       |
Angular app (static hosting)
       |
ASP.NET Core API
  |         |            |
Payments  Messaging   Channel manager
       |
PostgreSQL (private network)
       |
Object storage for documents and images
```

In the application layer, define contracts such as `IOnlinePaymentGateway`, `IMessageProvider`, and `IChannelManager`. Put Razorpay, WhatsApp, email/SMS, and channel-manager clients in Infrastructure. Keep controllers thin.

Use an outbox or background queue for notifications and OTA updates. Commit the booking/payment first, then process the external request with retries. A provider outage should not lose a booking.

## 2. Payment gateway integration

### Suggested first provider

For Indian customers, begin by evaluating Razorpay; compare its final merchant terms with Cashfree or PayU before selecting a provider.

### Suggested payment flow

1. Angular requests an order from the API, including the booking/invoice identifier.
2. The API loads the booking, validates the balance and currency, and creates an order with the gateway using a server-side secret.
3. Angular opens the provider’s hosted checkout.
4. The API verifies the signed checkout response. It must not trust a browser success message alone.
5. A signed webhook confirms the final provider status. Process webhook events idempotently because providers retry delivery.
6. Update the payment, invoice balance, and booking state in a database transaction.

Possible API routes:

- `POST /api/payments/order` — validate and create a gateway order.
- `POST /api/webhooks/razorpay` — validate the webhook signature and reconcile its event.

Extend the payment data model with provider name, provider order/payment IDs, currency, status, idempotency key, and refund reference as needed. Keep the existing cash/manual payment flow. Never store card numbers, CVVs, or gateway secret keys in the browser or database.

Razorpay currently lists a **2% fee per successful domestic transaction**, plus **18% GST on the fee**, with no setup fee or annual maintenance charge. For ₹1,00,000 of successful domestic transactions, that is approximately ₹2,000 in fees plus ₹360 GST, or ₹2,360 total. Actual merchant terms can vary. See [Razorpay pricing](https://razorpay.com/pricing/).

## 3. WhatsApp, SMS, and email

### WhatsApp

Use Meta’s WhatsApp Cloud API directly to avoid an extra intermediary fee, or use a provider such as Twilio if managed onboarding and tooling are worth the additional cost.

Recommended hotel messages:

- Booking confirmation and changes
- Payment confirmation or payment link
- Pre-arrival/check-in instructions
- Cancellation and refund updates

Collect and record guest opt-in. Business-initiated messages generally need approved templates; free-form replies are restricted to the customer-service window. Meta charges for delivered business messages based on message category and the recipient’s country. Check the current [Meta WhatsApp rate cards](https://developers.facebook.com/documentation/business-messaging/whatsapp/pricing/).

Twilio lists an additional **$0.005 per WhatsApp message**, on top of Meta’s applicable message fees. See [Twilio WhatsApp pricing](https://www.twilio.com/en-us/whatsapp/pricing/).

### Other messaging

Use the same `IMessageProvider` boundary for email and SMS. For Indian SMS, confirm the provider’s TRAI DLT registration and template requirements. Messages should be queued after the booking transaction commits, and delivery status should be recorded for troubleshooting.

## 4. OTA integration

For Booking.com, Agoda, Expedia, and other OTAs, a channel manager is usually the practical first integration. It handles room/rate mapping, availability, restrictions, and reservation updates across multiple channels.

Direct OTA connections require partner onboarding, API certification, ongoing API maintenance, and reliable synchronization of new, changed, and cancelled reservations. Booking.com currently says it has paused onboarding new connectivity providers and advises individual properties to connect through a channel manager. Check its current [connectivity partnership page](https://connect.booking.com/) and [API documentation](https://developers.booking.com/connectivity/docs/).

Before selecting a channel manager, confirm:

- It supports the OTAs your target hotels already use.
- Its API supports reservation creation, modification, cancellation, rate/availability updates, and reconciliation.
- You can map each property’s room types, rate plans, taxes, and cancellation rules.
- Its commercial terms, support, and sandbox access fit your rollout.

Channel-manager subscriptions and OTA commissions are contract-specific and are **not included** in the hosting estimate below.

## 5. Low-cost cloud hosting

### Small deployment to start with

- **Angular:** Cloudflare Pages or Cloudflare’s static asset hosting.
- **.NET API:** A Linux DigitalOcean Droplet, deployed as a Docker container behind HTTPS.
- **PostgreSQL:** DigitalOcean Managed PostgreSQL in the same available region as the API.
- **Documents/images:** Object storage such as Cloudflare R2; avoid relying on a single API server’s local disk for guest documents.
- **DNS and TLS:** Point `app.yourdomain` to the frontend and `api.yourdomain` to the API. Configure HTTPS and production CORS origins.

Use the closest region available for the API and database, keep PostgreSQL private (not open to the public internet), and configure spend alerts. This small setup has a single API server and is not highly available; business-critical deployments need redundancy and tested recovery.

### Approximate monthly infrastructure cost

| Component | Example configuration | Listed price |
|---|---|---:|
| Static frontend | Cloudflare free plan; static asset requests are free | $0 |
| API server | DigitalOcean Basic Droplet, 2 GiB RAM / 1 vCPU | $12/month |
| Managed PostgreSQL | 1 GiB / 1 vCPU plus 10 GiB storage | About $17.30/month |
| Domain | Porkbun `.in` | $7.83/year |
| Domain alternative | Porkbun `.com` | $11.81/year |

The database estimate uses DigitalOcean’s listed $15.15/month node price plus 10 GiB of storage at $0.215/GiB/month. The subtotal for the API and database is approximately **$29.30/month**, before taxes, backups, logs, additional storage, and usage-based services. Budget roughly **$30–45/month** for a small initial deployment, then check actual billing. At an illustrative ₹90/USD, this is about **₹2,700–₹4,050/month**; the exchange rate and applicable taxes will differ.

Cloudflare R2 lists 10 GB/month of storage in its free tier, with additional storage listed at $0.015/GB/month; request charges and limits also apply. See [Cloudflare pricing](https://developers.cloudflare.com/workers/platform/pricing/).

Prices above are examples, not a production quote. A single VM with PostgreSQL installed on the same VM can cost less, but failure of that VM takes down both the API and database. For live hotel bookings, a managed database and tested backups are safer.

## 6. Buying a domain

Porkbun currently lists `.in` at $7.83/year and `.com` at $11.81/year. Its `.in` listing warns that the registrant must provide verifiable contact details under registry requirements. Compare the renewal price, taxes, DNS controls, support, and transfer fees with Indian registrars such as BigRock or other providers; do not choose only by a first-year promotional price.

- India-focused property/business: consider `hotelname.in`.
- Broader product/company presence: consider `hotelname.com`.

See [Porkbun `.in` pricing and requirements](https://porkbun.com/tld/in) and its [domain price list](https://porkbun.com/products/domains).

## 7. Deployment and security checklist

- Move the app to supported framework versions before public launch.
- Use environment-specific frontend API URLs; do not deploy `localhost` URLs.
- Keep database credentials, JWT signing keys, and gateway/API tokens in a cloud secret manager or protected environment variables, never in source control.
- Rotate any real credentials that have already been committed.
- Configure production HTTPS, CORS, authentication, rate limiting, and audit logging.
- Keep PostgreSQL private; enable automated backups and test restoring them.
- Store guest documents in object storage with access controls and retention rules.
- Run schema migrations as a controlled deployment step rather than allowing multiple production instances to race at startup.
- Test hotel/tenant isolation, payment retries, duplicate webhook delivery, refunds, and OTA reservation changes before launch.
- Set up error monitoring, uptime checks, spend alerts, and a rollback procedure.

### Framework support

The backend targets .NET 10 LTS and the frontend targets Angular 21 LTS. Keep both frameworks and their dependencies on supported patch releases, and recheck the [Microsoft .NET support policy](https://dotnet.microsoft.com/en-us/platform/support/policy/dotnet-core) and [Angular release support table](https://angular.dev/reference/releases) before deployment.

## 8. Suggested implementation order

1. Upgrade frameworks, externalize secrets, and prepare staging/production configuration.
2. Deploy the app and PostgreSQL with HTTPS, backups, and monitoring.
3. Add Razorpay order creation, signature verification, webhooks, and refund handling.
4. Add WhatsApp transactional templates and delivery-status processing.
5. Choose a channel manager with the target hotel and implement its room/rate mapping and reservation synchronization.
