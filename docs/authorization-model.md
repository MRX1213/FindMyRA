# Authorization model

Authorization combines **role checks** with **relationship-based access** derived from active housing and staff assignments.

## Roles

- `Student`
- `RA`
- `RD`
- `HousingAdmin`

Roles alone are insufficient. Every protected resource also checks assignment scope.

## Platform owner

A single `User.IsOwner` flag marks the platform owner. Owner-admin APIs (`/api/v1/admin/*` user and student provisioning) require an **active** owner revalidated from the database on each request. JWT role or display name is never sufficient.

- At most one owner (enforced in application logic and with a filtered unique index).
- Development-seeded `HousingAdmin` accounts are **not** owners.
- The owner cannot grant `HousingAdmin` / owner privileges to others and cannot self-demote or deactivate through admin mutations.
- Owner login uses the same verified email OTP flow. The active owner's exact normalized email may authenticate even when outside the school-domain allowlist; arbitrary `gmail.com` addresses cannot self-register.

## Housing confirmation

Corresponding actively assigned RAs (target section), RDs (target hall), and the singleton owner may review pending self-reported placements and confirm them into trusted `HousingAssignment` rows. Permissions are centrally configurable (`HousingConfirmation:AllowRa|AllowRd|AllowOwner`). Disabling owner confirmation does not disable owner account management. RA/RD never receive general role-editing powers.

## Passwordless identity proof

Possession of a valid one-time code proves control of an allowed school-domain email and permits normal token issuance.

- **Known active accounts** (students and staff) authenticate without changing role or assignments.
- **Unknown allowed-domain emails** may receive a code. Successful verification creates an active `Student` with a normalized unique email and no trusted housing or staff assignment. First-time students complete server-gated onboarding (name, Freshman/Upperclassman status, optional catalog-validated self-reported housing). Self-reported housing never creates a trusted `HousingAssignment` or private-chat membership.
- **Inactive accounts** receive the same generic code-request response and cannot verify a challenge or be reactivated through self-serve login.
- Email verification never grants an RA/RD/HousingAdmin role, never invents a trusted `HousingAssignment` or staff assignment, and never creates private-chat membership from self-reported housing.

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

Livingston-Alexander residents (stable catalog code `livingston-alexander`) cannot order toilet paper. The server filters that catalog item for affected students and rejects tampered creates with `SUPPLY_ITEM_NOT_AVAILABLE_FOR_HOUSING`. Effective housing uses the active trusted `HousingAssignment` first; self-reported `livingston-alexander` is restrictive only when the student has no trusted assignment and never grants request or chat access. Client building input is ignored. Historical toilet-paper order lines are preserved for student read and RA fulfillment.

### RA task access

An RA may list and complete only `TaskItem` records whose `AssignedToUserId` equals the authenticated RA. Cancelled tasks cannot be completed; completion is idempotent and records `CompletedAt`. The task entity retains optional related-entity metadata for future photo, form, or evidence workflows.

A student may read the request only when `StudentId` equals their user ID.

### Conversation and group-chat access

Reading and sending direct messages requires an active `ConversationMember` row. When a student account has a current housing assignment and that section has one or more active RAs, the server automatically creates one private direct conversation for each corresponding RA. If housing or RA coverage is not available at the initial account save, provisioning occurs when the missing assignment is later persisted. Provisioning runs atomically when users or assignments are persisted. PostgreSQL serializes provisioning and a filtered unique student/RA-pair index makes it idempotent under concurrency. Assignment or role changes deactivate obsolete managed chats; list and send authorization also revalidates both participants' current section relationship so naturally expired assignments cannot leave stale access. Direct-chat titles are derived server-side from the other participant rather than trusted client input.

For RA collaboration, “building” means `ResidenceHall`. An RA may create a creator-managed `BuildingRaGroup` only for a hall containing the RA's current section assignment and may select or later manage only active RAs with current section assignments in that same hall. These groups are distinct from resident-facing section groups and do not consume the one-active-section-group allowance. Students, RDs, admins, expired RAs, and RAs from other halls are not eligible members.

An actively assigned RA may create a campus-wide `RaDirect` with another actively assigned RA. The server normalizes the unordered participant pair and a filtered unique index guarantees one conversation history even for reverse or concurrent requests. Both active RA assignments are revalidated when listing, reading, or sending; direct chats never expose roster-management capabilities.

For section groups, students and RAs require both active membership and a current assignment to that section. RDs may oversee section groups in halls covered by an active RD assignment, and Housing Admins may oversee any section group.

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

University identity will bind its verified provider subject to the same normalized-email user records. Passwordless email login can remain as a controlled fallback or be disabled after SSO rollout. Assignment data remains authoritative for section and hall scope.
