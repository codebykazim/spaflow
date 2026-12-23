namespace SpaFlow.Application.Abstractions;

public sealed record DashboardFigures(
    int TodayAppointments, decimal? TodayRevenue, decimal? MonthRevenue, int? TotalGuests, int? OccupiedRooms, int? TotalRooms);

public sealed record PaymentTotal(DateTime BusinessDate, string Method, decimal Amount);

public sealed record AppointmentCounts(int Total, int Completed, int Cancelled, int NoShow);

public sealed record ServiceCount(string Name, int Bookings);

public sealed record TherapistFigures(string Name, int Completed, int Minutes, decimal Value, int Cancelled, int NoShow);

public sealed record SearchHit(int Id, string Label);

public sealed record SearchResults(
    IReadOnlyList<SearchHit> Guests, IReadOnlyList<SearchHit> Therapists, IReadOnlyList<SearchHit> Services,
    IReadOnlyList<SearchHit> Sales);

public sealed record Notification(long Id, string Kind, string GuestName, DateTime AppointmentDate, DateTime StartUtc, DateTime OccurredAtUtc);

public interface IInsightRepository
{
    Task<DashboardFigures> Dashboard(int tenantId, int? therapistId, DateOnly today, DateTime nowUtc, CancellationToken ct);
    Task<IReadOnlyList<PaymentTotal>> Payments(int tenantId, DateOnly from, DateOnly to, CancellationToken ct);
    Task<(AppointmentCounts Counts, IReadOnlyList<ServiceCount> Services)> Appointments(
        int tenantId, DateOnly from, DateOnly to, CancellationToken ct);
    Task<IReadOnlyList<TherapistFigures>> Therapists(int tenantId, DateOnly from, DateOnly to, CancellationToken ct);
    Task<SearchResults> Search(int tenantId, string term, CancellationToken ct);
    Task<(IReadOnlyList<Notification> Items, int Unread)> Notifications(
        int tenantId, int userId, int? therapistId, CancellationToken ct);
    Task MarkRead(int tenantId, int userId, long upToId, CancellationToken ct);
}
