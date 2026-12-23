# SpaFlow: Database design

## Conventions

- Keys: `Id INT IDENTITY`. Small and fast to index. IDs are guessable, so safety comes from tenant filtering, not from secrecy.
- Every tenant table: `TenantId INT NOT NULL`, `UNIQUE (TenantId, Id)`, and child FKs on `(TenantId, ParentId)`.
- Timestamps: `CreatedAtUtc`, `UpdatedAtUtc DATETIME2(0)`.
- Money `DECIMAL(12,2)`; rates `DECIMAL(5,4)`.
- Enumerations: `TINYINT` or short `VARCHAR` with `CHECK` constraints.
- `RowVer ROWVERSION` on rows edited by several users.
- Soft delete (`DeletedAtUtc`) for Guests, Therapists, Services, Rooms. Unique indexes on these are filtered to live rows. Financial and audit rows are never deleted.

## ER diagram

```mermaid
erDiagram
  Tenants ||--o{ Users : employs
  Users ||--o{ UserRoles : has
  Roles ||--o{ UserRoles : grants
  Users ||--o{ RefreshTokens : holds
  Users |o--o| Therapists : "logs in as"
  Tenants ||--o{ Guests : registers
  Tenants ||--o{ Therapists : has
  Tenants ||--o{ Services : offers
  Tenants ||--o{ Rooms : has
  ServiceCategories ||--o{ Services : groups
  RoomTypes ||--o{ Services : "required by"
  RoomTypes ||--o{ Rooms : classifies
  Therapists ||--o{ TherapistServices : qualified
  Services ||--o{ TherapistServices : ""
  Rooms ||--o{ RoomServices : supports
  Services ||--o{ RoomServices : ""
  Therapists ||--o{ TherapistSchedules : works
  Therapists ||--o{ TherapistBreaks : rests
  Therapists ||--o{ TherapistTimeOff : away
  Guests ||--o{ Appointments : books
  Therapists ||--o{ Appointments : performs
  Services ||--o{ Appointments : for
  Rooms ||--o{ Appointments : in
  MembershipPlans ||--o{ GuestMemberships : instantiates
  Guests ||--o{ GuestMemberships : enrols
  Services ||--o{ Packages : bundles
  Packages ||--o{ PackagePurchases : sold_as
  Guests ||--o{ PackagePurchases : buys
  PackagePurchases ||--o{ PackageUsage : consumed_by
  Appointments |o--o{ PackageUsage : redeems
  Guests |o--o{ Transactions : billed
  Transactions ||--|{ TransactionItems : contains
  Transactions ||--o{ Payments : settled_by
  Appointments |o--o{ TransactionItems : charged_in
  Tenants |o--o{ AuditLogs : records
```

Every tenant table also belongs to `Tenants`; only the main links are drawn.

## Tables

All tenant tables have `Id`, `TenantId` and timestamps; they are omitted below.

### Platform and identity
| Table | Columns | Constraints |
|---|---|---|
| Tenants | Id, Name, Slug, TimeZoneId (IANA), CurrencyCode CHAR(3), TaxRate, Status (Active/Suspended), SubscriptionPlan, MaxStaffDiscountRate | UQ Slug |
| Users | Id, TenantId **NULL for Super Admin**, Email, PasswordHash, FirstName, LastName, IsActive, FailedLoginCount, LockoutEndUtc, SecurityStamp, MustChangePassword | UQ Email (global, so login needs no tenant picker) |
| Roles | Id, Name | UQ Name; seeded, not tenant-owned |
| UserRoles | UserId, RoleId | PK (UserId, RoleId) |
| RefreshTokens | Id, UserId, TokenHash BINARY(32), FamilyId, ExpiresAtUtc, RevokedAtUtc, ReplacedById | UQ TokenHash |

### Catalogue and resources
| Table | Columns | Constraints |
|---|---|---|
| Guests | FirstName, LastName, Email, Phone, DateOfBirth?, Gender?, Address?, Preferences, Notes, DeletedAtUtc | filtered UQ (TenantId, Email) |
| Therapists | UserId?, FirstName, LastName, Email, Phone, Bio, IsActive, DeletedAtUtc | filtered UQ (TenantId, UserId) |
| ServiceCategories | Name | UQ (TenantId, Name) |
| RoomTypes | Name | UQ (TenantId, Name) |
| Services | CategoryId, RequiredRoomTypeId, Name, Description, DurationMinutes, Price, IsActive, DeletedAtUtc | CHECK duration 5–480, price >= 0 |
| Rooms | Name, RoomTypeId, Capacity, OperationalStatus (Active/Maintenance/Inactive), DeletedAtUtc | filtered UQ (TenantId, Name) |
| TherapistServices | TherapistId, ServiceId | UQ pair |
| RoomServices | RoomId, ServiceId | UQ pair |
| TherapistSchedules | TherapistId, DayOfWeek, StartTime, EndTime (tenant-local) | CHECK end > start; UQ (TherapistId, DayOfWeek, StartTime) |
| TherapistBreaks | TherapistId, DayOfWeek, StartTime, EndTime | CHECK end > start |
| TherapistTimeOff | TherapistId, StartDate, EndDate, Reason | CHECK end >= start |

### Booking
| Table | Columns | Constraints |
|---|---|---|
| Appointments | GuestId, TherapistId, ServiceId, RoomId, BusinessDate, StartUtc, EndUtc, Status, Price (snapshot), Notes, CancelReason, CancelledAtUtc, CheckedInAtUtc, CompletedAtUtc, CreatedByUserId, RowVer | CHECK EndUtc > StartUtc |

"Appointment date, start time, end time" from the spec are `BusinessDate`, `StartUtc`, `EndUtc`.

### Memberships and packages
| Table | Columns | Constraints |
|---|---|---|
| MembershipPlans | Name, Price, DurationDays, ServiceDiscountRate, BenefitsText, IsActive | |
| GuestMemberships | GuestId, PlanId, StartDate, EndDate, DiscountRate (snapshot), Status | CHECK end >= start |
| Packages | Name, ServiceId, SessionCount, Price, ValidityDays, IsActive | CHECK SessionCount > 0 |
| PackagePurchases | GuestId, PackageId, TransactionId, SessionsTotal, SessionsUsed, ExpiresOn | CHECK SessionsUsed BETWEEN 0 AND SessionsTotal |
| PackageUsage | PackagePurchaseId, AppointmentId, UsedAtUtc, ReversedAtUtc? | filtered UQ AppointmentId WHERE ReversedAtUtc IS NULL |

### Money and audit
| Table | Columns | Constraints |
|---|---|---|
| Transactions | GuestId?, ReceiptNumber, Status (Pending/Paid/Refunded/Cancelled), Subtotal, DiscountTotal, TaxRate (snapshot), TaxTotal, Total, BusinessDate, PaidAtUtc, IdempotencyKey, CreatedByUserId, RowVer | UQ (TenantId, ReceiptNumber); filtered UQ (TenantId, IdempotencyKey) |
| TransactionItems | TransactionId, ItemType (Service/Package/Membership), ServiceId?, PackageId?, PlanId?, AppointmentId?, Description, Quantity, UnitPrice, DiscountAmount, LineTotal | CHECK exactly the matching FK is set |
| Payments | TransactionId, Method (Cash/Card/Other), Amount (negative for refunds), BusinessDate, PaidAtUtc, ReceivedByUserId | index (TenantId, BusinessDate) |
| TenantSequences | TenantId, Name, NextValue | PK (TenantId, Name); receipt numbers |
| AuditLogs | Id BIGINT, TenantId?, UserId, Action, EntityType, EntityId, DetailsJson, OccurredAtUtc | append-only |

## Indexes

| Index | Serves |
|---|---|
| Appointments (TenantId, TherapistId, StartUtc) INCLUDE (EndUtc, Status) | therapist overlap check |
| Appointments (TenantId, RoomId, StartUtc) INCLUDE (EndUtc, Status) | room overlap check |
| Appointments (TenantId, BusinessDate, Status) | schedule, dashboard, reports |
| Appointments (TenantId, GuestId, StartUtc DESC) | guest history |
| Guests (TenantId, LastName, FirstName), (TenantId, Phone) | search and sort |
| Transactions (TenantId, BusinessDate, Status) | revenue |
| AuditLogs (TenantId, OccurredAtUtc) | audit view |

## Preventing double booking

`sp_CreateAppointment` and `sp_RescheduleAppointment`:

1. `SET XACT_ABORT ON; BEGIN TRANSACTION`.
2. `sp_getapplock` (exclusive, transaction-owned, with a timeout) on `tenant:room:{id}` then `tenant:therapist:{id}`, always in that order to avoid deadlocks. Check the return code.
3. Re-check qualification, room support, schedule, breaks, time off.
4. Overlap test: `ExistingStart < @End AND ExistingEnd > @Start AND Status NOT IN (Cancelled, NoShow)`. Back-to-back bookings are allowed.
5. Insert or update, write audit row, commit.

**Trade-off:** `SERIALIZABLE` with `UPDLOCK, HOLDLOCK` range locks also works, but its correctness depends on index choice and it deadlocks more readily. Application locks are explicit and easy to test. Their weakness: only code going through these procedures is protected, so no other code writes `Appointments` times.

## Stored procedures

`sp_CreateAppointment`, `sp_RescheduleAppointment`, `sp_ChangeAppointmentStatus`, `sp_GetAppointments`, `sp_CheckTherapistAvailability`, `sp_GetAvailableSlots`, `sp_GetDailySchedule`, `sp_GetGuests`, `sp_GetDashboardStatistics`, `sp_GetRevenueReport`, `sp_GetAppointmentReport`, `sp_GetTherapistPerformance`, `sp_CompleteTransaction`, `sp_RefundTransaction`.

All take `@TenantId`. No dynamic SQL; sorting uses whitelisted `CASE` expressions, paging uses `OFFSET/FETCH`.

The `sp_` prefix is what your spec asks for, but SQL Server reserves it for system procedures (it searches `master` first). I recommend `usp_` instead.

## Migrations and seed

`SpaFlow.Database` runs numbered scripts once and procedure scripts whenever they change. Seed data is a separate, development-only step with two tenants (so isolation is visible in a demo). Seed passwords come from environment variables.
