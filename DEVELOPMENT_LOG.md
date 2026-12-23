# Development log

## 2026-12-24: M8 finalization

Docker Compose stack, nginx with a web Content-Security-Policy, a limited database login, the reference documents
and screenshots. Checked from a clean copy of the repository on an empty database with `e2e/screenshots.js`.

- The API runs as `spaflow_app`, not as `sa`.
- Seen once per start on this machine: the Docker VM clock was 74 s ahead and then stepped back, so a token just
  issued was refused as "not yet valid". It is the machine's clock, and the web app refreshes and retries on 401.
- The first CI run found a race in the sign-out browser test (it left the page before sign-out finished); fixed,
  and CI passes.
- Not done: nothing is deployed.

## 2026-12-24: M7 hardening

Details, decisions and open items: `docs/06-hardening.md`.

**Problems found by new tests, then fixed**
- All five report endpoints, and extreme dates elsewhere, returned HTTP 500.
- A future appointment could be checked in; a paid one could be cancelled.
- A therapist, room or service could be taken out of use, or hours changed, under existing bookings.
- The schedule kept showing stale data after a payment.
- Accessibility: wrong ARIA attributes (one rated critical) and low colour contrast.
- Pagination arrow buttons had no accessible name (only visible once a list passed one page).
- A changed schedule date reached the screen late, so "Book appointment" could open on the previous day.
  URL state is now applied with `flushSync`.

**Known test limitation**
- The end-to-end database keeps its data between runs. It found the last two problems, but after many runs
  the 100-item pickers will overflow; drop `SpaFlow_E2E` to reset it.

## 2026-12-23: M6 insights

**Implemented**
- Dashboard, revenue and appointment reports, therapist performance, global search, appointment notifications.
- Reports use stored procedures. Notifications are read from the audit log, with a last-seen marker per user.

**Verified by tests**
- Report figures match a small hand-calculated dataset; therapists get no money or guest figures.

**Problem found and fixed**
- Tests failed now and then with HTTP 500. SQL Server logged a file autogrow cancelled after 15.9 s, and the
  requests waiting on it timed out. Test databases are now sized during setup.
- One earlier run failed 74 tests together and has not been reproduced; its output was not captured.

**Open items**
- Notifications are polled every 30 seconds, not pushed.
- Treatment value in therapist figures is the booked price, not money received.

## 2026-12-23: M5 money

**Implemented**
- Membership plans, packages, server-side pricing, checkout, payment, cancel, full refund, printable receipt.
- `usp_CompleteTransaction` and `usp_RefundTransaction` under application locks; `Idempotency-Key` on payment.

**Verified by tests**
- Repeated and parallel payments record one payment; two sales competing for a last session: one succeeds.

**Choices not fixed by the design**
- A manual discount is split across lines in proportion, so line totals add up exactly; tax is rounded per line.
- A package session is chosen explicitly at checkout and only against an appointment.
- A new membership starts when the current one ends.

**Open items**
- A paid appointment can still be cancelled; the sale is not refunded automatically.
- Refunding a membership does not reprice later sales that already used its discount.
- Audit rows are written after the change, not in the same transaction.

## 2026-12-23: M4 scheduling

**Implemented**
- Availability, booking, rescheduling, status state machine, day schedule; therapists see only their own.
- `usp_SaveAppointment` checks every rule under application locks (room, then therapist). Time off uses the same lock.
- Items with upcoming appointments cannot be deleted.

**Verified**
- With the lock calls removed, the parallel tests produced 6, 2 and 3 bookings for one slot. With them, exactly 1.

**Differences from the design**
- One procedure saves both new and moved appointments. Availability is calculated in C# (unit tested), not in SQL.

**Open items**
- Changing weekly hours, setting a room to maintenance or deactivating a therapist, room or service does not
  check existing bookings. A delete racing a new booking is not covered by the lock.
- The "today" default on the schedule uses the browser's date, not the spa's time zone.

## 2026-12-23: M3 catalogue and people

**Implemented**
- Services, categories, rooms, room types, therapists (qualifications, weekly hours and breaks, time off), guests.
- Composite foreign keys across tenant tables; list queries as stored procedures; soft delete.
- Screens for each, sharing one list-and-form component.

**Problem found by a test**
- List actions named their parameter `page`, which collides with `?page=` in ASP.NET model binding, so paging was
  silently ignored (also on the M2 staff and spa lists). Renamed to `query` and added a staff-list paging test.

**Open items**
- Time off and deactivation do not yet check existing bookings (there are none until M4).
- Therapists have no guest access and no own-profile screen; both depend on appointments (M4).
- Pickers list at most 100 items; a sign-in account beyond that would be cleared when a therapist is edited.

## 2026-12-23: M2 identity and tenancy

**Implemented**
- Sign-in, rotating refresh tokens with reuse detection, lockout, rate limit, forced change of temporary passwords.
- Spas (Super Admin), staff (Spa Admin), tenant settings API, audit rows, development seed.
- Frontend: sign-in, route guards, staff and spa screens.
- Tests: 34 backend, 15 frontend, 4 end-to-end; all pass locally. CI still not run.

**Problems and fixes**
- `SignInResult` clashed with an ASP.NET Core type; renamed to `IssuedSession`.
- React Router failed under jsdom (no `Request`); added `frontend/tests/environment.cjs`.

**Open items**
- No screen yet for tenant settings or audit log (`GET /audit-logs` and `PUT /platform/tenants/{id}` not built).
- The API still connects to SQL Server as an administrator; a restricted login is not done.
- "Email already in use" reveals that an address exists at some spa (emails are globally unique).
- Jest reports a worker that does not exit cleanly; tests pass.

## 2026-12-23: M1 backend and end-to-end

**Implemented**
- .NET 10 solution, DbUp migrator with the `Tenants` table, health checks, ProblemDetails error handling, Swagger.
- 5 xUnit integration tests against real SQL Server (written first), 1 Playwright test through the real stack. All pass locally.
- CI workflow written but **not yet run**; there is no remote repository.

**Problems and fixes**
- `dotnet add package` picked .NET 11 packages that do not support `net10.0`; pinned to 10.0.x.
- Vulnerability scan flagged `Microsoft.Bcl.Cryptography` and `System.Security.Cryptography.Pkcs` (transitive); pinned to 10.0.16, scan is clean.

This resolves the SDK blocker and the "not run against a real API" note below.

## 2026-12-23: M1 started (frontend foundation)

**Implemented**
- React + Vite + Mantine app shell with a system status page that reads `GET /health/ready`.
- Jest and React Testing Library, three tests (loading, healthy, error and retry). The suite failed before the page existed and passed after; the production build succeeded.

**API contract the backend must meet**
`GET /health/ready` returns 200 (healthy) or 503 (unhealthy) with
`{ "status": "Healthy", "checks": [{ "name": "database", "status": "Healthy" }] }`.
The page has not yet been run against a real API.

**Decisions**
- React Router 7: version 8 requires Node 22.22+, this machine has 22.19.
- `@testing-library/jest-dom` 6: version 8 declares a Vitest peer dependency.
- Babel 7 for Jest.

**Problems**
- .NET 10 SDK install was cancelled (installer exit code 1602). The backend is blocked until it is installed.
- The C: drive ran out of space (0 GB free) and a file write failed with `ENOSPC`.

**Open items**
- `npm audit`: 0 findings in runtime dependencies. The dev-only findings come through Jest and jsdom (`parse5`); the offered fix is a downgrade, so it was not applied.
- Build warns that the main chunk is over 500 kB. Route-level code splitting is due when more pages exist.
