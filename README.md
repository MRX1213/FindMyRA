# FindMyRA

University housing communication and request-management platform for Resident Directors (RDs), Resident Assistants (RAs), and students.

This monorepo contains:

- `mobile/` — Flutter app (Material 3, Riverpod, GoRouter, Dio, Secure Storage)
- `backend/` — ASP.NET Core modular monolith
- `tests/` — xUnit backend tests
- `docs/` — architecture and security documentation

## Prerequisites

- [.NET 8 SDK](https://dotnet.microsoft.com/download)
- [Flutter SDK](https://docs.flutter.dev/get-started/install) (stable, 3.3+)
- [Docker Desktop](https://www.docker.com/products/docker-desktop/)

## Quick start

### 1. Configure environment

```bash
cp .env.example .env
```

Update secrets in `.env` for local use. Defaults are development-only.

### 2. Start PostgreSQL and API with Docker

```bash
docker compose up --build
```

Services:

- PostgreSQL: `localhost:5432`
- API: `http://localhost:8080`
- Swagger UI (development): `http://localhost:8080/swagger`
- Health check: `http://localhost:8080/health`

On startup the API applies EF Core migrations and seeds development data.

### 3. Run backend locally (optional)

```bash
cd backend
dotnet restore HousingApp.sln
dotnet run --project src/HousingApp.Api/HousingApp.Api.csproj
```

Ensure PostgreSQL is running and `appsettings.Development.json` connection string matches your environment.

### 4. Run backend tests

```bash
dotnet test tests/HousingApp.Tests/HousingApp.Tests.csproj
```

### 5. Run the mobile app

If this is a fresh clone and platform folders are missing:

```bash
cd mobile
flutter create . --project-name findmyra_mobile
flutter pub get
```

Run on Android emulator (API base URL defaults to `http://10.0.2.2:8080`):

```bash
flutter run
```

For iOS simulator:

```bash
flutter run --dart-define=API_BASE_URL=http://localhost:8080
```

Run Flutter tests and analysis:

```bash
flutter analyze
flutter test
```

## Development authentication

**Development only.** The mobile app lists seeded users from `GET /api/v1/auth/dev/login`.

Seeded roles:

| Role | Display name | Email |
|------|--------------|-------|
| HousingAdmin | Dev Housing Admin | dev.admin@example.edu |
| RD | Dev Resident Director | dev.rd@example.edu |
| RA | Dev RA North A | dev.ra.northa@example.edu |
| RA | Dev RA South B | dev.ra.southb@example.edu |
| Student | Dev Student One–Six | dev.student1@example.edu … dev.student6@example.edu |

Authentication uses short-lived JWT access tokens and rotating refresh tokens. Tokens are stored in Flutter Secure Storage on device.

University OIDC/OAuth SSO will replace dev login via the `IIdentityProvider` abstraction without redesigning the app.

## First milestone scope

Completed in this milestone:

- Monorepo structure, Docker Compose, PostgreSQL
- Domain entities and EF Core initial migration
- Development seed data
- JWT dev authentication and `/api/v1/users/me`
- Relationship-based authorization infrastructure
- Authorization unit and integration tests
- Flutter dev login screen and role-aware placeholder navigation
- Swagger and health check endpoint

Not yet implemented:

- Full supply request workflows
- Equipment checkout
- Announcements CRUD
- SignalR messaging
- Push notifications
- Production university SSO

## Repository layout

```text
FindMyRA/
├── mobile/
├── backend/
│   ├── HousingApp.sln
│   └── src/
│       ├── HousingApp.Api/
│       ├── HousingApp.Application/
│       ├── HousingApp.Domain/
│       └── HousingApp.Infrastructure/
├── tests/
├── docs/
├── docker-compose.yml
├── .env.example
└── README.md
```

See `docs/` for architecture, authorization model, API overview, and security guidance.
