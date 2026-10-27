# Threat model (initial)

## 1. Unauthorized section access

**Risk:** Student or RA accesses another section's data by guessing UUIDs.

**Mitigations:** Assignment-based authorization on every scoped resource; automated tests for cross-section denial.

## 2. Broken object-level authorization

**Risk:** User accesses another student's supply request or conversation.

**Mitigations:** `IAssignmentAuthorizationService`; student ownership checks; conversation membership validation.

## 3. Stolen authentication tokens

**Risk:** Bearer token exfiltrated from device or logs.

**Mitigations:** Short-lived access tokens, refresh rotation, secure storage on mobile, no tokens in audit logs.

## 4. Excessive administrative privileges

**Risk:** RD or RA escalates to admin operations.

**Mitigations:** Separate `HousingAdmin` role policy; admin mutations audited.

## 5. Chat abuse and harassment

**Risk:** Unauthorized users join section chats or impersonate staff.

**Mitigations:** Membership and section access checks; moderation flag on conversation members; future reporting workflow.

## 6. Sensitive notification previews

**Risk:** Lock screen reveals private message content.

**Mitigations:** `ShowMessagePreview` defaults to false; privacy-first notification design.

## 7. Equipment checkout race conditions

**Risk:** Two users checkout the same vacuum concurrently.

**Mitigations:** Optimistic concurrency on equipment; transactional checkout planned.

## 8. API abuse and spam requests

**Risk:** Automated submission of supply requests or auth attempts.

**Mitigations:** Rate limiting; pagination; future duplicate-request protection.

## 9. Sensitive data in logs

**Risk:** Passwords, tokens, or message bodies written to logs/audit tables.

**Mitigations:** No custom password storage; audit metadata excludes message bodies; structured logging review required.

## 10. Compromised developer secrets

**Risk:** Development JWT keys or database passwords committed or shared.

**Mitigations:** `.env.example` only; environment-injected secrets; production secret store required before deployment.

## 11. Email OTP brute force and concurrent replay

**Mitigations:** `EmailLogin:MaxVerificationAttempts` defaults to five. The Development configuration explicitly overrides it to ten; integration security fixtures explicitly select five rather than inheriting that development policy. The final failed attempt consumes the challenge, and a correct code cannot revive it. Cooldown does not reset attempts; a newly issued challenge invalidates prior codes. Expiry and one-time consumption remain enforced.

Both `FailedAttempts` and `ConsumedAt` are optimistic concurrency tokens. Failed verification updates that lose a race reload and retry within the configured attempt budget, so simultaneous incorrect guesses cannot silently disappear from the counter. Correct-code consumption conflicts fail closed before issuing tokens. Local disposable-PostgreSQL regression tests force overlapping saves, cover both orderings of the final incorrect/correct race, and assert one persisted session at most for concurrent correct verification.

## 12. SQL injection through request fields

**Risk:** A malicious student submits quotes, comments, stacked statements, or time-delay expressions through supply-request notes or item identifiers.

**Mitigations:** Request identifiers and quantities bind to typed DTO fields; all database access uses EF Core LINQ and parameterized commands; no request data is concatenated into SQL. Notes are line-ending-normalized, bounded to 500 characters in both API and schema, and rejected when they contain unsafe control characters. SQL-looking text remains inert literal data, verified by automated payload tests.
