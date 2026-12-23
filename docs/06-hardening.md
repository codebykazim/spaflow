# SpaFlow: Hardening review (M7)

Self-review by the author of the code, backed by tests. It is not an independent audit or a penetration test.

## Decision: no SQL Server Row-Level Security

**Decision.** Keep tenant isolation in the application and schema; do not add RLS.

**Why.** Isolation already has layers that are tested: the tenant comes only from the signed token, every query takes
it as a required parameter, composite foreign keys refuse cross-tenant references, and two tests fail when a new
route is added without saying who may use it and what another spa gets. RLS would need the tenant written into the
session on every pooled connection; getting that wrong fails in ways that are hard to see.

**What we give up.** A future query that forgets `WHERE TenantId = ...` and takes no id would not be caught by the
database. Revisit if other people start writing queries, or if real customer data is stored.

## Checked

| Area | Evidence |
|---|---|
| Who may call each route, and that strangers cannot | `RoleTests` |
| Another spa's ids | `TenancyTests` |
| Extreme dates and paging values | `HardeningTests` |
| Double booking and double payment | parallel tests in `AppointmentTests`, `MoneyTests` |
| Least-privilege database role | `HardeningTests`, migration `0007` |
| Response headers | `HardeningTests` |
| Raw HTML, browser storage, secrets in source | text search: none found |
| Accessibility (WCAG 2.1 A and AA, automated rules only) | `e2e/tests/accessibility.spec.js` |

## Query measurements

100,000 appointments per spa, two spas, warm cache, logical page reads.

| Query | Before | After |
|---|---|---|
| Unread notification count | 7185 | 771 |
| Revenue report, one year | 1209 | 139 |

The other measured queries (day schedule, guest history, dashboard, appointment and therapist reports, guest and sales
lists) took under a quarter of a second and were left alone.

## Still open

- The web page's Content-Security-Policy is set by nginx (Docker only), not by the Vite development server.
- Docker runs the API with the limited login; `dotnet run` locally still connects as the database administrator.
- Login rate limiting is per address and in memory. Docker forwards the client address; another proxy must too.
- Accessibility rules were run on each page as loaded, not on open dialogs, and no screen reader was tried.
- Changing a service's room type, or a room's type, does not check existing bookings.
- "Email already in use" reveals that an address exists at some spa.
- No screens for spa settings or the audit log.
