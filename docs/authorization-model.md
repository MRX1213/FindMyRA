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

RD assignments may omit `SectionId` to represent hall-wide authority.

### Housing administrators

Have global administrative scope. Administrative mutations are audited.

## Examples

### Supply request access

An RA may read a supply request when the request's `SectionId` matches an active RA staff assignment.

A student may read the request only when `StudentId` equals their user ID.

### Conversation access (foundation)

Conversation membership is verified first. Section-scoped conversations additionally require section access through the rules above.

## Enforcement

- ASP.NET Core authorization policies for role gates
- `IAssignmentAuthorizationService` for object-level checks in application/API code
- Automated tests in `tests/HousingApp.Tests`

The mobile app never sends trusted scope identifiers. All IDs in requests are validated against server-side assignment data.

## Future SSO

University identity will populate the same user records and roles through `IIdentityProvider`. Assignment data remains authoritative for section and hall scope.
