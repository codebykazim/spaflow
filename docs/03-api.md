# SpaFlow: API specification

## Conventions

- Base path `/api`, JSON, camelCase. Instants are ISO-8601 UTC; business dates are `YYYY-MM-DD` in tenant time.
- Lists accept `page`, `pageSize` (max 100), `sort`, `dir`, `search` and return `{ items, page, pageSize, totalCount }`.
- Updates send `rowVersion` where the row has one; a stale value returns 409.
- Errors: `ProblemDetails` + `code` (`appointment.therapist_conflict`), `traceId`, field `errors`.
- Status codes: 200, 201 (+Location), 204, 400 validation, 401, 403 wrong role, 404 missing **or another tenant's**, 409 conflict, 422 business rule, 429 rate limit.
- No endpoint accepts `tenantId` from a tenant user.

Roles: **SA** Super Admin, **A** Spa Admin, **R** Receptionist, **T** Therapist.

## Endpoints

### Auth
| Method and path | Roles | Notes |
|---|---|---|
| POST /auth/login | anonymous | returns access token, sets refresh cookie |
| POST /auth/refresh | cookie | rotates refresh token |
| POST /auth/logout | cookie | revokes token family |
| GET /auth/me | any | user, role, tenant |
| PUT /auth/password | any | revokes other sessions |

### Platform
| Method and path | Roles |
|---|---|
| GET, POST /platform/tenants | SA |
| GET, PUT /platform/tenants/{id} | SA |
| PATCH /platform/tenants/{id}/status | SA |
| GET /platform/statistics | SA |

### Users and settings
| Method and path | Roles |
|---|---|
| GET, POST /users; PUT /users/{id}; PATCH /users/{id}/status | A |
| POST /users/{id}/reset-password | A |
| GET /settings/tenant | A, R |
| PUT /settings/tenant | A |
| GET /audit-logs | A |

### Appointments
| Method and path | Roles | Notes |
|---|---|---|
| GET /appointments | A, R, T | T is forced to own records |
| GET /appointments/{id} | A, R, T | |
| POST /appointments | A, R | end time and price set by server |
| PUT /appointments/{id} | A, R | notes and details |
| POST /appointments/{id}/reschedule | A, R | revalidates everything |
| PATCH /appointments/{id}/status | A, R, T | state machine below; T only CheckedIn→InProgress→Completed |
| DELETE /appointments/{id} | A, R | cancels, never removes |
| GET /appointments/availability | A, R | `serviceId`, `date`, optional `therapistId` → slots with eligible rooms |

```
Pending → Confirmed → CheckedIn → InProgress → Completed
Pending, Confirmed → Cancelled | NoShow (NoShow only after start time)
CheckedIn → Cancelled
```

Example:

```json
POST /api/appointments
{ "guestId": 12, "serviceId": 3, "therapistId": 5, "roomId": 2,
  "startUtc": "2027-01-12T10:00:00Z", "notes": "Prefers light pressure" }
```

### Guests
| Method and path | Roles |
|---|---|
| GET /guests, GET /guests/{id} | A, R; T limited to own guests and a reduced DTO |
| POST /guests; PUT, DELETE /guests/{id} | A, R |
| GET /guests/{id}/appointments | A, R |
| GET /guests/{id}/memberships, /packages | A, R |

### Therapists
| Method and path | Roles |
|---|---|
| GET /therapists, /therapists/{id} | A, R; T own |
| POST /therapists; PUT, DELETE /therapists/{id} | A |
| PUT /therapists/{id}/services | A |
| GET /therapists/{id}/schedule | A, R; T own |
| PUT /therapists/{id}/schedule (weekly hours and breaks) | A |
| POST /therapists/{id}/time-off; DELETE /therapists/{id}/time-off/{timeOffId} | A |
| GET /therapists/{id}/appointments | A, R; T own |

### Services and rooms
| Method and path | Roles |
|---|---|
| GET /services, /services/{id} | A, R, T |
| POST /services; PUT, DELETE /services/{id}; PUT /services/{id}/therapists | A |
| GET, POST /service-categories; GET, POST /room-types | read A, R; write A |
| GET /rooms, /rooms/{id} | A, R |
| POST /rooms; PUT, DELETE /rooms/{id}; PUT /rooms/{id}/services | A |
| PATCH /rooms/{id}/status | A |

### Memberships and packages
| Method and path | Roles |
|---|---|
| GET /membership-plans, /packages | A, R |
| POST, PUT /membership-plans, /packages | A |

Enrolment and package purchase happen through a POS transaction, so every sale has a payment record. Membership and usage records are created when it is paid.

### POS
| Method and path | Roles | Notes |
|---|---|---|
| POST /transactions/quote | A, R | server-calculated totals, saves nothing |
| GET, POST /transactions; GET /transactions/{id} | A, R | creates Pending |
| POST /transactions/{id}/pay | A, R | requires `Idempotency-Key`; amounts must equal total |
| POST /transactions/{id}/cancel | A, R | Pending only |
| POST /transactions/{id}/refund | A | full refund, reverses benefits |
| GET /transactions/{id}/receipt | A, R | printable data |

The client sends item references, quantities and a requested discount. Prices, membership discounts, package redemption, tax and totals are computed by the server.

### Dashboard, reports, search
| Method and path | Roles |
|---|---|
| GET /dashboard | A, R; T gets own schedule only, no revenue |
| GET /reports/revenue?from&to&groupBy=day\|month | A |
| GET /reports/revenue-by-method | A |
| GET /reports/appointments (statistics, cancellation rate) | A |
| GET /reports/popular-services | A |
| GET /reports/therapist-performance | A |
| GET /search?q= | A, R |
| GET /health/live, /health/ready | anonymous, outside `/api` |
