# FindMyRA Agent Instructions

These instructions apply to Hermes, Cursor, and other coding agents working in this repository.

## Project overview

FindMyRA is a university-housing communication and request-management monorepo:

- `backend/`: ASP.NET Core 8 modular monolith
- `tests/`: xUnit backend tests
- `mobile/`: Flutter app using Material 3, Riverpod, GoRouter, Dio, and Secure Storage
- `docs/`: architecture, API, authorization, and security documentation

Read `README.md` and the relevant files under `docs/` before making architectural changes.

## Shared-agent workflow

- Treat the working tree as shared with the user and other agents.
- Run `git status --short` before editing and again before reporting completion.
- Never discard, reset, overwrite, or reformat unrelated existing changes.
- Keep changes narrowly scoped to the requested task.
- Do not commit, push, rebase, or create branches unless the user explicitly asks.
- State which files were changed and which verification commands were actually run.
- If another agent appears to be editing the same files, stop and ask before overwriting.

## Verification

For backend changes, run the relevant tests and normally:

```bash
dotnet test tests/HousingApp.Tests/HousingApp.Tests.csproj
```

For Flutter changes, run from `mobile/`:

```bash
flutter analyze
flutter test
```

If a required SDK, service, or dependency is unavailable, report the exact blocker rather than claiming success.

## Security and data

- Never commit `.env`, credentials, tokens, connection strings, or generated secrets.
- Use `.env.example` for documented placeholders only.
- Preserve role- and relationship-based authorization boundaries.
- Treat development authentication and seeded credentials as development-only.
- Do not weaken authorization, validation, or transport security to make tests pass.

## Architecture

- Preserve the existing backend project boundaries: API, Application, Domain, and Infrastructure.
- Keep domain logic out of controllers and transport-specific Flutter widgets.
- Update relevant documentation when public APIs, architecture, setup, or security behavior changes.
