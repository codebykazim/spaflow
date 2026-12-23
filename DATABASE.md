# Database

SQL Server 2022. Scripts are in `backend/SpaFlow.Database`: `Migrations/` run once, in order; `Procedures/` are
re-applied on every run (`CREATE OR ALTER`). Run them with `dotnet run --project backend/SpaFlow.Database`.

## Entity relationships

Every table below except `Tenants` and `Roles` carries a `TenantId`.

```mermaid
erDiagram
  Tenants ||--o{ Users : has
  Users ||--o{ UserRoles : has
  Roles ||--o{ UserRoles : grants
  Users ||--o{ RefreshTokens : holds

  Tenants ||--o{ Guests : registers
  Tenants ||--o{ Therapists : employs
  Users |o--o| Therapists : signs_in_as
  ServiceCategories ||--o{ Services : groups
  RoomTypes ||--o{ Services : required_by
  RoomTypes ||--o{ Rooms : types
  Therapists ||--o{ TherapistServices : qualified
  Services ||--o{ TherapistServices : ""
  Rooms ||--o{ RoomServices : supports
  Services ||--o{ RoomServices : ""
  Therapists ||--o{ TherapistSchedules : works
  Therapists ||--o{ TherapistBreaks : rests
  Therapists ||--o{ TherapistTimeOff : away

  Guests ||--o{ Appointments : books
  Therapists ||--o{ Appointments : performs
  Rooms ||--o{ Appointments : hosts
  Services ||--o{ Appointments : of

  Guests |o--o{ Transactions : pays
  Transactions ||--o{ TransactionItems : contains
  Transactions ||--o{ Payments : settled_by
  Appointments |o--o{ TransactionItems : billed_on
  MembershipPlans ||--o{ GuestMemberships : sold_as
  Guests ||--o{ GuestMemberships : holds
  Services ||--o{ Packages : bundled_in
  Packages ||--o{ PackagePurchases : sold_as
  Guests ||--o{ PackagePurchases : owns
  PackagePurchases ||--o{ PackageUsage : used_by
  Appointments ||--o{ PackageUsage : covered_by
```

`AuditLogs` records sign-ins and changes; `TenantSequences` numbers receipts for each spa.

## Stored procedures

| Procedure | Purpose |
|---|---|
| `usp_SaveAppointment` | the only code that writes appointment times |
| `usp_LockResource` | a lock held until the transaction ends |
| `usp_AddTimeOff` | refuses time off over bookings |
| `usp_CompleteTransaction`, `usp_RefundTransaction` | payment and refund |
| `usp_GetGuests`, `usp_GetTherapists`, `usp_GetServices`, `usp_GetRooms` | paged, searchable lists |
| `usp_GetDashboardStatistics`, `usp_GetRevenueReport`, `usp_GetAppointmentReport`, `usp_GetTherapistPerformance` | figures |

## Conventions

- Deleting a guest, therapist, service or room sets `DeletedAtUtc`, so history stays whole.
- Instants are `DATETIME2` in UTC; `BusinessDate` is the spa's local date; money is `DECIMAL(12,2)`.
- The API's login belongs to the role `spaflow_api`: read, write and execute, no schema changes, and the audit log
  can only be added to.
