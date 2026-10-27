# Architecture

FindMyRA is a **modular monolith** designed for a single university initially, with clear module boundaries that can later be extracted into services if needed.

## High-level components

```text
┌─────────────────┐     HTTPS/REST      ┌──────────────────────────────┐
│  Flutter Mobile │ ◄──────────────────► │  HousingApp.Api (ASP.NET Core) │
│  iOS / Android  │     JWT Bearer       │  Controllers + Middleware      │
└─────────────────┘                      └──────────────┬───────────────┘
                                                        │
                        ┌───────────────────────────────┼───────────────────────────────┐
                        │         HousingApp.Application                               │
                        │  Use cases, DTOs, validators, authorization contracts        │
                        └───────────────────────────────┬───────────────────────────────┘
                                                        │
          ┌─────────────────────────────────────────────┼─────────────────────────────────────────────┐
          │                      HousingApp.Infrastructure                                            │
          │  EF Core, PostgreSQL, JWT dev auth, assignment authorization, audit logging               │
          └─────────────────────────────────────────────┬─────────────────────────────────────────────┘
                                                        │
                                               ┌────────▼────────┐
                                               │   PostgreSQL    │
                                               └─────────────────┘
```

## Backend modules

Logical modules map to domain areas:

| Module | Responsibility |
|--------|----------------|
| Identity | Users, dev auth, token issuance, future SSO integration |
| Housing | Residence halls, sections, housing and staff assignments |
| Requests | Supply requests and items |
| Tasks | RA/RD task generation and tracking |
| Inventory | Supply catalog |
| Equipment | Asset tracking and checkout |
| Announcements | Section and hall announcements |
| Messaging | Conversations and messages (REST + SignalR `ChatChanged` hints) |
| Notifications | User notification preferences |
| Auditing | Security and administrative audit events |

## Layering rules

- **Controllers** — HTTP concerns only; no business rules
- **Application services** — use cases and orchestration
- **Domain entities** — core business structure
- **Infrastructure** — persistence, auth provider implementations, external integrations
- **Authorization** — enforced server-side using role + active assignment checks

## Multi-campus readiness

Entities include `Campus` on residence halls and time-bounded assignments rather than permanent section IDs on users. Administrative scope can expand by assignment records without schema redesign.

## Real-time messaging (planned)

SignalR delivers generic chat change hints to eligible connections after successful REST commits. REST endpoints remain the source of truth for history and pagination.
