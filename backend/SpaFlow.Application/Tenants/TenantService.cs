using FluentValidation;
using Microsoft.AspNetCore.Identity;
using SpaFlow.Application.Abstractions;
using SpaFlow.Application.Auth;
using SpaFlow.Domain;

namespace SpaFlow.Application.Tenants;

public sealed record CreateTenantRequest(
    string Name, string Slug, string TimeZoneId, string CurrencyCode,
    string AdminEmail, string AdminFirstName, string AdminLastName);

public sealed record TenantStatusRequest(string Status);

public sealed record CreatedTenant(int Id, string AdminEmail, string TemporaryPassword);

internal static class TenantRules
{
    public static void TimeZone<T>(this IRuleBuilder<T, string> rule) =>
        rule.Must(id => id is not null && (id == "UTC" || id.Contains('/')) && TimeZoneInfo.TryFindSystemTimeZoneById(id, out _))
            .WithMessage("Use an IANA time zone such as Asia/Karachi.");

    public static void Currency<T>(this IRuleBuilder<T, string> rule) =>
        rule.NotEmpty().Matches("^[A-Z]{3}$").WithMessage("Use a three-letter currency code such as PKR.");
}

public sealed class CreateTenantRequestValidator : AbstractValidator<CreateTenantRequest>
{
    public CreateTenantRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(150);
        RuleFor(x => x.Slug).NotEmpty().MaximumLength(80)
            .Matches("^[a-z0-9]+(-[a-z0-9]+)*$").WithMessage("Use lowercase letters, numbers and hyphens.");
        RuleFor(x => x.TimeZoneId).TimeZone();
        RuleFor(x => x.CurrencyCode).Currency();
        RuleFor(x => x.AdminEmail).NotEmpty().EmailAddress().MaximumLength(254);
        RuleFor(x => x.AdminFirstName).NotEmpty().MaximumLength(80);
        RuleFor(x => x.AdminLastName).NotEmpty().MaximumLength(80);
    }
}

public sealed class TenantSettingsValidator : AbstractValidator<TenantSettings>
{
    public TenantSettingsValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(150);
        RuleFor(x => x.TimeZoneId).TimeZone();
        RuleFor(x => x.CurrencyCode).Currency();
        RuleFor(x => x.TaxRate).InclusiveBetween(0, 1).PrecisionScale(5, 4, true);
        RuleFor(x => x.MaxStaffDiscountRate).InclusiveBetween(0, 1).PrecisionScale(5, 4, true);
    }
}

public sealed class TenantStatusRequestValidator : AbstractValidator<TenantStatusRequest>
{
    public TenantStatusRequestValidator() => RuleFor(x => x.Status).Must(s => s is "Active" or "Suspended");
}

public sealed class TenantService(ITenantRepository tenants, IAuditLog audit, IPasswordHasher<object> hasher)
{
    public async Task<TenantSettings> GetSettings(int tenantId, CancellationToken ct) =>
        await tenants.GetSettings(tenantId, ct) ?? throw AppException.NotFound();

    public async Task UpdateSettings(int tenantId, int actorId, TenantSettings settings, CancellationToken ct)
    {
        await tenants.UpdateSettings(tenantId, settings, ct);
        await audit.Write(tenantId, actorId, "tenant.settings_updated", "Tenant", tenantId, ct);
    }

    public Task<Page<TenantSummary>> List(PageRequest page, CancellationToken ct) => tenants.List(page, ct);

    public async Task<TenantSummary> Find(int tenantId, CancellationToken ct) =>
        await tenants.Find(tenantId, ct) ?? throw AppException.NotFound();

    public Task<PlatformStatistics> Statistics(CancellationToken ct) => tenants.Statistics(ct);

    public async Task<CreatedTenant> Create(int actorId, CreateTenantRequest request, CancellationToken ct)
    {
        var password = Passwords.Temporary();
        var admin = new NewUser(request.AdminEmail.Trim(), hasher.HashPassword(new object(), password),
            request.AdminFirstName.Trim(), request.AdminLastName.Trim(), Roles.SpaAdmin);
        var settings = new TenantSettings(request.Name.Trim(), request.TimeZoneId, request.CurrencyCode, 0, 0);

        var id = await tenants.Create(settings, request.Slug, admin, ct)
            ?? throw new AppException(ErrorKind.Conflict, "tenant.duplicate", "That slug or email is already in use.");

        await audit.Write(id, actorId, "tenant.created", "Tenant", id, ct);
        return new CreatedTenant(id, admin.Email, password);
    }

    public async Task SetStatus(int actorId, int tenantId, string status, CancellationToken ct)
    {
        if (!await tenants.SetStatus(tenantId, status, ct))
            throw AppException.NotFound();
        await audit.Write(tenantId, actorId, $"tenant.{status.ToLowerInvariant()}", "Tenant", tenantId, ct);
    }
}
