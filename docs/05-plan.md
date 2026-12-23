# SpaFlow: Implementation plan and roadmap

## Module plan

| Module | Backend | Frontend | Main edge cases |
|---|---|---|---|
| Auth | login, refresh, password, policies | login page, route guards | token reuse, lockout, suspended tenant |
| Platform and users | tenants, staff | tenant and staff screens | last admin cannot be deactivated |
| Services and rooms | catalogue, room support | tables and forms | deactivating an item with future bookings |
| Therapists | qualifications, hours, breaks, time off | profile, weekly editor | overlapping shifts, time off over bookings |
| Guests | search, paging, history | list, profile | duplicate email, soft-deleted guest |
| Appointments | availability, booking, state machine | day/week schedule, booking wizard | overlap, past time, DST, stale update |
| Memberships and packages | plans, enrolment, redemption | plan admin, guest tab | expiry, last session, refund |
| POS | quote, pay, refund, receipt | cart, checkout, print view | double submit, discount limit |
| Dashboard and reports | procedures | cards and Recharts | empty data, local day boundaries |

Each feature gets a short spec in `docs/specs/`, then tests, implementation, review, docs, and a pull request from a feature branch.

## Roadmap

| Milestone | Scope | Accepted when |
|---|---|---|
| M0 Plan | these documents | you approve them |
| M1 Foundation | repo, solution, React app, migrations, connection, DI, Swagger, layout, error handling, health checks, all test runners, CI | a fresh clone builds and runs from the README; one real test passes in each runner; `/health/ready` checks SQL |
| M2 Identity and tenancy | auth, roles, tenants, users, seed | each role logs in; role and cross-tenant tests pass; no plaintext secrets stored |
| M3 Catalogue and people | services, rooms, therapists, guests | full CRUD with paging and validation; isolation tests for every route |
| M4 Scheduling | availability, booking, rescheduling, statuses, schedule view | all 8 scheduling rules tested; parallel booking yields exactly one success |
| M5 Money | memberships, packages, POS, payments, refunds | totals match server tests; retry does not pay twice; sessions cannot be oversold |
| M6 Insight | dashboard, reports, search | every figure traces to SQL and matches a known seeded dataset |
| M7 Hardening | security review, query plans, accessibility, RLS decision | Playwright workflows pass; no open high-severity findings |
| M8 Finalization | Dockerfiles, compose, documentation, screenshots | `docker compose up` works on a clean machine; all 17 README sections present |

Playwright and `DEVELOPMENT_LOG.md` grow from M1 onwards, not at the end.

## Nav items appear when they work

The sidebar shows a section only once its milestone is complete, so there are never dead buttons.
