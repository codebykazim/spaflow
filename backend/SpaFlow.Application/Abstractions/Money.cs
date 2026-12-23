namespace SpaFlow.Application.Abstractions;

public sealed record MembershipPlan(
    int Id, string Name, decimal Price, int DurationDays, decimal ServiceDiscountRate, string BenefitsText, bool IsActive);

public sealed record MembershipPlanInput(
    string Name, decimal Price, int DurationDays, decimal ServiceDiscountRate, string? BenefitsText, bool IsActive = true);

public sealed record Package(
    int Id, string Name, int ServiceId, int SessionCount, decimal Price, int ValidityDays, bool IsActive);

public sealed record PackageInput(
    string Name, int ServiceId, int SessionCount, decimal Price, int ValidityDays, bool IsActive = true);

public sealed record GuestMembershipView(int Id, string PlanName, DateOnly StartDate, DateOnly EndDate, decimal DiscountRate, string Status);

public sealed record GuestPackageView(int Id, string PackageName, int ServiceId, int SessionsTotal, int SessionsLeft, DateOnly ExpiresOn);

public sealed record ActiveMembership(int Id, decimal DiscountRate);

public sealed record BillableAppointment(int GuestId, int ServiceId, string ServiceName, decimal Price, string Status);

public sealed record SaleItem(
    string ItemType, int? ServiceId, int? PackageId, int? PlanId, int? AppointmentId, int? PackagePurchaseId,
    int? MembershipId, string Description, int Quantity, decimal UnitPrice, decimal DiscountAmount, decimal TaxAmount,
    decimal LineTotal);

public sealed record NewSale(
    int? GuestId, decimal Subtotal, decimal DiscountTotal, decimal TaxRate, decimal TaxTotal, decimal Total,
    DateOnly BusinessDate, int UserId, IReadOnlyList<SaleItem> Items);

public sealed record SaleSummary(
    int Id, string ReceiptNumber, string? GuestName, string Status, decimal Total, DateOnly BusinessDate);

public sealed record SaleDetail(
    int Id, string ReceiptNumber, int? GuestId, string? GuestName, string Status, decimal Subtotal, decimal DiscountTotal,
    decimal TaxRate, decimal TaxTotal, decimal Total, DateOnly BusinessDate, string? Method, IReadOnlyList<SaleLine> Items);

public sealed record SaleLine(
    string Description, int Quantity, decimal UnitPrice, decimal DiscountAmount, decimal TaxAmount, decimal LineTotal);

public interface IMoneyRepository
{
    Task<IReadOnlyList<MembershipPlan>> Plans(int tenantId, CancellationToken ct);
    /// <summary>Creates when <paramref name="id"/> is null. Null when the id is not this spa's.</summary>
    Task<int?> SavePlan(int tenantId, int? id, MembershipPlanInput input, CancellationToken ct);
    Task<IReadOnlyList<Package>> Packages(int tenantId, CancellationToken ct);
    Task<int?> SavePackage(int tenantId, int? id, PackageInput input, CancellationToken ct);
    Task<IReadOnlyList<GuestMembershipView>> GuestMemberships(int tenantId, int guestId, DateOnly today, CancellationToken ct);
    Task<IReadOnlyList<GuestPackageView>> GuestPackages(int tenantId, int guestId, DateOnly today, CancellationToken ct);
    Task<bool> GuestExists(int tenantId, int guestId, CancellationToken ct);
    Task<ActiveMembership?> CurrentMembership(int tenantId, int guestId, DateOnly today, CancellationToken ct);
    Task<BillableAppointment?> Appointment(int tenantId, int appointmentId, CancellationToken ct);
    Task<string> ServiceName(int tenantId, int serviceId, CancellationToken ct);

    Task<int> CreateSale(int tenantId, NewSale sale, CancellationToken ct);
    Task<Page<SaleSummary>> Sales(int tenantId, PageRequest page, CancellationToken ct);
    Task<SaleDetail?> FindSale(int tenantId, int id, CancellationToken ct);
    Task Pay(int tenantId, int id, string key, string method, decimal amount, int userId, DateOnly today, DateTime nowUtc, CancellationToken ct);
    Task<bool> Cancel(int tenantId, int id, CancellationToken ct);
    Task Refund(int tenantId, int id, int userId, DateOnly today, DateTime nowUtc, CancellationToken ct);
}
