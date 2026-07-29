# Data model

Initial PostgreSQL schema supports one university with multiple halls, sections, and time-bounded assignments.

## Core identity and housing

| Entity | Purpose |
|--------|---------|
| `User` | Platform user with role and university identifier |
| `ResidenceHall` | Physical hall with campus |
| `Section` | RA/student section within a hall |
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
