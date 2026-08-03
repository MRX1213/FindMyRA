# API overview

Base path: `/api/v1`

## Authentication (development)

| Method | Path | Auth | Description |
|--------|------|------|-------------|
| GET | `/auth/dev/users` | None | List seeded development users |
| POST | `/auth/dev/login` | None | Issue JWT + refresh token for a seeded user ID |
| POST | `/auth/refresh` | None | Rotate refresh token |

## Users

| Method | Path | Auth | Description |
|--------|------|------|-------------|
| GET | `/users/me` | Bearer | Current user profile and active assignment summary |

## Supply requests

| Method | Path | Auth | Description |
|--------|------|------|-------------|
| GET | `/supply-items` | Bearer | Active supply catalog and per-item maximum quantity |
| POST | `/supply-requests` | Student | Create a request with a 16 KiB body limit, at most 20 typed line items, and 500 normalized note characters; unsafe controls are rejected and section is derived server-side. Limited per student account to one request per UTC calendar day and two per ISO week (Monday 00:00 UTC reset); quota failures return `429` and `Retry-After`. |
| GET | `/supply-requests` | Bearer | Paginated list scoped by role and assignments |
| GET | `/supply-requests/{id}` | Bearer | Request detail with object-level authorization |
| PUT | `/supply-requests/{id}/fulfillment` | Assigned RA | Mark a visible, non-terminal request fulfilled; returns the completed request and is idempotent for an already completed request |

## Conversations and REST chat

| Method | Path | Auth | Description |
|--------|------|------|-------------|
| GET | `/conversations` | Bearer | List active memberships plus groups manageable by an in-scope RD/admin |
| GET | `/conversations/section-group-options` | RA/RD/Admin | List active assignment-scoped sections and server-derived creation-limit state |
| POST | `/conversations/section-groups` | RA/RD/Admin | Create a section group within assignment scope; an RA may own one active group, while an RD has no numeric limit inside assigned halls |
| GET | `/conversations/{id}/members` | RA/RD/Admin | List active members and students currently eligible for the group's section |
| POST | `/conversations/{id}/members` | RA/RD/Admin | Add a role-permitted active user who is eligible for the group's section |
| DELETE | `/conversations/{id}/members/{userId}` | RA/RD/Admin | Remove a role-permitted member under group-management rules |
| GET | `/conversations/{id}/messages?page=1&pageSize=50` | Member/RD/Admin | List 1–100 non-deleted messages in chronological order; RD/Admin oversight applies only to in-scope groups |
| POST | `/conversations/{id}/messages` | Member/RD/Admin | Send a trimmed text message (1–4000 characters); RD/Admin oversight applies only to in-scope groups |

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

Future milestones will add assignment administration, remaining supply status transitions, vacuum/equipment reservation APIs, announcements, tasks, and notification preferences. SignalR real-time delivery will later complement the current REST chat API at `/hubs/messaging`.
