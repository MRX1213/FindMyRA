# Authorization model

Authorization combines **role checks** with **relationship-based access** derived from active housing and staff assignments.

## Roles

- `Student`
- `RA`
- `RD`
- `HousingAdmin`

Roles alone are insufficient. Every protected resource also checks assignment scope.

## Assignment rules

### Students

May access resources when:

```text
authenticated role = Student
AND active HousingAssignment exists for requested SectionId
AND assignment StartsAt <= now < EndsAt (or EndsAt is null)
AND assignment Status = Active
```

Students may only access their **own** supply requests.

### RAs

May access section-scoped resources when:

```text
authenticated role = RA
AND active StaffAssignment exists with matching SectionId
AND assignment is currently effective
```

### RDs

May access residence-hall resources when:

```text
authenticated role = RD
AND active StaffAssignment exists for the hall containing the section/resource
```

RD assignments may omit `SectionId` to represent hall-wide authority. In the Development Pitt–Bradford fixture, each community RD receives one hall-level assignment for every physical hall in that community; authorization does not inspect community or building names.

### Housing administrators

Have global administrative scope. Administrative mutations are audited.

## Examples

### Supply request access

An RA may read a supply request when the request's `SectionId` matches an active RA staff assignment.

An RA may mark that same in-scope supply request fulfilled. RAs cannot fulfill requests outside their active section assignment, and cannot fulfill rejected or cancelled requests.

A student may read the request only when `StudentId` equals their user ID.

### Conversation and group-chat access

Reading and sending direct messages requires an active `ConversationMember` row. For section groups, students and RAs require both active membership and a current assignment to that section. RDs may oversee section groups in halls covered by an active RD assignment, and Housing Admins may oversee any section group.

Group membership management is more restrictive:

| Role | Group abilities |
|------|-----------------|
| Student | Read/send as an active member; cannot create groups or change membership |
| RA | Create at most one active group, only in an actively assigned section; add/remove actively assigned students only in that RA-created group |
| RD | Create any number of groups in actively assigned halls and manage eligible student rosters there |
| HousingAdmin | Create and fully manage section groups globally |

The RA maximum is enforced twice: the API checks current ownership for a clear `409 RA_GROUP_LIMIT_REACHED` response, and PostgreSQL maintains a partial unique index for active RA-created groups so concurrent requests cannot bypass the limit. RD-created groups do not populate that limited-owner key and therefore have no numeric group limit.

When adding members, an RA may target only an active student assigned to the group's section. The mobile RD roster workflow likewise adds and removes eligible students. Existing RD oversight may also manage active in-scope RA/RD memberships, while a Housing Admin may add any active user. RDs and Housing Admins may remove staff memberships, while RAs remain student-only. Removing a member preserves the membership record by setting `LeftAt`; re-adding an active member is idempotent, and restoring a former member preserves moderator status.

## Enforcement

- ASP.NET Core authorization policies for role gates
- `IAssignmentAuthorizationService` for object-level checks in application/API code
- Automated tests in `tests/HousingApp.Tests`

The mobile app never sends trusted scope identifiers. All IDs in requests are validated against server-side assignment data.

## Future SSO

University identity will populate the same user records and roles through `IIdentityProvider`. Assignment data remains authoritative for section and hall scope.
