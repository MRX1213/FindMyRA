# API overview

Base path: `/api/v1`

## Authentication

| Method | Path | Auth | Description |
|--------|------|------|-------------|
| POST | `/auth/email-code/request` | None | Normalize email, classify Login (existing account) vs Registration (unknown allowed-domain) server-side, then queue tailored code email; returns `202` with a generic response for known, unknown, and inactive accounts (no existence leak) |
| POST | `/auth/email-code/verify` | None | Revalidate challenge purpose and live account state, then consume a valid challenge/code and issue the normal JWT + rotating refresh token; Registration creates an active `Student` only when no account exists; Login never overwrites role/profile/assignment; invalid, expired, replayed, inactive, or attempt-locked codes return `401` |
| POST | `/auth/refresh` | None | Rotate refresh token |
| GET | `/auth/dev/users` | None (Development only) | List active development users, including accounts provisioned by Housing Admin |
| PUT | `/auth/dev/users/{id}/role` | None (Development only) | Change an existing development account between Student, RA, RD, and HousingAdmin; this changes only the role and does not create assignments |
| POST | `/auth/dev/login` | None (Development only) | Issue JWT + refresh token for a seeded user ID |

Email challenges expire after 10 minutes, are one-time-use, and allow at most five failed verification attempts. A 60-second resend cooldown, five requests per email per hour, and 20 requests per source IP per hour supplement the global API limiter. Issuing a new challenge consumes older unconsumed challenges. Codes are generated cryptographically and only a keyed HMAC is stored. The allowed domain list is server configuration; the client is not trusted to enforce it. Self-registration never assigns RA/RD/HousingAdmin roles, never reactivates inactive accounts, and never creates a trusted `HousingAssignment`.

## Users

| Method | Path | Auth | Description |
|--------|------|------|-------------|
| GET | `/users/me` | Bearer | Current user profile, onboarding flags, optional self-reported housing, and active trusted assignment summary |
| PUT | `/users/me/onboarding` | Bearer (Student) | Persist first/last name, Freshman/Upperclassman standing, and optional catalog-validated self-reported housing; `complete=true` finishes onboarding without creating trusted placements |

## Housing catalog

| Method | Path | Auth | Description |
|--------|------|------|-------------|
| GET | `/housing-catalog` | Bearer | Cascading residence → floor → room → space options for self-reported onboarding. Freshman → exactly two residences (never auto-selected): Fezermayer (display label; stable code `fesermayer`; Floors 1–3, 31 rooms / 124 spaces from verified physical identifiers; floors inferred from 1xx/2xx/3xx — see `docs/fixtures/fezermayer-catalog-verified.json`) and Livingston-Alexander House (stable code `livingston-alexander`; Floors 1–3, 91 rooms / 176 spaces; plain A/B space codes with LA-prefix display labels such as `LA121A`; six one-sided rooms are incomplete screenshot evidence, not single-occupancy classification — see `docs/fixtures/livingston-alexander-catalog-verified.json`). Upperclassman → Dorn (Floors 1–3, 25 rooms / 93 spaces from verified physical identifiers; floors inferred from 1xx/2xx/3xx room prefixes — see `docs/fixtures/dorn-catalog-verified.json`). Screenshot-only inventories — omissions preserved, never invent spaces. Clients must require an explicit selection at every step (never auto-select sole options); changing residence/floor/room resets downstream choices. Self-reported choices never create trusted assignments. |

## Owner administration

Admin user management requires the active singleton **owner** (`IsOwner`), revalidated from the database—not merely a `HousingAdmin` role claim.

| Method | Path | Auth | Description |
|--------|------|------|-------------|
| GET | `/admin/users` | Owner | Search/paginated users |
| POST | `/admin/users` | Owner | Pre-create active Student/RA/RD with validated section or hall assignment; cannot grant Owner/HousingAdmin |
| PUT | `/admin/users/{id}` | Owner | Update display name, role, active flag, and placements with `confirmSensitiveChange` for sensitive edits; blocks owner lockout and privilege grants |
| GET | `/admin/student-accounts/placement-options` | Owner | List active residence halls and sections available for placement |
| POST | `/admin/student-accounts` | Owner | Pre-generate an active Student account from legal name, email, and section placement |

Local one-time operator bootstrap (not an HTTP route): `dotnet run --project backend/src/HousingApp.Api -- bootstrap-owner --email=... --confirm`.

Provisioned users currently receive a `pending:{email}` identity key. Passwordless login proves control of that email address by requiring the delivered one-time code; merely submitting an email address never authenticates a user. Development exposes the active-user selector and role editor under `/auth/dev/*`; all `/auth/dev/*` endpoints return `404` outside Development.

## Housing confirmation

| Method | Path | Auth | Description |
|--------|------|------|-------------|
| GET | `/housing-confirmations/pending` | RA / RD / Owner (scoped) | Pending self-reported placements in the actor’s configurable confirmation scope |
| POST | `/housing-confirmations/{userId}/confirm` | RA / RD / Owner (scoped) | Atomically map catalog self-report to a trusted section assignment; ambiguous mappings require `sectionId` |
| POST | `/housing-confirmations/{userId}/reject` | RA / RD / Owner (scoped) | Clear the pending self-report with audit |

## Supply requests

| Method | Path | Auth | Description |
|--------|------|------|-------------|
| GET | `/supply-items` | Bearer | Active supply catalog and per-item maximum quantity; Livingston-Alexander students (trusted assignment, or self-report only when unassigned) omit toilet paper (stable catalog id) because of community bathrooms |
| POST | `/supply-requests` | Student | Create a request with a 16 KiB body limit, at most 20 typed line items, and 500 normalized note characters; unsafe controls are rejected and section is derived server-side. Livingston-Alexander students cannot add toilet paper (`SUPPLY_ITEM_NOT_AVAILABLE_FOR_HOUSING`); trusted assignment wins over self-report. Limited per student account to one request per UTC calendar day and two per ISO week (Monday 00:00 UTC reset); quota failures return `429` and `Retry-After`. Historical toilet-paper lines remain readable/fulfillable. |
| GET | `/supply-requests` | Bearer | Paginated list scoped by role and assignments |
| GET | `/supply-requests/{id}` | Bearer | Request detail with object-level authorization |
| PUT | `/supply-requests/{id}/fulfillment` | Assigned RA | Mark a visible, non-terminal request fulfilled; returns the completed request and is idempotent for an already completed request |

## RA tasks

| Method | Path | Auth | Description |
|--------|------|------|-------------|
| GET | `/tasks` | RA | List work tasks assigned to the authenticated RA, ordered with open work first |
| PUT | `/tasks/{id}/completion` | Assigned RA | Mark an assigned, non-cancelled task completed; returns the task and is idempotent for an already completed task |

Task records already include optional related-entity fields so future task completion can attach photo submissions, forms, or other evidence without changing the RA navigation contract.

## Conversations and REST chat

| Method | Path | Auth | Description |
|--------|------|------|-------------|
| GET | `/conversations` | Bearer | List active memberships plus groups manageable by an in-scope RD/admin. Student–RA chats are assignment-provisioned; RA–RA direct and all direct-chat titles show the other participant. |
| GET | `/conversations/ra-collaboration-options` | RA | List active assigned buildings, eligible same-building RAs for groups, and campus-wide active RA direct-message targets |
| POST | `/conversations/building-ra-groups` | RA | Create a creator-managed group in the RA's assigned residence hall containing only selected active RAs assigned to that hall |
| POST | `/conversations/ra-directs` | RA | Create or reopen one idempotent direct conversation with another actively assigned RA |
| GET | `/conversations/section-group-options` | RA/RD/Admin | List active assignment-scoped sections and server-derived creation-limit state |
| POST | `/conversations/section-groups` | RA/RD/Admin | Create a section group within assignment scope; the first creation automatically includes every active student assigned to that section/zone, an RA may own one active group, while an RD has no numeric limit inside assigned halls |
| GET | `/conversations/{id}/members` | RA/RD/Admin | List active members and students currently eligible for the group's section |
| POST | `/conversations/{id}/members` | RA/RD/Admin | Add a role-permitted active user who is eligible for the group's section |
| DELETE | `/conversations/{id}/members/{userId}` | RA/RD/Admin | Remove a role-permitted member under group-management rules |
| GET | `/conversations/{id}/messages?page=1&pageSize=50` | Member/RD/Admin | List 1–100 non-deleted messages in chronological order; RD/Admin oversight applies only to in-scope groups |
| POST | `/conversations/{id}/messages` | Member/RD/Admin | Send a trimmed text message (1–4000 characters); RD/Admin oversight applies only to in-scope groups |
| PUT | `/conversations/{id}/messages/{messageId}` | Message sender | Edit only a non-deleted message sent by the authenticated user; records `editedAt` and enforces the same conversation access rules |

## Platform

| Method | Path | Auth | Description |
|--------|------|------|-------------|
| GET | `/health` | None | Health check including PostgreSQL |

## Error format

```json
{
  "code": "REQUEST_NOT_AUTHORIZED",
  "message": "You do not have permission to access this request.",
  "traceId": "..."
}
```

## Conventions

- UUID identifiers
- Pagination: `page`, `pageSize` (max 100)
- Async endpoints with cancellation tokens
- FluentValidation on request DTOs
- Swagger available in Development at `/swagger`

## Planned endpoints

Future milestones will add assignment administration, remaining supply status transitions, vacuum/equipment reservation APIs, richer task completion evidence, announcements, and notification preferences. SignalR delivers authorized generic `ChatChanged` hints at `/hubs/messaging`; REST remains the source of truth for message bodies and history (see `docs/realtime-chat-contract.md`).
