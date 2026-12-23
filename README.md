# SpaFlow

## 1. Project overview

A multi-tenant management application for spas and wellness centres: several spas share one installation and never
see each other's data. It is a portfolio project. It has not been deployed to a public server or independently audited.

## 2. Key features

- Four roles: Super Admin, Spa Admin, Receptionist, Therapist.
- Guests, therapists (qualifications, weekly hours, breaks, time off), services, rooms.
- Appointments: free times, booking, rescheduling, statuses, day schedule. No double booking.
- Memberships, packages, checkout, payments, refunds, printable receipts. Payments are recorded, not processed.
- Dashboard, revenue and appointment reports, therapist performance, search, notifications.

## 3. Technology stack

React 19 (JavaScript), Mantine, TanStack Query, React Router, react-hook-form, zod, Vite · ASP.NET Core on .NET 10,
Dapper, FluentValidation · SQL Server 2022 with DbUp · xUnit, Jest, Playwright, axe · Docker Compose.

## 4. Architecture

A React front end calls a layered ASP.NET Core API, which uses Dapper and stored procedures.
Details: [ARCHITECTURE.md](ARCHITECTURE.md).

## 5. Database schema

Tables share a `TenantId`, and composite foreign keys keep each spa's rows together.
Details: [DATABASE.md](DATABASE.md).

## 6. ER diagram

[DATABASE.md](DATABASE.md#entity-relationships).

## 7. API documentation

[API.md](API.md); Swagger UI at `/swagger` when running in development.

## 8. Authentication and authorization

- Access tokens last 15 minutes and stay in memory; the refresh token is an `HttpOnly` cookie, replaced on each use.
- Five wrong passwords lock the account for 15 minutes; sign-in attempts are also limited per address.
- Every route states which roles may use it, and a test compares that with a written table.
- A deactivated user or suspended spa loses access within 60 seconds.

## 9. Multi-tenancy

The spa comes only from the signed token. Every query is filtered by it, the database refuses cross-spa links, and
another spa's IDs return 404. See [ARCHITECTURE.md](ARCHITECTURE.md#tenant-isolation).

## 10. Setup

Choose one:

- **Docker only:** Docker Desktop with about 6 GB of free disk. See [section 15](#15-docker).
- **Development:** .NET 10 SDK, Node 22.12+, SQL Server 2022, and Google Chrome for end-to-end tests.

## 11. Environment variables

Listed with placeholders in [.env.example](.env.example). Real values go in `.env` or user secrets, never in Git.

## 12. Database initialization

PowerShell, from the repository root:

```powershell
$env:ConnectionStrings__SpaFlow = "Server=localhost;Database=SpaFlow;Integrated Security=True;TrustServerCertificate=True"
$env:SPAFLOW_SEED_PASSWORD = Read-Host "Password for the demo accounts (12+ characters)"
dotnet run --project backend/SpaFlow.Database -- seed
```

This creates the database if needed, applies new migrations and adds the demo accounts. Running it again resets
their passwords.

| Email | Role |
|---|---|
| super@spaflow.test | Super Admin |
| admin@lotus.test | Spa Admin, Lotus Spa |
| reception@lotus.test | Receptionist, Lotus Spa |
| therapist@lotus.test | Therapist, Lotus Spa |
| admin@cedar.test | Spa Admin, Cedar Wellness |

## 13. Running the back end and front end

```powershell
# Once: the token signing key, kept outside the repository
$bytes = New-Object byte[] 48; [Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($bytes)
dotnet user-secrets set "Jwt:SigningKey" ([Convert]::ToBase64String($bytes)) --project backend/SpaFlow.Api

# API on http://localhost:5080
dotnet run --project backend/SpaFlow.Api --launch-profile http

# In a second terminal: web app on http://localhost:5173
cd frontend; npm ci; npm run dev
```

## 14. Running tests

```powershell
dotnet test SpaFlow.slnx                     # creates and drops temporary databases
npm --prefix frontend ci; npm --prefix frontend test
npm --prefix e2e ci; npm --prefix e2e test   # uses its own database, SpaFlow_E2E
```

## 15. Docker

```powershell
./scripts/new-env.ps1          # once: writes .env with random passwords
docker compose up --build --wait
```

Open <http://localhost:8080> and sign in as `admin@lotus.test` with `SPAFLOW_SEED_PASSWORD` from `.env`.

This starts SQL Server, applies the database scripts, then starts the API (with a limited database login) and nginx.
Only the web port is published, on this machine only. `docker compose down` stops it; adding `-v` also
**deletes the database**.

Serving it to other machines needs HTTPS in front: the sign-in cookie is only sent over a secure connection
(browsers make an exception for `localhost`).

## 16. Screenshots

| Dashboard | Schedule |
|---|---|
| ![Dashboard](docs/screenshots/dashboard.png) | ![Schedule](docs/screenshots/schedule.png) |

| Checkout | Reports |
|---|---|
| ![Checkout](docs/screenshots/checkout.png) | ![Reports](docs/screenshots/reports.png) |

## 17. Known limitations

- No payment gateway, email or SMS; a Spa Admin resets passwords.
- One spa per tenant, one tax rate and currency, one payment method per sale, full refunds only.
- No screens for spa settings or the audit log.
- Demo accounts are the only seed data; the first Super Admin of a real installation has no setup path yet.
- Pickers list at most 100 items.
- The CI workflow has never run.
- Security and accessibility gaps are listed in [docs/06-hardening.md](docs/06-hardening.md).

Planning documents: [docs/](docs/README.md). History: [DEVELOPMENT_LOG.md](DEVELOPMENT_LOG.md).
