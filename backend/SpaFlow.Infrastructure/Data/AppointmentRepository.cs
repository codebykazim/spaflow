using System.Data;
using Dapper;
using Microsoft.Data.SqlClient;
using SpaFlow.Application.Abstractions;
using SpaFlow.Domain;

namespace SpaFlow.Infrastructure.Data;

public sealed class AppointmentRepository(ISqlConnectionFactory connections) : IAppointmentRepository
{
    private const string Select = """
        SELECT a.Id, a.GuestId, CONCAT(g.FirstName, N' ', g.LastName) AS GuestName, g.Preferences AS GuestPreferences,
               a.ServiceId, s.Name AS ServiceName, a.TherapistId, CONCAT(t.FirstName, N' ', t.LastName) AS TherapistName,
               a.RoomId, r.Name AS RoomName, a.BusinessDate AS Date, a.StartUtc, a.EndUtc, a.Status, a.Price, a.Notes,
               a.CancelReason, a.RowVer AS RowVersion,
               CAST(CASE WHEN EXISTS (SELECT 1 FROM dbo.TransactionItems i
                         JOIN dbo.Transactions x ON x.TenantId = i.TenantId AND x.Id = i.TransactionId AND x.Status = 'Paid'
                         WHERE i.TenantId = a.TenantId AND i.AppointmentId = a.Id) THEN 1 ELSE 0 END AS BIT) AS IsPaid
        FROM dbo.Appointments a
        JOIN dbo.Guests g ON g.TenantId = a.TenantId AND g.Id = a.GuestId
        JOIN dbo.Services s ON s.TenantId = a.TenantId AND s.Id = a.ServiceId
        JOIN dbo.Therapists t ON t.TenantId = a.TenantId AND t.Id = a.TherapistId
        JOIN dbo.Rooms r ON r.TenantId = a.TenantId AND r.Id = a.RoomId
        """;

    public async Task<Page<AppointmentRecord>> List(int tenantId, AppointmentQuery q, CancellationToken ct)
    {
        const string filter = """
             WHERE a.TenantId = @tenantId
               AND (@from IS NULL OR a.BusinessDate >= @from) AND (@to IS NULL OR a.BusinessDate <= @to)
               AND (@TherapistId IS NULL OR a.TherapistId = @TherapistId) AND (@GuestId IS NULL OR a.GuestId = @GuestId)
               AND (@Status IS NULL OR a.Status = @Status)
            """;
        var number = Math.Max(q.Page, 1);
        var size = Math.Clamp(q.PageSize, 1, 200);

        await using var connection = connections.Create();
        await using var results = await connection.QueryMultipleAsync(Sql.Command(
            $"""
            SELECT COUNT(*) FROM dbo.Appointments a{filter} OPTION (RECOMPILE);
            {Select}{filter} ORDER BY a.StartUtc, a.Id OFFSET @skip ROWS FETCH NEXT @size ROWS ONLY OPTION (RECOMPILE);
            """,
            new
            {
                tenantId, from = q.From?.ToDateTime(TimeOnly.MinValue), to = q.To?.ToDateTime(TimeOnly.MinValue),
                q.TherapistId, q.GuestId, q.Status, skip = (long)(number - 1) * size, size,
            }, ct));

        var total = await results.ReadSingleAsync<int>();
        var items = (await results.ReadAsync<AppointmentRecord>()).AsList();
        return new Page<AppointmentRecord>(items, number, size, total);
    }

    public Task<AppointmentRecord?> Find(int tenantId, int id, CancellationToken ct) => Single<AppointmentRecord?>(
        Select + " WHERE a.TenantId = @tenantId AND a.Id = @id", new { tenantId, id }, ct);

    public Task<ServiceTerms?> Terms(int tenantId, int serviceId, CancellationToken ct) => Single<ServiceTerms?>(
        "SELECT DurationMinutes, Price FROM dbo.Services WHERE TenantId = @tenantId AND Id = @serviceId AND IsActive = 1 AND DeletedAtUtc IS NULL",
        new { tenantId, serviceId }, ct);

    public Task<int?> TherapistForUser(int tenantId, int userId, CancellationToken ct) => Single<int?>(
        "SELECT Id FROM dbo.Therapists WHERE TenantId = @tenantId AND UserId = @userId AND DeletedAtUtc IS NULL",
        new { tenantId, userId }, ct);

    public async Task<int> Save(int tenantId, Booking b, CancellationToken ct)
    {
        var p = new DynamicParameters(new
        {
            TenantId = tenantId, b.Id, b.UserId, b.GuestId, b.ServiceId, b.TherapistId, b.RoomId,
            Date = b.Window.Date.ToDateTime(TimeOnly.MinValue), b.Window.DayOfWeek,
            StartTime = b.Window.Start.ToTimeSpan(), EndTime = b.Window.End.ToTimeSpan(),
            b.StartUtc, b.EndUtc, b.Price, b.Notes,
        });
        p.Add("RowVer", b.RowVersion, DbType.Binary, size: 8);

        await using var connection = connections.Create();
        try
        {
            return await connection.ExecuteScalarAsync<int>(new CommandDefinition(
                "dbo.usp_SaveAppointment", p, commandType: CommandType.StoredProcedure, commandTimeout: 15, cancellationToken: ct));
        }
        catch (SqlException ex) when (ex.Number is >= 51000 and < 51100)
        {
            throw Refusal(ex.Number);
        }
    }

    private static AppException Refusal(int number)
    {
        static AppException Rule(string code, string message) => new(ErrorKind.Rule, code, message);
        static AppException Conflict(string code, string message) => new(ErrorKind.Conflict, code, message);

        return number switch
        {
            51000 => Conflict("appointment.busy", "The schedule is busy. Try again."),
            51001 => SqlErrors.Reference(),
            51002 => Rule("appointment.service_unavailable", "That service is not available."),
            51003 => Rule("appointment.therapist_unavailable", "That therapist is not available."),
            51004 => Rule("appointment.not_qualified", "That therapist does not offer this service."),
            51005 => Rule("appointment.room_unsuitable", "That room cannot be used for this service."),
            51006 => Rule("appointment.therapist_off", "That therapist is away on that day."),
            51007 => Rule("appointment.outside_hours", "That is outside the therapist's working hours."),
            51008 => Rule("appointment.on_break", "That overlaps the therapist's break."),
            51009 => Conflict("appointment.therapist_conflict", "That therapist is already booked then."),
            51010 => Conflict("appointment.room_conflict", "That room is already booked then."),
            _ => Conflict("appointment.changed", "Someone else changed this appointment. Reload and try again."),
        };
    }

    public Task<bool> GuestHasOverlap(int tenantId, int appointmentId, CancellationToken ct) => Single<bool>(
        """
        SELECT CAST(CASE WHEN EXISTS (
            SELECT 1 FROM dbo.Appointments a
            JOIN dbo.Appointments o ON o.TenantId = a.TenantId AND o.GuestId = a.GuestId AND o.Id <> a.Id
            WHERE a.TenantId = @tenantId AND a.Id = @appointmentId AND o.Status NOT IN ('Cancelled', 'NoShow')
              AND o.StartUtc < a.EndUtc AND o.EndUtc > a.StartUtc) THEN 1 ELSE 0 END AS BIT)
        """, new { tenantId, appointmentId }, ct);

    public async Task<bool> SetStatus(
        int tenantId, int id, string status, byte[] rowVersion, string? reason, DateTime nowUtc, CancellationToken ct)
    {
        await using var connection = connections.Create();
        var command = Sql.Command(
            """
            SET XACT_ABORT ON;
            BEGIN TRANSACTION;
            -- Payment takes the guest lock too, so an appointment cannot be paid while it is being called off.
            IF @status IN ('Cancelled', 'NoShow')
            BEGIN
                DECLARE @guest INT = (SELECT GuestId FROM dbo.Appointments WHERE TenantId = @tenantId AND Id = @id);
                EXEC dbo.usp_LockResource @tenantId, 'guest', @guest;
                IF EXISTS (SELECT 1 FROM dbo.TransactionItems i
                           JOIN dbo.Transactions x ON x.TenantId = i.TenantId AND x.Id = i.TransactionId AND x.Status = 'Paid'
                           WHERE i.TenantId = @tenantId AND i.AppointmentId = @id)
                    THROW 53001, 'Paid.', 1;
            END
            UPDATE dbo.Appointments
            SET Status = @status, UpdatedAtUtc = @nowUtc,
                CancelReason = CASE WHEN @status = 'Cancelled' THEN @reason ELSE CancelReason END,
                CancelledAtUtc = CASE WHEN @status = 'Cancelled' THEN @nowUtc ELSE CancelledAtUtc END,
                CheckedInAtUtc = CASE WHEN @status = 'CheckedIn' THEN @nowUtc ELSE CheckedInAtUtc END,
                CompletedAtUtc = CASE WHEN @status = 'Completed' THEN @nowUtc ELSE CompletedAtUtc END
            WHERE TenantId = @tenantId AND Id = @id AND RowVer = @rowVersion;
            DECLARE @changed INT = @@ROWCOUNT;
            COMMIT;
            SELECT @changed;
            """, new { tenantId, id, status, rowVersion, reason, nowUtc }, ct);
        try
        {
            return await connection.ExecuteScalarAsync<int>(command) == 1;
        }
        catch (SqlException ex) when (ex.Number == 53001)
        {
            throw new AppException(ErrorKind.Rule, "appointment.paid", "This appointment has been paid. Refund the sale first.");
        }
        catch (SqlException ex) when (ex.Number == 51000)
        {
            throw new AppException(ErrorKind.Conflict, "appointment.busy", "The schedule is busy. Try again.");
        }
    }

    public async Task<bool> SetNotes(int tenantId, int id, string? notes, byte[] rowVersion, CancellationToken ct)
    {
        await using var connection = connections.Create();
        return await connection.ExecuteAsync(Sql.Command(
            "UPDATE dbo.Appointments SET Notes = @notes, UpdatedAtUtc = SYSUTCDATETIME() WHERE TenantId = @tenantId AND Id = @id AND RowVer = @rowVersion",
            new { tenantId, id, notes, rowVersion }, ct)) == 1;
    }

    public async Task<BookingData> AvailabilityData(
        int tenantId, int serviceId, DateOnly date, int? therapistId, int? ignoreAppointmentId, DateTime fromUtc,
        DateTime toUtc, CancellationToken ct)
    {
        const string therapists = """
            SELECT t.Id FROM dbo.Therapists t
            JOIN dbo.TherapistServices ts ON ts.TenantId = t.TenantId AND ts.TherapistId = t.Id AND ts.ServiceId = @serviceId
            WHERE t.TenantId = @tenantId AND t.IsActive = 1 AND t.DeletedAtUtc IS NULL
              AND (@therapistId IS NULL OR t.Id = @therapistId)
              AND NOT EXISTS (SELECT 1 FROM dbo.TherapistTimeOff o
                              WHERE o.TenantId = t.TenantId AND o.TherapistId = t.Id AND @date BETWEEN o.StartDate AND o.EndDate)
            """;

        await using var connection = connections.Create();
        await using var results = await connection.QueryMultipleAsync(Sql.Command(
            $"""
            {therapists};
            SELECT TherapistId, StartTime, EndTime FROM dbo.TherapistSchedules
            WHERE TenantId = @tenantId AND DayOfWeek = @day AND TherapistId IN ({therapists});
            SELECT TherapistId, StartTime, EndTime FROM dbo.TherapistBreaks
            WHERE TenantId = @tenantId AND DayOfWeek = @day AND TherapistId IN ({therapists});
            SELECT r.Id FROM dbo.Rooms r
            JOIN dbo.Services s ON s.TenantId = r.TenantId AND s.Id = @serviceId AND s.RequiredRoomTypeId = r.RoomTypeId
            JOIN dbo.RoomServices rs ON rs.TenantId = r.TenantId AND rs.RoomId = r.Id AND rs.ServiceId = s.Id
            WHERE r.TenantId = @tenantId AND r.OperationalStatus = 'Active' AND r.DeletedAtUtc IS NULL;
            SELECT TherapistId, RoomId, StartUtc, EndUtc FROM dbo.Appointments
            WHERE TenantId = @tenantId AND Status NOT IN ('Cancelled', 'NoShow') AND StartUtc < @toUtc AND EndUtc > @fromUtc
              AND (@ignoreAppointmentId IS NULL OR Id <> @ignoreAppointmentId);
            """,
            new
            {
                tenantId, serviceId, therapistId, ignoreAppointmentId, fromUtc, toUtc,
                date = date.ToDateTime(TimeOnly.MinValue), day = (int)date.DayOfWeek,
            }, ct));

        var therapistIds = (await results.ReadAsync<int>()).AsList();
        var shifts = (await results.ReadAsync<Period>()).ToLookup(p => p.TherapistId, p => p.Times());
        var breaks = (await results.ReadAsync<Period>()).ToLookup(p => p.TherapistId, p => p.Times());
        var roomIds = (await results.ReadAsync<int>()).AsList();
        var busy = (await results.ReadAsync<Busy>()).AsList();

        return new BookingData(
            therapistIds.Select(id => new TherapistDay(
                id, shifts[id].ToList(), breaks[id].ToList(),
                busy.Where(b => b.TherapistId == id).Select(b => b.Interval()).ToList())).ToList(),
            roomIds.Select(id => new RoomDay(id, busy.Where(b => b.RoomId == id).Select(b => b.Interval()).ToList())).ToList());
    }

    private async Task<T> Single<T>(string sql, object args, CancellationToken ct)
    {
        await using var connection = connections.Create();
        return (await connection.QuerySingleOrDefaultAsync<T>(Sql.Command(sql, args, ct)))!;
    }

    private sealed record Period(int TherapistId, TimeSpan StartTime, TimeSpan EndTime)
    {
        public (TimeOnly, TimeOnly) Times() => (TimeOnly.FromTimeSpan(StartTime), TimeOnly.FromTimeSpan(EndTime));
    }

    private sealed record Busy(int TherapistId, int RoomId, DateTime StartUtc, DateTime EndUtc)
    {
        public Interval Interval() => new(DateTime.SpecifyKind(StartUtc, DateTimeKind.Utc), DateTime.SpecifyKind(EndUtc, DateTimeKind.Utc));
    }
}
