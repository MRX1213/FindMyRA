# Development roadmap

## Milestone 1 — Foundation (current)

- [x] Monorepo, Docker, PostgreSQL, EF Core schema
- [x] Dev authentication and current user API
- [x] Authorization infrastructure and tests
- [x] Flutter shell with role-aware navigation

## Milestone 2 — Housing and requests

- [ ] Housing and staff assignment management APIs
- [x] Supply request catalog, create, and assignment-scoped list APIs
- [ ] Supply request status transitions and RA task generation
- [x] Mobile supplies form connected to the API
- [x] Separate mobile vacuum-request layout scaffold

## Milestone 3 — Equipment and announcements

- [ ] Vacuum/equipment reservation API and checkout concurrency control
- [ ] Announcement create/list by audience
- [ ] RD hall dashboards (read paths)

## Milestone 4 — Messaging

- [x] Membership-scoped conversation and message REST endpoints
- [x] RA-owned group creation (one active group maximum), RD unlimited in-hall creation, and assignment-scoped membership controls
- [ ] SignalR hub with authorization
- [x] Mobile conversation list, threads, and text composer
- [x] Mobile RA/RD group creation and eligible-student roster management

## Milestone 5 — Administration and hardening

- [ ] HousingAdmin CRUD for users, halls, assignments, catalog
- [ ] Expanded audit coverage
- [ ] Integration test suite for all critical authorization paths
- [ ] Production SSO via `IIdentityProvider`

## Milestone 6 — Notifications and polish

- [ ] Push notification integration
- [ ] Notification preference API
- [ ] Operational monitoring and deployment guides
