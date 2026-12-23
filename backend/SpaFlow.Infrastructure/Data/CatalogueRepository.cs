using Dapper;
using SpaFlow.Application.Abstractions;
using SpaFlow.Domain;

namespace SpaFlow.Infrastructure.Data;

public sealed class CatalogueRepository(ISqlConnectionFactory connections) : ICatalogueRepository
{
    // Table names come from this switch only, never from input.
    private static string Table(LookupKind kind) => kind == LookupKind.RoomType ? "RoomTypes" : "ServiceCategories";

    public async Task<IReadOnlyList<Lookup>> Lookups(int tenantId, LookupKind kind, CancellationToken ct)
    {
        await using var connection = connections.Create();
        return (await connection.QueryAsync<Lookup>(Sql.Command(
            $"SELECT Id, Name FROM dbo.{Table(kind)} WHERE TenantId = @tenantId ORDER BY Name", new { tenantId }, ct))).AsList();
    }

    public Task<int> AddLookup(int tenantId, LookupKind kind, string name, CancellationToken ct) => SqlErrors.Translate(async () =>
    {
        await using var connection = connections.Create();
        return await connection.ExecuteScalarAsync<int>(Sql.Command(
            $"INSERT dbo.{Table(kind)} (TenantId, Name) OUTPUT INSERTED.Id VALUES (@tenantId, @name)",
            new { tenantId, name }, ct));
    });

    public Task SetServiceTherapists(int tenantId, int serviceId, IReadOnlyCollection<int> therapistIds, CancellationToken ct) =>
        ReplaceLinks("TherapistServices", "ServiceId", "TherapistId", "Therapists", tenantId, serviceId, therapistIds, ct);

    public Task SetRoomServices(int tenantId, int roomId, IReadOnlyCollection<int> serviceIds, CancellationToken ct) =>
        ReplaceLinks("RoomServices", "RoomId", "ServiceId", "Services", tenantId, roomId, serviceIds, ct);

    public Task SetTherapistServices(int tenantId, int therapistId, IReadOnlyCollection<int> serviceIds, CancellationToken ct) =>
        ReplaceLinks("TherapistServices", "TherapistId", "ServiceId", "Services", tenantId, therapistId, serviceIds, ct);

    /// <summary>Replaces one item's links. All names are constants from the three methods above.</summary>
    private Task ReplaceLinks(
        string link, string ownerColumn, string otherColumn, string otherTable,
        int tenantId, int ownerId, IReadOnlyCollection<int> ids, CancellationToken ct) => SqlErrors.Translate(async () =>
    {
        var distinct = ids.Distinct().ToArray();
        // The column names the kind of thing being changed: ServiceId locks a service, and so on.
        var kind = ownerColumn[..^2].ToLowerInvariant();
        // Dapper turns an empty list into a query that returns nothing.
        await using var connection = connections.Create();
        return await connection.ExecuteAsync(Sql.Command(
            $"""
            SET XACT_ABORT ON;
            BEGIN TRANSACTION;
            EXEC dbo.usp_LockResource @tenantId, '{kind}', @ownerId;
            IF (SELECT COUNT(*) FROM dbo.{otherTable} WITH (UPDLOCK)
                WHERE TenantId = @tenantId AND DeletedAtUtc IS NULL AND Id IN @ids) <> @count
                THROW 50001, 'Unknown item.', 1;
            DELETE dbo.{link} WHERE TenantId = @tenantId AND {ownerColumn} = @ownerId;
            INSERT dbo.{link} (TenantId, {ownerColumn}, {otherColumn})
            SELECT @tenantId, @ownerId, Id FROM dbo.{otherTable} WHERE TenantId = @tenantId AND Id IN @ids;
            IF EXISTS (SELECT 1 FROM dbo.Appointments a
                       WHERE a.TenantId = @tenantId AND a.{ownerColumn} = @ownerId AND {SqlErrors.Upcoming}
                         AND NOT EXISTS (SELECT 1 FROM dbo.{link} l WHERE l.TenantId = a.TenantId
                                         AND l.{ownerColumn} = a.{ownerColumn} AND l.{otherColumn} = a.{otherColumn}))
                THROW 51020, 'Has bookings.', 1;
            COMMIT;
            """, new { tenantId, ownerId, ids = distinct, count = distinct.Length }, ct));
    });

    public Task SetRoomStatus(int tenantId, int roomId, string status, CancellationToken ct) => SqlErrors.Translate(async () =>
    {
        await using var connection = connections.Create();
        return await connection.ExecuteAsync(Sql.Command(
            $"""
            SET XACT_ABORT ON;
            BEGIN TRANSACTION;
            EXEC dbo.usp_LockResource @tenantId, 'room', @roomId;
            IF @status <> 'Active' AND EXISTS (SELECT 1 FROM dbo.Appointments
                       WHERE TenantId = @tenantId AND RoomId = @roomId AND {SqlErrors.Upcoming})
                THROW 51020, 'Has bookings.', 1;
            UPDATE dbo.Rooms SET OperationalStatus = @status, UpdatedAtUtc = SYSUTCDATETIME()
            WHERE TenantId = @tenantId AND Id = @roomId;
            COMMIT;
            """, new { tenantId, roomId, status }, ct));
    });

    public async Task<TherapistSchedule> Schedule(int tenantId, int therapistId, CancellationToken ct)
    {
        await using var connection = connections.Create();
        await using var results = await connection.QueryMultipleAsync(Sql.Command(
            """
            SELECT CAST(DayOfWeek AS INT) AS DayOfWeek, StartTime, EndTime FROM dbo.TherapistSchedules
            WHERE TenantId = @tenantId AND TherapistId = @therapistId ORDER BY DayOfWeek, StartTime;
            SELECT CAST(DayOfWeek AS INT) AS DayOfWeek, StartTime, EndTime FROM dbo.TherapistBreaks
            WHERE TenantId = @tenantId AND TherapistId = @therapistId ORDER BY DayOfWeek, StartTime;
            SELECT Id, StartDate, EndDate, Reason FROM dbo.TherapistTimeOff
            WHERE TenantId = @tenantId AND TherapistId = @therapistId ORDER BY StartDate;
            """, new { tenantId, therapistId }, ct));

        var shifts = (await results.ReadAsync<PeriodRow>()).Select(p => p.ToPeriod()).ToList();
        var breaks = (await results.ReadAsync<PeriodRow>()).Select(p => p.ToPeriod()).ToList();
        var timeOff = (await results.ReadAsync<TimeOffRow>())
            .Select(t => new TimeOff(t.Id, DateOnly.FromDateTime(t.StartDate), DateOnly.FromDateTime(t.EndDate), t.Reason))
            .ToList();
        return new TherapistSchedule(shifts, breaks, timeOff);
    }

    public async Task SaveSchedule(int tenantId, int therapistId, ScheduleInput schedule, CancellationToken ct)
    {
        await using var connection = connections.Create();
        await connection.OpenAsync(ct);
        await using var transaction = await connection.BeginTransactionAsync(ct);

        await connection.ExecuteAsync(new CommandDefinition(
            "EXEC dbo.usp_LockResource @tenantId, 'therapist', @therapistId;",
            new { tenantId, therapistId }, transaction, cancellationToken: ct));

        await connection.ExecuteAsync(new CommandDefinition(
            """
            DELETE dbo.TherapistSchedules WHERE TenantId = @tenantId AND TherapistId = @therapistId;
            DELETE dbo.TherapistBreaks WHERE TenantId = @tenantId AND TherapistId = @therapistId;
            """, new { tenantId, therapistId }, transaction, cancellationToken: ct));

        foreach (var (table, periods) in new[] { ("TherapistSchedules", schedule.Shifts), ("TherapistBreaks", schedule.Breaks) })
        {
            await connection.ExecuteAsync(new CommandDefinition(
                $"INSERT dbo.{table} (TenantId, TherapistId, DayOfWeek, StartTime, EndTime) VALUES (@tenantId, @therapistId, @DayOfWeek, @Start, @End)",
                periods.Select(p => new { tenantId, therapistId, p.DayOfWeek, Start = p.Start.ToTimeSpan(), End = p.End.ToTimeSpan() }),
                transaction, cancellationToken: ct));
        }

        // Every booking still to come has to fit the new hours, or nothing is saved.
        var zoneId = await connection.ExecuteScalarAsync<string>(new CommandDefinition(
            "SELECT TimeZoneId FROM dbo.Tenants WHERE Id = @tenantId", new { tenantId }, transaction, cancellationToken: ct));
        var zone = TimeZoneInfo.FindSystemTimeZoneById(zoneId!);
        var booked = await connection.QueryAsync<(DateTime StartUtc, DateTime EndUtc)>(new CommandDefinition(
            """
            SELECT StartUtc, EndUtc FROM dbo.Appointments
            WHERE TenantId = @tenantId AND TherapistId = @therapistId AND StartUtc > SYSUTCDATETIME()
              AND Status IN ('Pending', 'Confirmed')
            """, new { tenantId, therapistId }, transaction, cancellationToken: ct));

        foreach (var (start, end) in booked)
        {
            var window = LocalWindow.From(zone, start, (int)(end - start).TotalMinutes);
            if (window is null || !WorkingHours.Covers(schedule.Shifts, schedule.Breaks, window))
                throw SqlErrors.Stranded();
        }

        await transaction.CommitAsync(ct);
    }

    public Task<int> AddTimeOff(int tenantId, int therapistId, TimeOffInput timeOff, CancellationToken ct) =>
        SqlErrors.Translate(async () =>
        {
            await using var connection = connections.Create();
            return await connection.ExecuteScalarAsync<int>(new CommandDefinition(
                "dbo.usp_AddTimeOff",
                new
                {
                    TenantId = tenantId, TherapistId = therapistId,
                    StartDate = timeOff.StartDate.ToDateTime(TimeOnly.MinValue),
                    EndDate = timeOff.EndDate.ToDateTime(TimeOnly.MinValue), Reason = Text.Optional(timeOff.Reason),
                },
                commandType: System.Data.CommandType.StoredProcedure, commandTimeout: 15, cancellationToken: ct));
        });

    public async Task<bool> RemoveTimeOff(int tenantId, int therapistId, int timeOffId, CancellationToken ct)
    {
        await using var connection = connections.Create();
        return await connection.ExecuteAsync(Sql.Command(
            "DELETE dbo.TherapistTimeOff WHERE TenantId = @tenantId AND TherapistId = @therapistId AND Id = @timeOffId",
            new { tenantId, therapistId, timeOffId }, ct)) == 1;
    }

    private sealed record PeriodRow(int DayOfWeek, TimeSpan StartTime, TimeSpan EndTime)
    {
        public WorkPeriod ToPeriod() => new(DayOfWeek, TimeOnly.FromTimeSpan(StartTime), TimeOnly.FromTimeSpan(EndTime));
    }

    private sealed record TimeOffRow(int Id, DateTime StartDate, DateTime EndDate, string? Reason);
}
