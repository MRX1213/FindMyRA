# Security checklist

## Authentication

- [x] JWT access tokens with configurable short lifetime
- [x] Refresh token rotation with hashed storage
- [x] Mobile tokens stored in secure device storage
- [x] Dev auth isolated behind development flow; SSO abstraction prepared
- [x] Passwordless school-email login for pre-provisioned active users
- [x] Cryptographically random six-digit codes with keyed-HMAC storage, expiry, one-time use, attempt limits, and replay-concurrency protection
- [x] Generic known/unknown account responses and layered email/IP request throttling
- [ ] Production university OIDC/OAuth integration

## Authorization

- [x] Role policies on protected endpoints
- [x] Assignment-based object authorization service
- [x] Automated authorization tests
- [ ] Full endpoint coverage as features expand

## API hardening

- [x] Standard error responses without stack traces
- [x] Global exception handling middleware
- [x] Rate limiting infrastructure
- [x] Request body size limits, including a 16 KiB limit on supply-request creation
- [x] Pagination limits
- [x] Explicit request DTOs with typed UUID and integer fields
- [x] Parameterized queries via EF Core; no user input is concatenated into SQL
- [x] Supply-note normalization, 500-character API/database bounds, and unsafe control-character rejection
- [x] Mobile note-entry filtering mirrors server control-character rules; backend validation remains authoritative
- [x] Supply-note schema migration preflights legacy oversized rows instead of silently truncating data
- [x] Regression tests for common SQL-injection payloads against request creation

## Privacy

- [x] Minimal student data fields
- [x] Message previews disabled by default in notification preferences seed
- [ ] Push notification pipeline with preview controls

## Auditing

- [x] Authentication events
- [x] Audit event entity and service
- [ ] Comprehensive admin action coverage

## Secrets

- [x] `.env.example` without real secrets
- [x] JWT signing key from configuration
- [x] Separate passwordless-code HMAC key and SMTP credentials from configuration
- [ ] Secret management in production (Key Vault or equivalent)

## Equipment concurrency

- [x] Row version configured on equipment entity
- [ ] Checkout transaction implementation
