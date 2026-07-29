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
