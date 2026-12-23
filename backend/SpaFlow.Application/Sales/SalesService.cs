using FluentValidation;
using SpaFlow.Application.Abstractions;
using SpaFlow.Domain;

namespace SpaFlow.Application.Sales;

public sealed record SaleItemRequest(
    string Type, int Id, int Quantity, int? AppointmentId = null, int? PackagePurchaseId = null);

/// <summary>No prices: the server works out every amount.</summary>
public sealed record SaleRequest(int? GuestId, IReadOnlyList<SaleItemRequest> Items, decimal Discount);

public sealed record PayRequest(string Method, decimal Amount);

public sealed record Quote(
    IReadOnlyList<SaleLine> Items, decimal Subtotal, decimal DiscountTotal, decimal TaxRate, decimal TaxTotal, decimal Total);

public sealed class SaleRequestValidator : AbstractValidator<SaleRequest>
{
    public SaleRequestValidator()
    {
        RuleFor(x => x.Items).NotEmpty().Must(i => i is null || i.Count <= 30);
        RuleFor(x => x.Discount).GreaterThanOrEqualTo(0).PrecisionScale(12, 2, true);
        RuleForEach(x => x.Items).ChildRules(item =>
        {
            item.RuleFor(i => i.Type).Must(t => t is "Service" or "Package" or "Membership");
            item.RuleFor(i => i.Quantity).InclusiveBetween(1, 20);
            item.RuleFor(i => i.Quantity).Equal(1).When(i => i.Type != "Service" || i.AppointmentId is not null)
                .WithMessage("Sell these one at a time.");
            item.RuleFor(i => i.AppointmentId).Null().When(i => i.Type != "Service");
            item.RuleFor(i => i.PackagePurchaseId).Null().When(i => i.AppointmentId is null)
                .WithMessage("A package session is used against an appointment.");
        });
        RuleFor(x => x.Items)
            .Must(i => i is null || i.Where(x => x.AppointmentId != null).GroupBy(x => x.AppointmentId).All(g => g.Count() == 1))
            .WithMessage("An appointment can appear only once.");
    }
}

public sealed class PayRequestValidator : AbstractValidator<PayRequest>
{
    public PayRequestValidator()
    {
        RuleFor(x => x.Method).Must(m => m is "Cash" or "Card" or "Other");
        RuleFor(x => x.Amount).GreaterThanOrEqualTo(0).PrecisionScale(12, 2, true);
    }
}

public sealed class MembershipPlanInputValidator : AbstractValidator<MembershipPlanInput>
{
    public MembershipPlanInputValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(120);
        RuleFor(x => x.Price).InclusiveBetween(0, 1_000_000).PrecisionScale(12, 2, true);
        RuleFor(x => x.DurationDays).InclusiveBetween(1, 3660);
        RuleFor(x => x.ServiceDiscountRate).InclusiveBetween(0, 1).PrecisionScale(5, 4, true);
        RuleFor(x => x.BenefitsText).MaximumLength(1000);
    }
}

public sealed class PackageInputValidator : AbstractValidator<PackageInput>
{
    public PackageInputValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(120);
        RuleFor(x => x.SessionCount).InclusiveBetween(1, 200);
        RuleFor(x => x.Price).InclusiveBetween(0, 1_000_000).PrecisionScale(12, 2, true);
        RuleFor(x => x.ValidityDays).InclusiveBetween(1, 3660);
    }
}

public sealed class SalesService(
    IMoneyRepository money, IAppointmentRepository appointments, ITenantRepository tenants, IAuditLog audit,
    TimeProvider clock)
{
    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    public async Task<DateOnly> Today(int tenantId, CancellationToken ct) => Today(await Settings(tenantId, ct));

    public async Task<Quote> Quote(int tenantId, string role, SaleRequest request, CancellationToken ct)
    {
        var (sale, _) = await Build(tenantId, 0, role, request, ct);
        return new Quote(
            sale.Items.Select(i => new SaleLine(i.Description, i.Quantity, i.UnitPrice, i.DiscountAmount, i.TaxAmount, i.LineTotal)).ToList(),
            sale.Subtotal, sale.DiscountTotal, sale.TaxRate, sale.TaxTotal, sale.Total);
    }

    public async Task<int> Create(int tenantId, int userId, string role, SaleRequest request, CancellationToken ct)
    {
        var (sale, _) = await Build(tenantId, userId, role, request, ct);
        var id = await money.CreateSale(tenantId, sale, ct);
        await audit.Write(tenantId, userId, "sale.created", "Transaction", id, ct);
        return id;
    }

    public async Task<SaleDetail> Get(int tenantId, int id, CancellationToken ct) =>
        await money.FindSale(tenantId, id, ct) ?? throw AppException.NotFound();

    public async Task<SaleDetail> Pay(int tenantId, int userId, int id, string key, PayRequest request, CancellationToken ct)
    {
        await money.Pay(tenantId, id, key, request.Method, request.Amount, userId, await Today(tenantId, ct), Now, ct);
        await audit.Write(tenantId, userId, "sale.paid", "Transaction", id, ct);
        return await Get(tenantId, id, ct);
    }

    public async Task Cancel(int tenantId, int userId, int id, CancellationToken ct)
    {
        await Get(tenantId, id, ct);
        if (!await money.Cancel(tenantId, id, ct))
            throw new AppException(ErrorKind.Conflict, "sale.not_pending", "Only an unpaid sale can be cancelled.");
        await audit.Write(tenantId, userId, "sale.cancelled", "Transaction", id, ct);
    }

    public async Task Refund(int tenantId, int userId, int id, CancellationToken ct)
    {
        await money.Refund(tenantId, id, userId, await Today(tenantId, ct), Now, ct);
        await audit.Write(tenantId, userId, "sale.refunded", "Transaction", id, ct);
    }

    private async Task<TenantSettings> Settings(int tenantId, CancellationToken ct) =>
        await tenants.GetSettings(tenantId, ct) ?? throw AppException.NotFound();

    private DateOnly Today(TenantSettings settings) => DateOnly.FromDateTime(
        TimeZoneInfo.ConvertTimeFromUtc(Now, TimeZoneInfo.FindSystemTimeZoneById(settings.TimeZoneId)));

    private sealed record Draft(
        string Type, int? ServiceId, int? PackageId, int? PlanId, int? AppointmentId, int? PurchaseId, string Description,
        int Quantity, decimal UnitPrice);

    private async Task<(NewSale, Bill)> Build(int tenantId, int userId, string role, SaleRequest request, CancellationToken ct)
    {
        var settings = await Settings(tenantId, ct);
        var today = Today(settings);

        if (request.GuestId is { } guestId && !await money.GuestExists(tenantId, guestId, ct))
            throw Rule("reference.invalid", "That guest does not exist.");
        if (request.GuestId is null && request.Items.Any(i => i.Type != "Service" || i.AppointmentId is not null))
            throw Rule("sale.guest_required", "Choose a guest for this sale.");

        var plans = await money.Plans(tenantId, ct);
        var packages = await money.Packages(tenantId, ct);
        var held = request.GuestId is { } g ? await money.GuestPackages(tenantId, g, today, ct) : [];
        var drafts = new List<Draft>();

        foreach (var item in request.Items)
        {
            if (item.Type == "Membership")
            {
                var plan = plans.FirstOrDefault(p => p.Id == item.Id && p.IsActive) ?? throw Unavailable();
                drafts.Add(new Draft(item.Type, null, null, plan.Id, null, null, plan.Name, 1, plan.Price));
            }
            else if (item.Type == "Package")
            {
                var package = packages.FirstOrDefault(p => p.Id == item.Id && p.IsActive) ?? throw Unavailable();
                drafts.Add(new Draft(item.Type, null, package.Id, null, null, null, package.Name, 1, package.Price));
            }
            else if (item.AppointmentId is { } appointmentId)
            {
                var appointment = await money.Appointment(tenantId, appointmentId, ct);
                if (appointment is null || appointment.GuestId != request.GuestId || appointment.ServiceId != item.Id
                    || appointment.Status is AppointmentStatus.Cancelled or AppointmentStatus.NoShow)
                    throw Rule("sale.appointment_invalid", "That appointment cannot be billed to this guest.");
                drafts.Add(new Draft(item.Type, item.Id, null, null, appointmentId, item.PackagePurchaseId,
                    appointment.ServiceName, 1, appointment.Price));
            }
            else
            {
                var terms = await appointments.Terms(tenantId, item.Id, ct) ?? throw Unavailable();
                var name = await money.ServiceName(tenantId, item.Id, ct);
                drafts.Add(new Draft(item.Type, item.Id, null, null, null, null, name, item.Quantity, terms.Price));
            }
        }

        foreach (var use in drafts.Where(d => d.PurchaseId is not null).GroupBy(d => d.PurchaseId))
        {
            var package = held.FirstOrDefault(p => p.Id == use.Key);
            if (package is null || package.SessionsLeft < use.Count() || use.Any(d => d.ServiceId != package.ServiceId))
                throw Rule("sale.package_unusable", "That package cannot cover this treatment.");
        }

        var membership = request.GuestId is { } member ? await money.CurrentMembership(tenantId, member, today, ct) : null;
        var lines = drafts.Select(d => new PriceLine(d.UnitPrice, d.Quantity, d.Type == "Service", d.PurchaseId is not null)).ToList();
        var rate = membership?.DiscountRate ?? 0;

        if (role != Roles.SpaAdmin
            && request.Discount > Pricing.Round(Pricing.Discountable(lines, rate) * settings.MaxStaffDiscountRate))
            throw Rule("sale.discount_over_limit", "That discount needs an admin.");

        var bill = Pricing.Price(lines, rate, request.Discount, settings.TaxRate);
        var items = drafts.Zip(bill.Lines, (d, p) => new SaleItem(
            d.Type, d.ServiceId, d.PackageId, d.PlanId, d.AppointmentId, d.PurchaseId,
            d.Type == "Service" && d.PurchaseId is null && rate > 0 ? membership!.Id : null,
            d.Description, d.Quantity, d.UnitPrice, p.Discount, p.Tax, p.LineTotal)).ToList();

        return (new NewSale(request.GuestId, bill.Subtotal, bill.DiscountTotal, settings.TaxRate, bill.TaxTotal, bill.Total,
            today, userId, items), bill);
    }

    private static AppException Rule(string code, string message) => new(ErrorKind.Rule, code, message);

    private static AppException Unavailable() => Rule("sale.item_unavailable", "One of the items is not on sale.");
}
