# Real-time chat contract

## SignalR

- Authenticated ASP.NET Core SignalR endpoint: `/hubs/messaging` (standard negotiate + JSON protocol).
- Supply the current bearer token through the SignalR access-token factory. Reconnect with the latest token after refresh; a rotated/revoked session must not be reused.
- Server event: `ChatChanged`, one object: `{ "conversationId": "uuid", "messageId": "uuid", "changeType": "created", "updatedAt": "ISO-8601 UTC" }`. `changeType` is `created` or `edited`.
- No body, participant IDs, names, title, housing information, or other chat content is sent over SignalR. Fetch authorized REST endpoints for content.
- User-targeted hints include the sender's other devices. No client-selected groups, wildcard subscriptions, or client-provided recipient scopes. No hub send/edit methods: use REST.
- Hints are best effort after successful database commit. SignalR failure does not fail a successful REST write, replay it, or affect independent persisted push/outbox notifications.
- Current account, role, persisted session, and conversation eligibility are checked at publish time, not trusted from connection-time membership. Long-lived connections do not grant REST access.
- Query-string `access_token` is accepted only under `/hubs/messaging` (WebSocket negotiate). Application error logs record path, not query string.

## REST / reconnect

Existing `/api/v1/conversations` and `/api/v1/conversations/{id}/messages` routes and JSON arrays remain. **Use `GET /api/v1/conversations/{id}/messages?latest=true&pageSize=50`** for the latest window, ordered oldest-to-newest within that window by `(createdAt, id)`. `pageSize` defaults to 50, maximum 100. Omit `latest` only for legacy oldest-first offset pagination (`page`, `pageSize`), preserved for existing consumers.

To load older history use `latest=true&pageSize=50&before=<oldest.createdAt>&beforeId=<oldest.id>` (exclusive tuple cursor). Timestamp-only `before` excludes all messages at that exact timestamp; use both fields to avoid skipping ties. Do not infer history completeness from the number of rendered messages after deduplication.

On initial connect, reconnect, foreground resume, or `ChatChanged`, refetch the conversation list and the active conversation's latest history window. Merge by message ID and replace changed messages; do not append duplicates or clear the composer. Hints can be missed/disordered and are not an authoritative replay stream. Older loaded history can be explicitly reloaded; the latest window alone does not guarantee catchup for edits to older messages outside that window (the mobile client attempts a bounded older-page refetch for hinted IDs already present in local history).

## Verification status (local)

**Verified locally (in-process test host, synthetic seed accounts):**

- Hub rejects anonymous negotiate (`401`).
- Authenticated LongPolling clients receive generic `ChatChanged` for committed create and edit, including the sender's own device.
- Unrelated users and removed members do not receive cross-conversation or post-removal hints.
- Revoked session / deactivated user cannot start a new hub connection.
- `latest=true` + `(before, beforeId)` tuple cursor covers >50 tied timestamps; legacy `page`/`pageSize` unchanged.
- Flutter unit tests cover live merge/dedupe, deferred catchup while hidden, older-history merge, and denied-content clearing.
- Global rate limiter still sits after authentication; anonymous hub negotiate remains unauthorized (not opened).

**Limitations:**

- Production/device E2E over WebSockets against a deployed API was not run in this pass (no remote backend, phones, or real push).
- SignalR publish failures after DB commit are swallowed by design; clients rely on reconnect/resume catchup.
- Edits to messages older than both the latest window and any already-loaded older pages may remain stale until the user scrolls/reloads that region.
