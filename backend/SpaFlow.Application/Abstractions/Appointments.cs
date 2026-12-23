using SpaFlow.Domain;

namespace SpaFlow.Application.Abstractions;

public sealed record AppointmentQuery(
    DateOnly? From = null, DateOnly? To = null, int? TherapistId = null, int? GuestId = null, string? Status = null,
    int Page = 1, int PageSize = 100);

/// <summary>Times are UTC; the service adds the spa's local start and end.</summary>
public sealed record AppointmentRecord(
    int Id, int GuestId, string GuestName, string? GuestPreferences, int ServiceId, string ServiceName, int TherapistId,
    string TherapistName, int RoomId, string RoomName, DateTime Date, DateTime StartUtc, DateTime EndUtc, string Status,
    decimal Price, string? Notes, string? CancelReason, byte[] RowVersion,
    bool IsPaid);

public sealed record ServiceTerms(int DurationMinutes, decimal Price);

public sealed record Booking(
    int? Id, byte[]? RowVersion, int UserId, int GuestId, int ServiceId, int TherapistId, int RoomId,
    LocalWindow Window, DateTime StartUtc, DateTime EndUtc, decimal Price, string? Notes);

public sealed record BookingData(IReadOnlyList<TherapistDay> Therapists, IReadOnlyList<RoomDay> Rooms);

public interface IAppointmentRepository
{
    Task<Page<AppointmentRecord>> List(int tenantId, AppointmentQuery query, CancellationToken ct);
    Task<AppointmentRecord?> Find(int tenantId, int id, CancellationToken ct);
    /// <summary>Null when the service is not one this spa currently offers.</summary>
    Task<ServiceTerms?> Terms(int tenantId, int serviceId, CancellationToken ct);
    Task<int?> TherapistForUser(int tenantId, int userId, CancellationToken ct);
    /// <summary>Checks every scheduling rule and writes, atomically.</summary>
    Task<int> Save(int tenantId, Booking booking, CancellationToken ct);
    Task<bool> GuestHasOverlap(int tenantId, int appointmentId, CancellationToken ct);
    /// <summary>False when someone else changed the appointment first.</summary>
    Task<bool> SetStatus(int tenantId, int id, string status, byte[] rowVersion, string? reason, DateTime nowUtc, CancellationToken ct);
    Task<bool> SetNotes(int tenantId, int id, string? notes, byte[] rowVersion, CancellationToken ct);
    Task<BookingData> AvailabilityData(
        int tenantId, int serviceId, DateOnly date, int? therapistId, int? ignoreAppointmentId, DateTime fromUtc,
        DateTime toUtc, CancellationToken ct);
}
