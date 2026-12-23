# SpaFlow: Architecture

Status: **proposal, awaiting approval**. No application code exists yet.

## 1. System shape

A modular monolith: one React SPA, one ASP.NET Core API, one SQL Server database.

```mermaid
flowchart LR
  B[Browser: React SPA] -->|HTTPS, same origin /api| P[nginx in prod / Vite proxy in dev]
  P --> A[SpaFlow.Api]
  A --> S[SpaFlow.Application]
  S --> D[SpaFlow.Domain]
  I[SpaFlow.Infrastructure] --> S
  I --> D
  A -.DI wiring only.-> I
  I -->|Dapper + stored procedures| DB[(SQL Server)]
```

Dependencies point inward. Application declares repository interfaces; Infrastructure implements them. Domain references nothing, so scheduling and money rules can be unit tested without a database.

## 2. Decisions

| # | Decision | Why | Alternative rejected |
|---|----------|-----|----------------------|
| 1 | Modular monolith, folders per module in each layer | One deployable, one transaction boundary | Microservices: booking and checkout would need distributed transactions |
| 2 | Shared database, `TenantId` on every tenant table | Cheapest to run and migrate | Database per tenant: stronger isolation, much more operational work |
| 3 | Composite foreign keys `(TenantId, Id)` | The database itself rejects cross-tenant references | Application checks only |
| 4 | Stored procedures for booking, availability, checkout, dashboard, reports and list queries; parameterized Dapper SQL for trivial single-row CRUD | Set-based logic stays near the data, simple code stays readable | Procedures for everything: a lot of boilerplate |
| 5 | DbUp for migrations (numbered SQL scripts, repeatable `CREATE OR ALTER` procedures) | Small, plain SQL, tracks what ran | EF migrations (not allowed); hand-written runner |
| 6 | Application services, no MediatR/CQRS or AutoMapper | Fewer layers to explain, explicit mapping prevents accidental field exposure | Mediator pipeline |
| 7 | No generic repository, no unit-of-work framework | Each repository exposes the queries its module needs. Multi-step atomic work lives in one stored procedure | `IRepository<T>` |
| 8 | FluentValidation invoked through a small endpoint filter | The `FluentValidation.AspNetCore` auto-validation package is deprecated | Auto-validation |
| 9 | `TimeProvider` injected everywhere | "No bookings in the past" and expiry rules become testable | `DateTime.UtcNow` calls |
| 10 | UTC instants plus a stored `BusinessDate` (tenant-local date) | Daily reports group correctly without time-zone math in SQL | Converting inside every report |
| 11 | "Occupied" room and "available" therapist are computed, never stored | A stored flag drifts out of sync with appointments | Status column updated by triggers or code |

## 3. Request pipeline

Exception handler → security headers → rate limiter (auth routes) → authentication → tenant/user status check → authorization → validation filter → controller → application service → repository.

Controllers only translate HTTP. Services own use cases and authorization on resources (for example "is this the therapist's own appointment?"). Errors are returned as RFC 7807 `ProblemDetails` with a stable `code` field and a trace ID, never a stack trace.

## 4. Frontend

- `features/<name>/` holds that feature's `api.js`, query hooks, Zod schema, pages and components.
- TanStack Query owns server data. The only global client state is the auth context.
- One Axios instance adds the access token and performs a single shared refresh on 401.
- Shared `DataTable`, `FormModal`, `ConfirmDialog`, `EmptyState`, `ErrorState` components.
- The URL holds table page, sort and filters, so views can be bookmarked.

## 5. Repository layout

```
/
├── README.md  ARCHITECTURE.md  DATABASE.md  API.md  DEVELOPMENT_LOG.md  CONTRIBUTING.md
├── .env.example  .gitignore  .editorconfig  docker-compose.yml  SpaFlow.sln
├── backend/
│   ├── Dockerfile
│   ├── SpaFlow.Api/            Controllers, Middleware, Auth, Program.cs
│   ├── SpaFlow.Application/    <Module>/{Service, Dtos, Validators, Interfaces}
│   ├── SpaFlow.Domain/         Entities, Enums, Rules, Exceptions
│   ├── SpaFlow.Infrastructure/ Repositories, Sql connection factory
│   ├── SpaFlow.Database/       Migrations/, Procedures/, Seed/, DbUp runner
│   └── SpaFlow.Tests/          Unit/, Integration/
├── frontend/
│   ├── Dockerfile  nginx.conf
│   └── src/{api,components,features,hooks,layouts,routes,utils,theme}
├── e2e/                        Playwright
└── docs/                       specs per feature, screenshots
```

`SpaFlow.Database` is one addition to your five projects: it lets migrations run separately from the API, with a more privileged login.

## 6. Versions

- **.NET:** .NET 8 reached end of support on 10 November 2026. I recommend **.NET 10 (LTS)**. See the open questions in the README of this folder.
- **Node:** 22 (installed).
- **Packages:** exact versions are checked against the registries at setup time and pinned, with lock files committed.
