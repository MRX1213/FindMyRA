# Development roadmap

## Milestone 1 — Foundation (current)

- [x] Monorepo, Docker, PostgreSQL, EF Core schema
- [x] Dev authentication and current user API
- [x] Authorization infrastructure and tests
- [x] Flutter shell with role-aware navigation

## Milestone 2 — Housing and requests

- [ ] Housing and staff assignment management APIs
- [ ] Supply request create/list/status transitions
- [ ] RA task generation from submitted requests
- [ ] Mobile request flows connected to API

## Milestone 3 — Equipment and announcements

- [ ] Equipment checkout with concurrency control
- [ ] Announcement create/list by audience
- [ ] RD hall dashboards (read paths)

## Milestone 4 — Messaging

- [ ] Conversation REST endpoints
- [ ] SignalR hub with authorization
- [ ] Mobile chat UI

## Milestone 5 — Administration and hardening

- [ ] HousingAdmin CRUD for users, halls, assignments, catalog
- [ ] Expanded audit coverage
- [ ] Integration test suite for all critical authorization paths
- [ ] Production SSO via `IIdentityProvider`

## Milestone 6 — Notifications and polish

- [ ] Push notification integration
- [ ] Notification preference API
- [ ] Operational monitoring and deployment guides
