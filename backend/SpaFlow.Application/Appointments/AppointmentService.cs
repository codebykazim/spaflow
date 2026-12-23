using FluentValidation;
using SpaFlow.Application.Abstractions;
using SpaFlow.Domain;

namespace SpaFlow.Application.Appointments;

public sealed record Caller(int TenantId, int UserId, string Role);

public sealed record BookRequest(
    int GuestId, int ServiceId, int TherapistId, int RoomId, DateTimeOffset StartUtc, string? Notes);

public sealed record RescheduleRequest(int TherapistId, int RoomId, DateTimeOffset StartUtc, byte[] RowVersion);

public sealed record StatusRequest(string Status, byte[] RowVersion, string? Reason);

public sealed record NotesRequest(string? Notes, byte[] RowVersion);

public sealed record Booked(int Id, bool GuestOverlap);

public sealed record AppointmentView(
    int Id, int GuestId, string GuestName, string? GuestPreferences, int ServiceId, string ServiceName, int TherapistId,
    string TherapistName, int RoomId, string RoomName, DateOnly Date, TimeOnly StartTime, TimeOnly EndTime,
    DateTime StartUtc, DateTime EndUtc, string Status, decimal Price, string? Notes, string? CancelReason, byte[] RowVersion,
    bool IsPaid);

public sealed record SlotView(int TherapistId, DateTime StartUtc, TimeOnly StartTime, IReadOnlyList<int> RoomIds);

public sealed class BookRequestValidator : AbstractValidator<BookRequest>
{
    public BookRequestValidator()
    {
        RuleFor(x => x.StartUtc.Year).InclusiveBetween(SupportedDates.FirstYear, SupportedDates.LastYear);
        RuleFor(x => x.StartUtc).Must(t => t.UtcTicks % TimeSpan.TicksPerMinute == 0).WithMessage("Use whole minutes.");
        RuleFor(x => x.Notes).MaximumLength(1000);
    }
}

public sealed class RescheduleRequestValidator : AbstractValidator<RescheduleRequest>
{
    public RescheduleRequestValidator()
    {
        RuleFor(x => x.StartUtc.Year).InclusiveBetween(SupportedDates.FirstYear, SupportedDates.LastYear);
        RuleFor(x => x.StartUtc).Must(t => t.UtcTicks % TimeSpan.TicksPerMinute == 0).WithMessage("Use whole minutes.");
        RuleFor(x => x.RowVersion).NotEmpty();
    }
}

public sealed class StatusRequestValidator : AbstractValidator<StatusRequest>
{
    public StatusRequestValidator()
    {
        RuleFor(x => x.Status).NotEmpty().MaximumLength(20);
        RuleFor(x => x.RowVersion).NotEmpty();
        RuleFor(x => x.Reason).MaximumLength(300);
    }
}

public sealed class NotesRequestValidator : AbstractValidator<NotesRequest>
{
    public NotesRequestValidator()
    {
        RuleFor(x => x.Notes).MaximumLength(1000);
        RuleFor(x => x.RowVersion).NotEmpty();
    }
}

public sealed class AppointmentService(
    IAppointmentRepository appointments, ITenantRepository tenants, IAuditLog audit, TimeProvider clock)
{
    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    public async Task<Page<AppointmentView>> List(Caller caller, AppointmentQuery query, CancellationToken ct)
    {
        // A therapist is held to their own diary whatever the query asks for.
        if (caller.Role == Roles.Therapist)
            query = query with { TherapistId = await appointments.TherapistForUser(caller.TenantId, caller.UserId, ct) ?? -1 };

        var zone = await Zone(caller.TenantId, ct);
        var page = await appointments.List(caller.TenantId, query, ct);
        return new Page<AppointmentView>(page.Items.Select(a => View(a, zone)).ToList(), page.PageNumber, page.PageSize, page.TotalCount);
    }

    public async Task<AppointmentView> Get(Caller caller, int id, CancellationToken ct) =>
        View(await Require(caller, id, ct), await Zone(caller.TenantId, ct));

    public async Task<Booked> Book(Caller caller, BookRequest request, CancellationToken ct)
    {
        var id = await Save(caller, null, null, request.GuestId, request.ServiceId, request.TherapistId, request.RoomId,
            request.StartUtc, null, request.Notes, ct);
        await audit.Write(caller.TenantId, caller.UserId, "appointment.booked", "Appointment", id, ct);
        return new Booked(id, await appointments.GuestHasOverlap(caller.TenantId, id, ct));
    }

    public async Task Reschedule(Caller caller, int id, RescheduleRequest request, CancellationToken ct)
    {
        var current = await Require(caller, id, ct);
        if (!current.RowVersion.SequenceEqual(request.RowVersion)) throw Changed();
        if (!AppointmentStatus.CanReschedule(current.Status))
            throw Rule("appointment.invalid_status", "This appointment can no longer be moved.");

        // The agreed price is kept; only who, where and when change.
        await Save(caller, id, request.RowVersion, current.GuestId, current.ServiceId, request.TherapistId, request.RoomId,
            request.StartUtc, current.Price, current.Notes, ct);
        await audit.Write(caller.TenantId, caller.UserId, "appointment.rescheduled", "Appointment", id, ct);
    }

    public async Task ChangeStatus(Caller caller, int id, StatusRequest request, CancellationToken ct)
    {
        var current = await Require(caller, id, ct);
        if (caller.Role == Roles.Therapist
            && (current.Status, request.Status) is not (
                (AppointmentStatus.CheckedIn, AppointmentStatus.InProgress) or
                (AppointmentStatus.InProgress, AppointmentStatus.Completed)))
            throw Rule("appointment.not_allowed", "Therapists can only start and complete checked-in treatments.");

        if (!AppointmentStatus.CanChange(current.Status, request.Status))
            throw Rule("appointment.invalid_status", $"A {current.Status} appointment cannot become {request.Status}.");
        if (request.Status == AppointmentStatus.NoShow && Now < current.StartUtc)
            throw Rule("appointment.not_started", "A guest cannot be a no-show before the start time.");

        if (request.Status == AppointmentStatus.CheckedIn)
        {
            var today = TimeZoneInfo.ConvertTimeFromUtc(Now, await Zone(caller.TenantId, ct)).Date;
            if (current.Date.Date > today)
                throw Rule("appointment.too_early", "A guest can be checked in on the day of the appointment.");
        }

        if (!await appointments.SetStatus(caller.TenantId, id, request.Status, request.RowVersion, request.Reason, Now, ct))
            throw Changed();
        await audit.Write(caller.TenantId, caller.UserId, $"appointment.{request.Status.ToLowerInvariant()}", "Appointment", id, ct);
    }

    public async Task Cancel(Caller caller, int id, CancellationToken ct)
    {
        var current = await Require(caller, id, ct);
        await ChangeStatus(caller, id, new StatusRequest(AppointmentStatus.Cancelled, current.RowVersion, null), ct);
    }

    public async Task SetNotes(Caller caller, int id, NotesRequest request, CancellationToken ct)
    {
        await Require(caller, id, ct);
        if (!await appointments.SetNotes(caller.TenantId, id, request.Notes, request.RowVersion, ct)) throw Changed();
    }

    public async Task<IReadOnlyList<SlotView>> Slots(
        int tenantId, int serviceId, DateOnly date, int? therapistId, int? ignoreAppointmentId, CancellationToken ct)
    {
        SupportedDates.Require(date);
        var terms = await appointments.Terms(tenantId, serviceId, ct) ?? throw Unavailable();
        var zone = await Zone(tenantId, ct);
        // Wide enough to hold the whole local day in any time zone.
        var midnight = date.ToDateTime(TimeOnly.MinValue);
        var data = await appointments.AvailabilityData(
            tenantId, serviceId, date, therapistId, ignoreAppointmentId, midnight.AddDays(-1), midnight.AddDays(2), ct);

        return Availability.FindSlots(zone, date, terms.DurationMinutes, data.Therapists, data.Rooms, Now)
            .Select(s => new SlotView(s.TherapistId, Utc(s.StartUtc), Local(s.StartUtc, zone), s.RoomIds))
            .ToList();
    }

    private async Task<int> Save(
        Caller caller, int? id, byte[]? rowVersion, int guestId, int serviceId, int therapistId, int roomId,
        DateTimeOffset start, decimal? agreedPrice, string? notes, CancellationToken ct)
    {
        var terms = await appointments.Terms(caller.TenantId, serviceId, ct) ?? throw Unavailable();
        var startUtc = start.UtcDateTime;
        if (startUtc <= Now) throw Rule("appointment.in_past", "Choose a time in the future.");

        var window = LocalWindow.From(await Zone(caller.TenantId, ct), startUtc, terms.DurationMinutes)
            ?? throw Rule("appointment.outside_hours", "The appointment would run past midnight.");

        return await appointments.Save(caller.TenantId, new Booking(
            id, rowVersion, caller.UserId, guestId, serviceId, therapistId, roomId, window, startUtc,
            startUtc.AddMinutes(terms.DurationMinutes), agreedPrice ?? terms.Price,
            string.IsNullOrWhiteSpace(notes) ? null : notes.Trim()), ct);
    }

    private async Task<AppointmentRecord> Require(Caller caller, int id, CancellationToken ct)
    {
        var appointment = await appointments.Find(caller.TenantId, id, ct) ?? throw AppException.NotFound();
        if (caller.Role == Roles.Therapist
            && appointment.TherapistId != await appointments.TherapistForUser(caller.TenantId, caller.UserId, ct))
            throw AppException.NotFound();
        return appointment;
    }

    private async Task<TimeZoneInfo> Zone(int tenantId, CancellationToken ct) =>
        TimeZoneInfo.FindSystemTimeZoneById((await tenants.GetSettings(tenantId, ct) ?? throw AppException.NotFound()).TimeZoneId);

    private static DateTime Utc(DateTime value) => DateTime.SpecifyKind(value, DateTimeKind.Utc);

    private static TimeOnly Local(DateTime utc, TimeZoneInfo zone) =>
        TimeOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(Utc(utc), zone));

    private static AppointmentView View(AppointmentRecord a, TimeZoneInfo zone) => new(
        a.Id, a.GuestId, a.GuestName, a.GuestPreferences, a.ServiceId, a.ServiceName, a.TherapistId, a.TherapistName,
        a.RoomId, a.RoomName, DateOnly.FromDateTime(a.Date), Local(a.StartUtc, zone), Local(a.EndUtc, zone),
        Utc(a.StartUtc), Utc(a.EndUtc), a.Status, a.Price, a.Notes, a.CancelReason, a.RowVersion, a.IsPaid);

    private static AppException Rule(string code, string message) => new(ErrorKind.Rule, code, message);

    private static AppException Unavailable() => Rule("appointment.service_unavailable", "That service is not available.");

    private static AppException Changed() =>
        new(ErrorKind.Conflict, "appointment.changed", "Someone else changed this appointment. Reload and try again.");
}
