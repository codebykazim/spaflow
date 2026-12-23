# Architecture

```mermaid
flowchart LR
  B[Browser<br>React + Mantine] -->|/api, same origin| P[nginx<br>or Vite in development]
  P --> A[ASP.NET Core API]
  A -->|Dapper, parameters only| S[(SQL Server)]
```

## Layers

| Project | Holds | Depends on |
|---|---|---|
| `SpaFlow.Domain` | rules with no I/O: pricing, availability, status changes, working hours | nothing |
| `SpaFlow.Application` | use cases, request validation, repository interfaces | Domain |
| `SpaFlow.Infrastructure` | Dapper repositories | Application |
| `SpaFlow.Api` | HTTP, authentication, authorization, error responses | Application, Infrastructure |
| `SpaFlow.Database` | numbered migrations, stored procedures, seed; also a console program | nothing |

The front end is organised by feature under `frontend/src/features`; server data is held by TanStack Query.

## Where a rule lives

A rule that two requests could break at the same moment is checked in SQL, inside the transaction that writes.
Everything else is C#.

- **Booking** (`usp_SaveAppointment`): takes application locks on room, therapist, service and guest, in that order,
  checks every rule, then writes. Anything that changes one of those items takes the same lock.
- **Payment** (`usp_CompleteTransaction`): locks the sale, then the guest. An `Idempotency-Key` makes a retry harmless.
- **Editing** an appointment uses `ROWVERSION`: the second of two editors is told to reload.

## Sign-in

A 15-minute access token is kept in memory. A refresh token in an `HttpOnly`, `SameSite=Strict` cookie is replaced on
each use; using an old one again, after a 10-second grace period, ends the session.

## Tenant isolation

1. The tenant is read only from the signed token; no request body contains it, and unknown JSON members are refused.
2. Every repository method takes the tenant ID.
3. Composite foreign keys `(TenantId, Id)` stop rows of different spas being linked.
4. Another spa's ID returns 404. A therapist sees only their own appointments.
5. `RoleTests` and `TenancyTests` fail when a new route is not accounted for.

There is no SQL Server Row-Level Security; the reasoning is in [docs/06-hardening.md](docs/06-hardening.md).

## Time and money

Instants are stored in UTC. Each appointment and payment also stores the spa's local date, so a day's figures do not
move with the server's time zone. Prices are calculated by the server, in `decimal`, rounded half away from zero,
and stored on the sale as they were.
