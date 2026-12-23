using SpaFlow.Domain;

namespace SpaFlow.Application.Abstractions;

public sealed record Lookup(int Id, string Name);

public sealed record ServiceRow(
    int Id, string Name, int CategoryId, int RequiredRoomTypeId, int DurationMinutes, decimal Price, bool IsActive);

public sealed record ServiceInput(
    int CategoryId, int RequiredRoomTypeId, string Name, string? Description, int DurationMinutes, decimal Price,
    bool IsActive = true);

public sealed record ServiceDetail(
    int Id, int CategoryId, int RequiredRoomTypeId, string Name, string Description, int DurationMinutes,
    decimal Price, bool IsActive, IReadOnlyList<int> TherapistIds);

public sealed record RoomRow(int Id, string Name, int RoomTypeId, int Capacity, string Status);

public sealed record RoomInput(string Name, int RoomTypeId, int Capacity);

public sealed record RoomDetail(int Id, string Name, int RoomTypeId, int Capacity, string Status, IReadOnlyList<int> ServiceIds);

public sealed record TherapistRow(int Id, string FirstName, string LastName, string? Email, string Phone, bool IsActive);

public sealed record TherapistInput(
    string FirstName, string LastName, string? Email, string Phone, string? Bio, int? UserId, bool IsActive = true);

public sealed record TherapistDetail(
    int Id, int? UserId, string FirstName, string LastName, string? Email, string Phone, string? Bio, bool IsActive,
    IReadOnlyList<int> ServiceIds);

public sealed record TimeOff(int Id, DateOnly StartDate, DateOnly EndDate, string? Reason);

public sealed record TimeOffInput(DateOnly StartDate, DateOnly EndDate, string? Reason);

public sealed record ScheduleInput(IReadOnlyList<WorkPeriod> Shifts, IReadOnlyList<WorkPeriod> Breaks);

public sealed record TherapistSchedule(
    IReadOnlyList<WorkPeriod> Shifts, IReadOnlyList<WorkPeriod> Breaks, IReadOnlyList<TimeOff> TimeOff);

public sealed record GuestRow(int Id, string FirstName, string LastName, string? Email, string Phone);

public sealed record GuestInput(
    string FirstName, string LastName, string? Email, string Phone, DateOnly? DateOfBirth, string? Gender,
    string? Address, string? Preferences, string? Notes);

public sealed record GuestDetail(
    int Id, string FirstName, string LastName, string? Email, string Phone, DateOnly? DateOfBirth, string? Gender,
    string? Address, string? Preferences, string? Notes);

public enum LookupKind { ServiceCategory, RoomType }

/// <summary>
/// Soft-deletable items of one spa. Every method takes the tenant. Writes throw
/// <see cref="AppException"/> for a duplicate or a reference that is not this spa's.
/// </summary>
public interface ICrudRepository<TRow, TDetail, in TInput>
{
    Task<Page<TRow>> List(int tenantId, PageRequest page, CancellationToken ct);
    Task<TDetail?> Find(int tenantId, int id, CancellationToken ct);
    Task<int> Create(int tenantId, TInput input, CancellationToken ct);
    /// <summary>False when the item does not exist in this spa.</summary>
    Task<bool> Update(int tenantId, int id, TInput input, CancellationToken ct);
    Task<bool> Delete(int tenantId, int id, CancellationToken ct);
}

public interface ICatalogueRepository
{
    Task<IReadOnlyList<Lookup>> Lookups(int tenantId, LookupKind kind, CancellationToken ct);
    Task<int> AddLookup(int tenantId, LookupKind kind, string name, CancellationToken ct);
    Task SetServiceTherapists(int tenantId, int serviceId, IReadOnlyCollection<int> therapistIds, CancellationToken ct);
    Task SetRoomServices(int tenantId, int roomId, IReadOnlyCollection<int> serviceIds, CancellationToken ct);
    Task SetTherapistServices(int tenantId, int therapistId, IReadOnlyCollection<int> serviceIds, CancellationToken ct);
    Task SetRoomStatus(int tenantId, int roomId, string status, CancellationToken ct);
    Task<TherapistSchedule> Schedule(int tenantId, int therapistId, CancellationToken ct);
    Task SaveSchedule(int tenantId, int therapistId, ScheduleInput schedule, CancellationToken ct);
    Task<int> AddTimeOff(int tenantId, int therapistId, TimeOffInput timeOff, CancellationToken ct);
    Task<bool> RemoveTimeOff(int tenantId, int therapistId, int timeOffId, CancellationToken ct);
}
