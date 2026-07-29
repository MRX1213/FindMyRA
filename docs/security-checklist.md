# Security checklist

## Authentication

- [x] JWT access tokens with configurable short lifetime
- [x] Refresh token rotation with hashed storage
- [x] Mobile tokens stored in secure device storage
- [x] Dev auth isolated behind development flow; SSO abstraction prepared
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
- [x] Request body size limits
- [x] Pagination limits
- [x] Explicit request DTOs
- [x] Parameterized queries via EF Core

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
- [ ] Secret management in production (Key Vault or equivalent)

## Equipment concurrency

- [x] Row version configured on equipment entity
- [ ] Checkout transaction implementation
