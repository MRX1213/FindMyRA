# Passwordless email operations

This runbook covers the first public test without university SSO.

## Account policy

Email-code login supports:

1. **Pre-provisioned active accounts** (students with trusted placements, plus RA/RD/admin staff created through a trusted administrative process).
2. **First-time students** at an allowed school domain, who receive a code and become active `Student` accounts only after successful verification, then complete onboarding in the app.

At code-request time the API normalizes the email and looks up the account **before** queueing mail. An existing active account is classified as **Login**; an unknown allowed-domain address is classified as **Registration**. That purpose is stored on the challenge and drives Login versus Registration email wording. The unauthenticated HTTP response stays generic so callers cannot enumerate accounts. Inactive accounts remain denied (generic accept, no usable code). Verification re-checks live account state so a Login challenge never creates or overwrites an identity, and Registration creates a `Student` only when no account exists yet.

Email verification never assigns an RA/RD/admin role, never reactivates inactive accounts, and never creates a trusted housing or staff assignment from self-reported onboarding data. Housing Admins may still pre-generate students with official placements when trusted coverage is required before first login.

## Transactional email provider

Use a transactional provider that supplies authenticated SMTP credentials. Amazon SES, Postmark, SendGrid, and similar services fit the implemented SMTP adapter. A paid plan may not be necessary for 30–50 testers because providers commonly offer trial or low-volume tiers, but plan limits and pricing must be checked when the provider is selected.

On the provider side:

1. Verify the sending domain.
2. Publish the provider's SPF and DKIM DNS records.
3. Publish a DMARC policy, initially with reporting if desired.
4. Create a dedicated sender such as `no-reply@your-domain`.
5. Create restricted SMTP credentials for this application; do not reuse a personal mailbox password.
6. Confirm the provider permits the expected recipients and is not in sandbox mode.

The school login domain and the email sending domain may differ. `EmailLogin__AllowedDomains__0` controls who may sign in; `Email__FromAddress` controls the sender.

## Required production secrets and configuration

Set these in the hosting platform's secret/configuration store, not in Git:

```text
ASPNETCORE_ENVIRONMENT=Production
EmailLogin__AllowedDomains__0=school.edu
EmailLogin__CodeHashKey=<separate random secret, at least 32 characters>
Email__FromAddress=no-reply@your-domain
Email__FromName=FindMyRA
Email__Smtp__Host=<provider SMTP host>
Email__Smtp__Port=587
Email__Smtp__UseTls=true
Email__Smtp__Username=<provider credential>
Email__Smtp__Password=<provider secret>
```

Generate the code-HMAC secret independently from the JWT signing key, for example:

```bash
openssl rand -base64 48
```

For multiple approved school domains, add `EmailLogin__AllowedDomains__1`, `__2`, and so on.

## Built-in security behavior

- Cryptographically generated six-digit codes
- Ten-minute expiration
- One-time atomic consumption
- Maximum five failed verification attempts
- New challenges consume older usable challenges
- 60-second resend cooldown
- Five requests per normalized email per hour
- 20 requests per hashed source IP per hour
- Generic accepted response for known, unknown, and inactive accounts
- Eligible and ineligible requests use the same bounded in-process queue, so SMTP latency is not exposed by the HTTP response
- Keyed HMAC code storage; plaintext codes are never stored or logged
- Normal JWT and rotating refresh-token issuance after verification
- Development fixture login returns `404` in Production

If the API is behind a reverse proxy, set each trusted proxy address as `ReverseProxy__KnownProxies__0`, `ReverseProxy__KnownProxies__1`, and so on. Do not trust forwarded headers from arbitrary addresses. The per-IP controls use the post-forwarding `RemoteIpAddress`.

The queue intentionally holds plaintext codes only in process memory long enough for delivery; it never persists or logs them. If the API stops after accepting a request but before SMTP delivery, that queued message is lost and the tester must request another after the cooldown. Monitor worker delivery errors during the pilot.

## Privacy-safe delivery diagnostics

The `EmailCode*` structured events are server-private operational diagnostics. They contain only challenge ID (or null when the controller rejects a domain before issuing one), request trace ID, purpose, controlled reason, exception type and numeric SMTP status. No email, name, code, password, IP, hash of an identifier, message body, exception message or exception object is logged. Request trace IDs follow the server Activity across the in-memory queue; challenge IDs link retries and reused challenges. Restrict log access and retention: these IDs can still be correlated with private database records.

- `EmailCodeEligibilitySuppressed`: `domain` or `inactive` (the HTTP domain rejection remains 400; eligible inactive accounts still get generic 202).
- `EmailCodeCooldownSuppressed`, `EmailCodeEmailQuotaSuppressed`, `EmailCodeIpQuotaSuppressed`: every applicable gate is recorded; public responses and limits are unchanged.
- `EmailCodeConcurrentChallengeReused`: a concurrent challenge won; no second email is queued.
- `EmailCodeQueueAccepted`, `EmailCodeQueueRejected`: bounded in-memory admission or rejection (`full` / `exception`). Null-recipient inactive-account work remains queued for policy compatibility and is later suppressed, not sent. The 1,000-item queue now rejects overflow nonblockingly; it no longer silently drops a write while reporting success.
- `EmailCodeWorkerProcessing`, `EmailCodeWorkerSuppressed`: dequeued attempt or null-recipient skip.
- `EmailCodeSmtpAccepted`, `EmailCodeSmtpFailed`: sender returned from `SendMailAsync`, or failed with exception type and numeric SMTP status only. **SMTP accepted is not delivered**: it proves neither inbox arrival nor an Outlook Sent Items copy. Provider message trace/bounce/quarantine evidence is needed after acceptance. Worker shutdown cancellation is not reported as SMTP failure.

After an authorized push, server pull and rebuild (none performed by the diagnostics change), filter Ubuntu API logs with:

```bash
cd /opt/findmyra
docker compose --env-file .env.staging -f docker-compose.yml -f docker-compose.staging.yml \
  logs --since=30m --no-color api 2>&1 | grep -E 'EmailCode(EligibilitySuppressed|CooldownSuppressed|EmailQuotaSuppressed|IpQuotaSuppressed|ConcurrentChallengeReused|QueueAccepted|QueueRejected|WorkerProcessing|WorkerSuppressed|SmtpAccepted|SmtpFailed)'
```

Information logging must be enabled for `HousingApp.Application.Services.EmailLoginService`, `HousingApp.Api.Controllers.AuthController` and `HousingApp.Infrastructure.Identity.LoginCodeEmailWorker`. A worker event can race ahead of the admission log; correlate IDs rather than assuming cross-thread line order. An empty error search does not establish queueing or SMTP acceptance. The queue is not durable; a restart can lose accepted work.

## Development verification

Docker Compose includes Mailpit. Start the stack and inspect captured development messages:

```bash
docker compose up -d --build
```

- API health: `http://localhost:8080/health`
- Mailpit inbox: `http://localhost:8025`

Mailpit is local testing infrastructure only and must not be deployed as the production sender.

## Launch checklist

1. Replace the development JWT signing key, PostgreSQL password, and email-code HMAC key.
2. Set the real allowed school domain.
3. Configure and verify SMTP plus SPF/DKIM/DMARC.
4. Decide which testers are pre-provisioned with trusted placements versus first-time self-serve Students.
5. Apply EF migrations before traffic is enabled (includes student onboarding profile columns).
6. Request and verify a code using a disposable real account; confirm a new Student can complete onboarding without gaining a trusted housing assignment.
7. Confirm invalid, expired, replayed, and inactive-account codes fail.
8. Confirm `/api/v1/auth/dev/users` and `/api/v1/auth/dev/login` return `404`, and that the mobile demo picker stays off unless `ENABLE_DEV_LOGIN=true`.
9. Monitor `auth.email_code_requested`, `auth.email_code_verified`, and delivery-failure audit/log events without recording codes.
10. Periodically delete expired challenge rows according to the project's privacy-retention policy; a seven-day operational retention is sufficient for this test unless legal requirements specify otherwise.

## Future SSO linking

`users.NormalizedEmail` stores a trimmed lowercase email and has a unique database index. Future university SSO must reconcile a verified school email to that existing row and then attach the university subject identifier; it must not create a duplicate account merely because the SSO subject is new.
