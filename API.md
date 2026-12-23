# API

JSON under `/api`. In development, Swagger UI at `/swagger` shows every field.

## Conventions

- Send `Authorization: Bearer <access token>` on everything except login, refresh and health checks.
- Lists take `page`, `pageSize` (up to 100; 200 for appointments), `search`, `sort`, `dir` and return `{ items, pageNumber, pageSize, totalCount }`.
- Errors are RFC 9457 ProblemDetails with a `code`: 400 invalid input, 401 not signed in, 403 role not allowed,
  404 not found (also another spa's record), 409 conflict, 422 rule broken, 429 too many sign-in attempts.
- Unknown JSON members are refused.

Roles: **S** Super Admin, **A** Spa Admin, **R** Receptionist, **T** Therapist (own data only).

## Sign-in

| Route | Notes |
|---|---|
| `POST /api/auth/login` | returns the access token, sets the refresh cookie |
| `POST /api/auth/refresh`, `POST /api/auth/logout` | use the cookie; same-origin only |
| `GET /api/auth/me`, `PUT /api/auth/password` | any signed-in user |

## Spas and staff

| Route | Roles |
|---|---|
| `GET, POST /api/platform/tenants`, `GET .../{id}`, `PATCH .../{id}/status`, `GET /api/platform/statistics` | S |
| `GET /api/settings/tenant` / `PUT` | A R / A |
| `GET, POST /api/users`, `PUT .../{id}`, `PATCH .../{id}/status`, `POST .../{id}/reset-password` | A |

## Catalogue and people

| Route | Read | Write |
|---|---|---|
| `/api/guests`, `/{id}` | A R | A R |
| `/api/therapists`, `/{id}`, `/{id}/schedule` | A R (T own) | A |
| `/api/therapists/{id}/services`, `/time-off`, `/time-off/{timeOffId}` | | A |
| `/api/services`, `/{id}` (and `PUT /{id}/therapists`) | A R T | A |
| `/api/rooms`, `/{id}` (and `PUT /{id}/services`, `PATCH /{id}/status`) | A R | A |
| `/api/service-categories`, `/api/room-types` | A R | A |

## Appointments

| Route | Roles |
|---|---|
| `GET /api/appointments`, `GET /{id}`, `PATCH /{id}/status` | A R T |
| `GET /api/appointments/availability?serviceId=&date=` | A R |
| `POST /api/appointments`, `PUT /{id}`, `DELETE /{id}` (cancel), `POST /{id}/reschedule` | A R |
| `GET /api/guests/{id}/appointments` / `GET /api/therapists/{id}/appointments` | A R / A R T |

Statuses: `Pending → Confirmed → CheckedIn → InProgress → Completed`, with `Cancelled` and `NoShow`.

## Money

| Route | Roles |
|---|---|
| `GET /api/membership-plans`, `GET /api/packages` / `POST`, `PUT /{id}` | A R / A |
| `GET /api/guests/{id}/memberships`, `GET /api/guests/{id}/packages` | A R |
| `POST /api/transactions/quote`, `GET, POST /api/transactions`, `GET /{id}`, `GET /{id}/receipt` | A R |
| `POST /{id}/pay` (needs an `Idempotency-Key` header), `POST /{id}/cancel` | A R |
| `POST /{id}/refund` | A |

A sale request names items, never prices:

```json
{ "guestId": 1, "discount": 0, "items": [ { "type": "Service", "id": 3, "quantity": 1, "appointmentId": 9 } ] }
```

## Figures and health

| Route | Roles |
|---|---|
| `GET /api/dashboard` (money and guest figures are null for T) | A R T |
| `GET /api/reports/revenue?from=&to=&groupBy=day\|month`, `revenue-by-method`, `appointments`, `popular-services`, `therapist-performance` | A |
| `GET /api/search?q=` | A R |
| `GET /api/notifications`, `POST /api/notifications/read` | A R T |
| `GET /health/live`, `GET /health/ready` | anyone |
