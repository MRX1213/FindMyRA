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

## Supply requests (partial)

| Method | Path | Auth | Description |
|--------|------|------|-------------|
| GET | `/supply-requests` | Bearer | Paginated list scoped by role and assignments |
| GET | `/supply-requests/{id}` | Bearer | Request detail with object-level authorization |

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

Future milestones will add full CRUD for assignments, equipment, announcements, conversations, messages, tasks, and notification preferences. SignalR hub will live outside versioned REST (`/hubs/messaging` planned).
