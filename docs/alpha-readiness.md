# Alpha readiness checklist

FindMyRA is an **unofficial alpha**. It is not university-approved software and must not be presented as an official campus housing system.

## Status legend

- **Done**: implemented and covered by automated tests in this repository
- **Pending**: required before a broader alpha cohort or any production-like host
- **Blocker**: must be resolved before inviting real students beyond the owner

## Product and consent

| Item | Status | Notes |
| --- | --- | --- |
| Alpha testing label on login and settings/profile | Done | Mobile `AlphaNotice` |
| No false university endorsement | Done | Copy states unofficial / not approved |
| Privacy / consent note (non-legal) | Done | Short notice only; not a substitute for counsel-reviewed terms |
| Real-student data minimization | Pending | Prefer synthetic accounts for early alpha; avoid bulk PII imports |
| Owner email verified via OTP before inviting others | Blocker | Bootstrap creates the row; owner must complete email OTP login |

## Owner-admin security

| Item | Status | Notes |
| --- | --- | --- |
| Singleton owner identity (`IsOwner`) | Done | Filtered unique index + service checks |
| One-time local `bootstrap-owner` operator command | Done | Requires `--email` and `--confirm`; no public route |
| No default admin credentials / no startup auto-promotion | Done | Dev seed HousingAdmin is **not** owner |
| Admin APIs require active owner (DB revalidation) | Done | `RequireOwner` policy |
| Self-registration cannot elevate roles | Done | Always creates Student |
| Owner cannot grant Owner/HousingAdmin to others | Done | |
| Owner cannot self-demote / deactivate via admin APIs | Done | |
| Exact owner email domain exception (not all gmail.com) | Done | |
| Refresh sessions revoked after role/active changes | Done | |
| Dev auth endpoints 404 outside Development | Done (prior) | |

## Housing confirmation

| Item | Status | Notes |
| --- | --- | --- |
| Pending list + confirm/reject APIs | Done | `/api/v1/housing-confirmations/*` |
| RA section / RD hall / owner global scope | Done | Uses target mapped section/hall, not actor’s unrelated placement |
| Configurable AllowRa / AllowRd / AllowOwner | Done | `HousingConfirmation` options; owner account mgmt unaffected |
| Catalog → section mapping via `CatalogHouseCode` | Done | Ambiguous floors require explicit `sectionId` |
| Never fabricate unconfigured mappings | Done | |
| Atomic end obsolete assignments + chat reconcile | Done | Via existing assignment save + provisioner |
| Audit actor/target/old/new | Done | |

## Production / host configuration (before real cohort)

| Item | Status | Notes |
| --- | --- | --- |
| Strong independent JWT + email code secrets | Pending | Do not reuse examples; ≥32 char code hash key |
| SMTP and school login domains configured | Pending | `Email__*` and `EmailLogin__AllowedDomains` |
| Dev seed / demo auth disabled on host | Pending | Non-Development environment |
| Forwarded proxies configured if behind reverse proxy | Pending | `ReverseProxy:KnownProxies` |
| Postgres and Mailpit not publicly exposed | Pending | Firewall / compose bindings |
| Health endpoint remains minimal | Done | `/health` |
| Database backup before migration | Pending | Operator checklist |
| Migration + restore rehearsal | Pending | Rehearse on a copy, not live alone |
| Release flow: approved GitHub push → server pull/rebuild | Pending | No ad-hoc binary uploads |

## Explicit non-claims

- Passing automated tests does **not** mean the app is public-ready.
- Alpha is not a university launch.
- Do not disable school-domain restrictions or accept arbitrary email domains.

## Local owner bootstrap (development only)

After tests pass, on a local Development database only:

```bash
dotnet run --project backend/src/HousingApp.Api -- bootstrap-owner --email=ladizwasherum13@gmail.com --confirm
```

Then sign in with email OTP. Do not run this against a shared/production host from this checklist alone.
