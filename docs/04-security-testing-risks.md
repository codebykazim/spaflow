# SpaFlow: Security, testing and risks

## Authentication

- Passwords: ASP.NET Core Identity `PasswordHasher<T>` (PBKDF2), without the rest of Identity (it assumes EF).
- Access token: JWT, 15 minutes, held in memory only. Claims: `sub`, `tenant_id`, `role`, `stamp`. Issuer, audience, lifetime, signature and algorithm are all validated.
- Refresh token: 256 random bits in an `HttpOnly`, `Secure`, `SameSite=Strict` cookie scoped to `/api/auth`; only its SHA-256 hash is stored; rotated on each use. Reuse of a rotated token revokes the whole family.
- CSRF: only the refresh and logout endpoints read a cookie. `SameSite=Strict`, same-origin serving and an `Origin` check protect them.
- Brute force: per-IP rate limit plus account lockout; one generic error message.
- A deactivated user or suspended tenant is rejected within 60 seconds (cached status and `stamp` check per request).

## Tenant isolation, in layers

1. `ITenantContext` is filled only from the validated token. No DTO contains `TenantId`.
2. Every repository method and procedure requires the tenant ID; it is not optional.
3. Composite foreign keys reject cross-tenant references in the database.
4. Services check resource ownership (therapist sees only own appointments).
5. Another tenant's ID returns 404, so existence is not leaked.
6. Super Admin has no tenant and **cannot** read guests, appointments or money through tenant endpoints.
7. An automated test enumerates tenant routes with an ID and calls each as a second tenant. A new route without a test case fails the build.

SQL Server Row-Level Security would add a safety net against a forgotten `WHERE`. I suggest deciding in milestone 7: it adds session-context handling on every connection and makes debugging harder.

## Other controls

| Threat | Control |
|---|---|
| SQL injection | parameters only, no dynamic SQL; `LIKE` wildcards escaped |
| IDOR | tenant filter plus ownership checks |
| Mass assignment | dedicated request DTOs; unknown JSON members rejected |
| Privilege escalation | A cannot create SA or change own role |
| XSS | React escaping, no `dangerouslySetInnerHTML`, CSP header |
| Information leaks | ProblemDetails handler; no passwords, tokens or guest notes in logs |
| Secrets | user secrets and environment variables; `.env.example` holds placeholders |
| Least privilege | API login can execute procedures and read/write data, not alter schema |
| Sensitive notes | therapists get only preferences and treatment notes for their own guests |
| Audit | logins, user and role changes, appointment changes, payments, refunds, tenant status |

Guest notes can contain health information. A real deployment would need a privacy and retention review (GDPR or similar). This project will list that as a known limitation.

## Testing strategy

Tests are written first for rules: overlap, state machine, money, isolation, package limits.

| Level | Tools | Covers |
|---|---|---|
| Backend unit | xUnit, fake `TimeProvider` | domain rules, pricing and rounding, validators, service authorization |
| Backend integration | xUnit, `WebApplicationFactory`, real SQL Server | procedures, constraints, auth, roles, tenant isolation, error shapes |
| Concurrency | parallel requests against real SQL | N simultaneous bookings for one slot → exactly one 201, the rest 409; same for last package session and double payment |
| Frontend | Jest, React Testing Library | forms, status actions, role-dependent UI, loading and error states (API modules mocked) |
| End to end | Playwright | your 8-step workflow, unauthorized and cross-tenant access, double booking, invalid input |

No in-memory or SQLite substitute: locks and T-SQL behave differently. Integration tests create a disposable database from the real migration scripts, and each test creates its own tenant. CI (GitHub Actions) runs a SQL Server service container.

Jest with Vite needs `babel-jest`, and `import.meta.env` must be isolated in one module. Vitest would avoid this; I am keeping Jest because you asked for it.

## Technical risks

| Risk | Impact | Mitigation |
|---|---|---|
| Concurrent double booking | broken core promise | application locks, parallel tests |
| Missing tenant filter | data breach | composite FKs, mandatory parameter, route-enumeration test |
| Time zones and DST | wrong slots or revenue day | UTC plus `BusinessDate`; reject non-existent local times; DST tests |
| Money rounding | totals that do not add up | `decimal`, round per line half away from zero, stored snapshots |
| Duplicate payment on retry | double charge record | idempotency key, status check inside the transaction |
| Refund after sessions were used | free treatments | block refund of a package with used sessions |
| Booking outside working hours or after time-off is added | impossible appointments | validate at booking; adding time off lists the conflicts and is refused until they are moved |
| Refresh race across tabs | unexpected logout | single in-flight refresh, short reuse grace window |
| Scope is large | unfinished project | vertical slices; each milestone is demonstrable |
| Business logic split between C# and T-SQL | hard to maintain | rule of thumb: concurrency-critical checks in SQL, calculations and policy in C# |
| SQL Server container needs memory; Docker is not running now | setup friction | develop against the local SQL Server, verify compose before milestone 8 |
| AI-generated code is wrong | hidden defects | review, tests run before any claim, record real findings in DEVELOPMENT_LOG.md |
