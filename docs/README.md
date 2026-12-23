# SpaFlow planning documents

1. [Architecture and repository layout](01-architecture.md)
2. [Database schema and ER diagram](02-database.md)
3. [API specification](03-api.md)
4. [Security, tenancy, testing, risks](04-security-testing-risks.md)
5. [Module plan and roadmap](05-plan.md)

## Questions to settle before M1

1. **.NET version.** .NET 8 is out of support since 10 November 2026. Recommended: .NET 10 LTS.
2. **Locations.** Is one tenant one spa? Recommended: yes. A hotel group with several sites would need `LocationId` on rooms, therapists, appointments and transactions, which is costly to add later.
3. **Notifications bell.** The spec asks for it but defines no notifications. Recommended: in-app notices for new, changed and cancelled appointments, added in M6.
4. **Development database.** Recommended: the local SQL Server now, the container in M8.

## Assumptions (change any of them)

- A room holds one appointment at a time; `Capacity` is informational.
- A room is eligible only if its type matches the service and the service is listed for that room.
- A guest cannot have two overlapping appointments (warning only, not in the spec).
- No cleaning buffer between appointments.
- One tax rate and one currency per tenant; tax is added on top of prices.
- Receptionists may discount up to a tenant-set limit; Spa Admin may exceed it.
- Payments are recorded, not processed: no payment gateway.
- One payment method per transaction; full refunds only.
- No product inventory, no email or SMS, so password reset is done by the Spa Admin.
- One user belongs to one tenant and has one role in the UI.
- Procedure prefix `usp_` rather than `sp_`.

Review record: [06-hardening.md](06-hardening.md).
