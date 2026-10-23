# Trusted placement mutations and catalog mappings

## Transaction and history contract

Housing confirm/reject and owner create/update enter `ExecuteSerializableAsync` **before** reading actor, target, version, placement, or staff scope. PostgreSQL takes the same transaction-scoped advisory lock used by conversation provisioning, then runs the entire operation at SERIALIZABLE isolation. Mutation, managed-chat changes, refresh revocation and audit saves commit together. Failed saves/audits/commit roll back and clear tracked state; PostgreSQL serialization/deadlock/unique conflicts return `PENDING_STALE` (HTTP 409), with no automatic retry. Start these operations with a clean scoped DbContext; nested transactions are rejected. EF InMemory executes behavior only and explicitly provides **no** transaction/rollback/concurrency guarantee.

Approval snapshots live on each `HousingAssignment`: house, nullable floor, room, bed, class standing, submitted report version (`User.UpdatedAt`), approving actor, plus assignment section and start time. Later self-report edits cannot change an old approved location. Reconfirming the same active report/version/section succeeds without another assignment or audit event. A consumed report version whose approval is ended, expired, or superseded fails `PENDING_STALE`; it cannot restore an old placement. Another bed in the same section is a new approval, ends the previous assignment, and preserves history. A changed report remains pending even while the previous trusted placement remains active; rejection clears only the new report, not the existing trusted placement. Old requests after a newer report fail stale rather than reverting it. Replay authorization is rechecked against current actor scope and mapping; this is not a permanent authorization-bypassing receipt store. Repeated rejection is stale, not a cached success.

`UpdatedAt` remains the existing API concurrency token, not a dedicated submission ID. Any other profile update that changes it requires review again. PostgreSQL serializability provides a serial ordering: a concurrent report or scope change can logically follow an approval, but cannot relabel its snapshot as the new report. There is no claim that unrelated paths or nonrelational providers acquire these transaction guarantees.

The migration `20261021053251_AddApprovedHousingSnapshot` adds nullable snapshots without manufacturing them from current self-reports. A filtered unique index allows one `Status = Active` housing row per user (including future/expired rows still marked Active). Migration intentionally stops on duplicate active legacy rows; operators must review and repair those records instead of guessing which trust relationship wins. Legacy section-only assignments remain trusted at section level but do not suppress review of a current full self-report.

## Non-Development mapping operator command

This command is separate from the API and works without Development seed or API startup. It never bootstraps an owner, migrates, or creates halls, sections, users, or assignments. It requires a database already migrated through the normal release process.

1. Independently verify existing hall/section UUIDs against authoritative operator records. Names, development IDs, and catalog prefixes are **not** proof of a trust mapping.
2. Set `ConnectionStrings__DefaultConnection` in the operator's secure process environment; never include credentials in arguments, logs, or source files.
3. Validate using the **exact** house code and all explicitly verified active section UUIDs for that hall:

   ```bash
   dotnet run --project tools/HousingApp.CatalogMapping -- \
     --house EXACT-CATALOG-CODE --hall-id VERIFIED-HALL-UUID \
     --section-ids VERIFIED-SECTION-UUID,ANOTHER-VERIFIED-SECTION-UUID
   ```

4. Review the JSON preview. Repeat with `--apply` only after approval. Apply performs target readback before reporting success. Run validation again afterward as an independent check.

Unknown/normalized identifiers, missing/duplicate/foreign/omitted section IDs, inactive halls, conflicting existing mappings, and missing catalog floors are rejected. This maps the catalog house to the existing hall and exposes **all** its active sections; it does not invent room-to-RA or North/South rules. Ambiguous sections still require an explicit candidate section during confirmation. Human verification of the hall's identity remains required.

## Relational regression tests

Use a disposable **local** PostgreSQL server and set `FINDMYRA_TEST_POSTGRES` to its administrative connection through the test process environment. Tests reject remote hosts, create random `findmyra_test_*` databases, apply the real migration chain, and delete their databases. Without the environment variable, relational tests explicitly skip; an InMemory pass is not relational evidence.

```bash
dotnet test tests/HousingApp.Tests/HousingApp.Tests.csproj \
  --filter 'FullyQualifiedName~SecurityMutationRelationalTests|FullyQualifiedName~HousingConfirmationHistoryTests|FullyQualifiedName~CatalogMappingOperatorTests'
```

Coverage includes concurrent confirmation, retry replay, full-location history, duplicate-active database enforcement, concurrent self-report change and rollback after confirmation/rejection/admin-create/admin-update audit failures (including already-saved refresh revocation). This does not certify the complete public-alpha release checklist, push delivery, or a production migration/data audit.

### Local verification (2026-10-21)

- Full backend run with relational tests enabled: **239 passed, 0 failed, 0 skipped** (including all 9 `SecurityMutationRelationalTests`, housing history and mapping operator tests).
- Used a separate `postgres:16-alpine` Docker container, random loopback-only published port, tmpfs data and a generated process-only credential. No existing housing database or `.env` was used. Confirmed random test databases were deleted and removed the disposable container.
- Applied the real migration chain to another empty isolated database. Exercised the mapping CLI under `ASPNETCORE_ENVIRONMENT=Production`: dry-run left mapping null, apply persisted the exact hall mapping, independent SQL readback and repeat validation succeeded; no users or assignments were created. Deleted that database afterward.
- Backend solution and mapping tool builds: **0 warnings, 0 errors**. EF Core `migrations has-pending-model-changes`: no model changes since the last migration. EF CLI 8.0.11 was installed in scratch, not as a repository/global dependency.
- Initial relational run caught an ended-approval replay that recreated trust. The service now rejects any consumed report version except its still-current active replay; the regression passed in the full run.

These are synthetic empty-database checks, not an upgrade/restore rehearsal against existing housing records. The migration deliberately rejects duplicate legacy Active assignments; review real data and backups separately before release. No owner bootstrap, deployment, commit or push was performed.
