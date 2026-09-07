# API overview

Base path: `/api/v1`

## Authentication

| Method | Path | Auth | Description |
|--------|------|------|-------------|
| POST | `/auth/email-code/request` | None | Request a six-digit code for a pre-provisioned active account at an allowed school domain; returns `202` with a generic response for known and unknown accounts |
| POST | `/auth/email-code/verify` | None | Consume a valid challenge/code and issue the normal JWT + rotating refresh token; invalid, expired, replayed, or attempt-locked codes return `401` |
| POST | `/auth/refresh` | None | Rotate refresh token |
| GET | `/auth/dev/users` | None (Development only) | List active development users, including accounts provisioned by Housing Admin |
| PUT | `/auth/dev/users/{id}/role` | None (Development only) | Change an existing development account between Student, RA, RD, and HousingAdmin; this changes only the role and does not create assignments |
| POST | `/auth/dev/login` | None (Development only) | Issue JWT + refresh token for a seeded user ID |

Email challenges expire after 10 minutes, are one-time-use, and allow at most five failed verification attempts. A 60-second resend cooldown, five requests per email per hour, and 20 requests per source IP per hour supplement the global API limiter. Issuing a new challenge consumes older unconsumed challenges. Codes are generated cryptographically and only a keyed HMAC is stored. The allowed domain list is server configuration; the client is not trusted to enforce it.

## Users

| Method | Path | Auth | Description |
|--------|------|------|-------------|
| GET | `/users/me` | Bearer | Current user profile and active assignment summary |

## Student account provisioning

| Method | Path | Auth | Description |
|--------|------|------|-------------|
| GET | `/admin/student-accounts/placement-options` | Housing Admin | List active residence halls and sections available for a new student placement |
| POST | `/admin/student-accounts` | Housing Admin | Pre-generate an active Student account from legal name, university email, and section placement; rejects duplicate email addresses and creates no local password |

Provisioned users currently receive a `pending:{email}` identity key. Passwordless login proves control of that email address by requiring the delivered one-time code; merely submitting an email address never authenticates a user. The future University OIDC/SSO adapter must reconcile the verified SSO subject to the same pre-generated account by normalized university email. Development exposes the active-user selector and role editor under `/auth/dev/*`; all `/auth/dev/*` endpoints return `404` outside Development.

## Supply requests

| Method | Path | Auth | Description |
|--------|------|------|-------------|
| GET | `/supply-items` | Bearer | Active supply catalog and per-item maximum quantity |
| POST | `/supply-requests` | Student | Create a request with a 16 KiB body limit, at most 20 typed line items, and 500 normalized note characters; unsafe controls are rejected and section is derived server-side. Limited per student account to one request per UTC calendar day and two per ISO week (Monday 00:00 UTC reset); quota failures return `429` and `Retry-After`. |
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

Future milestones will add assignment administration, remaining supply status transitions, vacuum/equipment reservation APIs, richer task completion evidence, announcements, and notification preferences. SignalR real-time delivery will later complement the current REST chat API at `/hubs/messaging`.
