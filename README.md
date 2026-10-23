# FindMyRA

University housing communication and request-management platform for Resident Directors (RDs), Resident Assistants (RAs), and students.

**Alpha:** FindMyRA is unofficial and not university-approved. See `docs/alpha-readiness.md`. Owner-admin APIs require the singleton `IsOwner` account (local `bootstrap-owner` command); the Development-seeded Housing Admin is not the platform owner.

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

**Development only.** Demo account login is off by default. Enable it explicitly when running against a Development API:

```bash
flutter run --dart-define=ENABLE_DEV_LOGIN=true
```

When enabled, the mobile app lists seeded users from `GET /api/v1/auth/dev/users`.

Seeded housing follows the Pitt–Bradford residential layout. Building names are display data only; authorization continues to use hall, section, housing-assignment, and staff-assignment IDs.

| Residential community | Residence halls / areas | RA coverage |
|------|--------------|------------|
| First Year Quad | Howard L. Fesenmyer House; Livingston Alexander House | Each hall has floors 1–3 with separate North- and South-side RAs (12 RAs) |
| Central Park | Ernest Hemingway, Herman Melville, T.S. Eliot, and Gertrude Stein townhouse areas; Lester and Barbara Rice House; Sarah B. Dorn House | One RA per townhouse area, plus one RA per floor in Rice and Dorn (10 RAs) |
| The North Side | Reed-Coit, F. Scott Fitzgerald, Willa Cather, James Baldwin, and William Faulkner houses | One RA per floor: three floors in Reed-Coit, Fitzgerald, and Cather; two in Baldwin and Faulkner (13 RAs) |

The development seed exposes one Housing Admin, exactly three community RDs, and 35 section RAs. Development students are distributed across representative coverage sections. Each student automatically receives a private direct chat with the active RA or RAs covering their current section. Seed repair is idempotent, so existing Development databases receive the same halls, coverage sections, staff accounts, active assignments, and student–RA direct chats on startup.

Authentication uses short-lived JWT access tokens and rotating refresh tokens. Tokens are stored in Flutter Secure Storage on device.

University OIDC/OAuth SSO will replace dev login via the `IIdentityProvider` abstraction without redesigning the app.

## Passwordless school-email login

The public-test login flow uses a six-digit, 10-minute, one-time code sent to an allowed school-domain email. Existing active accounts keep their roles and trusted assignments. Unknown allowed-domain emails create an active Student only after successful verification and then complete first-time onboarding (name, status, and self-reported housing from the limited catalog: Freshman → exactly Fezermayer and Livingston-Alexander House Floors 1–3 with verified room/space inventories — codes `fesermayer` and `livingston-alexander`; screenshot-only — see `docs/fixtures/fezermayer-catalog-verified.json` and `docs/fixtures/livingston-alexander-catalog-verified.json`; students must explicitly choose a residence; Upperclassman → Dorn Floors 1–3 with the verified room/space inventory). Self-reported housing never grants trusted assignment or chat access. Start the Docker stack and open Mailpit at `http://localhost:8025` to inspect development emails; the application never returns or logs the code.

Before a public deployment, configure:

- `EmailLogin__AllowedDomains__0` (and `__1`, `__2`, etc. for additional school domains)
- `EmailLogin__CodeHashKey` as a separate random secret of at least 32 characters
- `Email__FromAddress` and `Email__FromName`
- `Email__Smtp__Host`, `Email__Smtp__Port`, `Email__Smtp__UseTls`, `Email__Smtp__Username`, and `Email__Smtp__Password`

The SMTP settings work with a transactional provider such as Amazon SES, Postmark, SendGrid, or another provider offering authenticated SMTP. Configure SPF, DKIM, and DMARC for the sending domain before inviting public testers. Do not use Mailpit or the Development environment in production.

## First milestone scope

Completed in this milestone:

- Monorepo structure, Docker Compose, PostgreSQL
- Domain entities and EF Core initial migration
- Development seed data for the Pitt–Bradford residence layout
- JWT dev authentication and `/api/v1/users/me`
- Relationship-based authorization infrastructure
- Assignment-scoped supply requests and RA fulfillment
- REST direct and section-group chat, including RA/RD roster management
- Authorization unit and integration tests
- Flutter role-aware request and communication workflows
- Swagger and health check endpoint

Not yet implemented:

- Remaining supply-request status transitions and administrative workflows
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
