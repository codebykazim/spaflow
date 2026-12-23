using FluentValidation;
using SpaFlow.Application.Abstractions;

namespace SpaFlow.Application.Catalogue;

public sealed record NameRequest(string Name);
public sealed record ServiceIdsRequest(IReadOnlyList<int> ServiceIds);
public sealed record TherapistIdsRequest(IReadOnlyList<int> TherapistIds);
public sealed record RoomStatusRequest(string Status);

public sealed class NameRequestValidator : AbstractValidator<NameRequest>
{
    public NameRequestValidator() => RuleFor(x => x.Name).NotEmpty().MaximumLength(80);
}

public sealed class ServiceIdsRequestValidator : AbstractValidator<ServiceIdsRequest>
{
    public ServiceIdsRequestValidator() => RuleFor(x => x.ServiceIds).NotNull().Must(ids => ids is null || ids.Count <= 200);
}

public sealed class TherapistIdsRequestValidator : AbstractValidator<TherapistIdsRequest>
{
    public TherapistIdsRequestValidator() => RuleFor(x => x.TherapistIds).NotNull().Must(ids => ids is null || ids.Count <= 200);
}

public sealed class RoomStatusRequestValidator : AbstractValidator<RoomStatusRequest>
{
    public RoomStatusRequestValidator() => RuleFor(x => x.Status).Must(s => s is "Active" or "Maintenance" or "Inactive");
}

public sealed class ServiceInputValidator : AbstractValidator<ServiceInput>
{
    public ServiceInputValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(120);
        RuleFor(x => x.Description).MaximumLength(1000);
        RuleFor(x => x.DurationMinutes).InclusiveBetween(5, 480);
        RuleFor(x => x.Price).InclusiveBetween(0, 1_000_000).PrecisionScale(12, 2, true);
    }
}

public sealed class RoomInputValidator : AbstractValidator<RoomInput>
{
    public RoomInputValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(80);
        RuleFor(x => x.Capacity).InclusiveBetween(1, 100);
    }
}

public sealed class TherapistInputValidator : AbstractValidator<TherapistInput>
{
    public TherapistInputValidator()
    {
        RuleFor(x => x.FirstName).NotEmpty().MaximumLength(80);
        RuleFor(x => x.LastName).NotEmpty().MaximumLength(80);
        RuleFor(x => x.Phone).NotEmpty().MaximumLength(30);
        RuleFor(x => x.Email).EmailAddress().MaximumLength(254).When(x => !string.IsNullOrWhiteSpace(x.Email));
        RuleFor(x => x.Bio).MaximumLength(1000);
    }
}

public sealed class GuestInputValidator : AbstractValidator<GuestInput>
{
    public GuestInputValidator(TimeProvider clock)
    {
        RuleFor(x => x.FirstName).NotEmpty().MaximumLength(80);
        RuleFor(x => x.LastName).NotEmpty().MaximumLength(80);
        RuleFor(x => x.Phone).NotEmpty().MaximumLength(30);
        RuleFor(x => x.Email).EmailAddress().MaximumLength(254).When(x => !string.IsNullOrWhiteSpace(x.Email));
        RuleFor(x => x.DateOfBirth)
            .Must(d => d is null || (d.Value.Year >= 1900 && d < DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime)))
            .WithMessage("Enter a date in the past.");
        RuleFor(x => x.Gender).MaximumLength(30);
        RuleFor(x => x.Address).MaximumLength(300);
        RuleFor(x => x.Preferences).MaximumLength(1000);
        RuleFor(x => x.Notes).MaximumLength(2000);
    }
}

public sealed class TimeOffInputValidator : AbstractValidator<TimeOffInput>
{
    public TimeOffInputValidator()
    {
        RuleFor(x => x.StartDate).NotEmpty();
        RuleFor(x => x.EndDate).GreaterThanOrEqualTo(x => x.StartDate);
        RuleFor(x => x.Reason).MaximumLength(200);
    }
}

public sealed class ScheduleInputValidator : AbstractValidator<ScheduleInput>
{
    public ScheduleInputValidator()
    {
        RuleFor(x => x.Shifts).NotNull().Must(p => p is null || p.Count <= 50);
        RuleFor(x => x.Breaks).NotNull().Must(p => p is null || p.Count <= 50);
    }
}
