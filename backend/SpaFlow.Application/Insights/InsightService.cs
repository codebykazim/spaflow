using SpaFlow.Application.Abstractions;
using SpaFlow.Application.Appointments;
using SpaFlow.Domain;

namespace SpaFlow.Application.Insights;

public sealed record Dashboard(
    int TodayAppointments, decimal? TodayRevenue, decimal? MonthRevenue, int? TotalGuests, int? OccupiedRooms,
    int? TotalRooms, IReadOnlyList<AppointmentView> Upcoming);

public sealed record RevenuePoint(string Period, decimal Amount);

public sealed record MethodTotal(string Method, decimal Amount);

public sealed record AppointmentReport(int Total, int Completed, int Cancelled, int NoShow, decimal CancellationRate);

public sealed class InsightService(
    IInsightRepository insights, IAppointmentRepository appointments, AppointmentService diary, ITenantRepository tenants,
    TimeProvider clock)
{
    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    public async Task<Dashboard> Dashboard(Caller caller, CancellationToken ct)
    {
        var settings = await tenants.GetSettings(caller.TenantId, ct) ?? throw AppException.NotFound();
        var zone = TimeZoneInfo.FindSystemTimeZoneById(settings.TimeZoneId);
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(Now, zone));
        var therapistId = await OwnTherapist(caller, ct);

        var figures = await insights.Dashboard(caller.TenantId, therapistId, today, Now, ct);
        var ahead = await diary.List(caller, new AppointmentQuery(From: today, To: today.AddDays(7), PageSize: 200), ct);
        var upcoming = ahead.Items
            .Where(a => a.StartUtc > Now && a.Status is "Pending" or "Confirmed" or "CheckedIn")
            .Take(5).ToList();

        return new Dashboard(figures.TodayAppointments, figures.TodayRevenue, figures.MonthRevenue, figures.TotalGuests,
            figures.OccupiedRooms, figures.TotalRooms, upcoming);
    }

    public async Task<IReadOnlyList<RevenuePoint>> Revenue(int tenantId, DateOnly from, DateOnly to, string groupBy, CancellationToken ct)
    {
        Check(from, to);
        var byMonth = groupBy == "month";
        string Period(DateOnly date) => date.ToString(byMonth ? "yyyy-MM" : "yyyy-MM-dd");

        var totals = (await insights.Payments(tenantId, from, to, ct))
            .GroupBy(p => Period(DateOnly.FromDateTime(p.BusinessDate)))
            .ToDictionary(g => g.Key, g => g.Sum(p => p.Amount));

        // Periods without payments are listed as zero, so a chart does not hide quiet days.
        return Enumerable.Range(0, to.DayNumber - from.DayNumber + 1)
            .Select(offset => Period(from.AddDays(offset)))
            .Distinct()
            .Select(period => new RevenuePoint(period, totals.GetValueOrDefault(period)))
            .ToList();
    }

    public async Task<IReadOnlyList<MethodTotal>> ByMethod(int tenantId, DateOnly from, DateOnly to, CancellationToken ct)
    {
        Check(from, to);
        return (await insights.Payments(tenantId, from, to, ct))
            .GroupBy(p => p.Method)
            .Select(g => new MethodTotal(g.Key, g.Sum(p => p.Amount)))
            .OrderByDescending(m => m.Amount).ThenBy(m => m.Method)
            .ToList();
    }

    public async Task<AppointmentReport> AppointmentFigures(int tenantId, DateOnly from, DateOnly to, CancellationToken ct)
    {
        Check(from, to);
        var (c, _) = await insights.Appointments(tenantId, from, to, ct);
        var rate = c.Total == 0 ? 0 : Math.Round((decimal)c.Cancelled / c.Total, 4);
        return new AppointmentReport(c.Total, c.Completed, c.Cancelled, c.NoShow, rate);
    }

    public async Task<IReadOnlyList<ServiceCount>> PopularServices(int tenantId, DateOnly from, DateOnly to, CancellationToken ct)
    {
        Check(from, to);
        return (await insights.Appointments(tenantId, from, to, ct)).Services;
    }

    public Task<IReadOnlyList<TherapistFigures>> Therapists(int tenantId, DateOnly from, DateOnly to, CancellationToken ct)
    {
        Check(from, to);
        return insights.Therapists(tenantId, from, to, ct);
    }

    public async Task<(IReadOnlyList<Notification> Items, int Unread)> Notifications(Caller caller, CancellationToken ct) =>
        await insights.Notifications(caller.TenantId, caller.UserId, await OwnTherapist(caller, ct), ct);

    private async Task<int?> OwnTherapist(Caller caller, CancellationToken ct) => caller.Role == Roles.Therapist
        ? await appointments.TherapistForUser(caller.TenantId, caller.UserId, ct) ?? -1
        : null;

    private static void Check(DateOnly from, DateOnly to)
    {
        SupportedDates.Require(from, to);
        if (to < from || to.DayNumber - from.DayNumber > 731)
            throw new AppException(ErrorKind.Rule, "report.invalid_range", "Choose a start before the end, at most two years apart.");
    }
}
