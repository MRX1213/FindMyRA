# Data model

Initial PostgreSQL schema supports one university with residential communities, physical halls, RA coverage sections, and time-bounded assignments.

## Core identity and housing

| Entity | Purpose |
|--------|---------|
| `User` | Platform user with role and university identifier |
| `ResidenceHall` | Physical hall/area with campus and residential-community grouping |
| `Section` | RA/student coverage area within a hall (for example, floor/side or townhouse area) |
| `HousingAssignment` | Time-bounded student-to-section assignment |
| `StaffAssignment` | Time-bounded RA/RD hall or section assignment |

Students do **not** store a permanent `SectionId` on the user record.

## Operations

| Entity | Purpose |
|--------|---------|
| `SupplyItem` | Catalog item (toilet paper, trash bags, …) |
| `SupplyRequest` | Student request with status workflow |
| `SupplyRequestItem` | Line items and quantities |
| `TaskItem` | Generated/assigned operational tasks |
| `Equipment` | Trackable assets such as vacuums |
| `EquipmentCheckout` | Checkout/return history |

`Equipment` uses optimistic concurrency via row version to prevent double checkout.

Supply requests enforce catalog quantities (including a 10-roll Toilet Paper maximum in Development) and an account-wide submission quota of one request per UTC calendar day and two requests per ISO week. PostgreSQL serializes quota checks per student with a transaction-scoped advisory lock so concurrent submissions cannot bypass the limits.

## Communication

| Entity | Purpose |
|--------|---------|
| `Announcement` | Hall or section announcements |
| `Conversation` | Direct or section group chats |
| `ConversationMember` | Membership and moderation |
| `Message` | Text messages only in v1 |

## Platform

| Entity | Purpose |
|--------|---------|
| `NotificationPreference` | Per-user notification settings |
| `AuditEvent` | Security and admin audit trail |
| `RefreshToken` | Hashed refresh token storage for dev auth |

## Status enumerations

- Supply requests: Submitted, Accepted, Rejected, InProgress, Completed, Cancelled
- Equipment: Available, CheckedOut, Maintenance, Lost, Retired
- Assignments: Pending, Active, Ended, Cancelled

See EF Core entity configurations under `backend/src/HousingApp.Infrastructure/Data/Configurations/`.
