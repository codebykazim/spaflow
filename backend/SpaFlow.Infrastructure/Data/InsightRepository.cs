using System.Data;
using Dapper;
using SpaFlow.Application.Abstractions;

namespace SpaFlow.Infrastructure.Data;

public sealed class InsightRepository(ISqlConnectionFactory connections) : IInsightRepository
{
    private static DateTime Date(DateOnly date) => date.ToDateTime(TimeOnly.MinValue);

    private static CommandDefinition Procedure(string name, object args, CancellationToken ct) =>
        new(name, args, commandType: CommandType.StoredProcedure, commandTimeout: 30, cancellationToken: ct);

    public async Task<DashboardFigures> Dashboard(int tenantId, int? therapistId, DateOnly today, DateTime nowUtc, CancellationToken ct)
    {
        await using var connection = connections.Create();
        return await connection.QuerySingleAsync<DashboardFigures>(Procedure("dbo.usp_GetDashboardStatistics", new
        {
            TenantId = tenantId, TherapistId = therapistId, Today = Date(today),
            MonthStart = new DateTime(today.Year, today.Month, 1), Now = nowUtc,
        }, ct));
    }

    public async Task<IReadOnlyList<PaymentTotal>> Payments(int tenantId, DateOnly from, DateOnly to, CancellationToken ct)
    {
        await using var connection = connections.Create();
        return (await connection.QueryAsync<PaymentTotal>(Procedure(
            "dbo.usp_GetRevenueReport", new { TenantId = tenantId, From = Date(from), To = Date(to) }, ct))).AsList();
    }

    public async Task<(AppointmentCounts, IReadOnlyList<ServiceCount>)> Appointments(
        int tenantId, DateOnly from, DateOnly to, CancellationToken ct)
    {
        await using var connection = connections.Create();
        await using var results = await connection.QueryMultipleAsync(Procedure(
            "dbo.usp_GetAppointmentReport", new { TenantId = tenantId, From = Date(from), To = Date(to) }, ct));
        var counts = await results.ReadSingleAsync<AppointmentCounts>();
        return (counts, (await results.ReadAsync<ServiceCount>()).AsList());
    }

    public async Task<IReadOnlyList<TherapistFigures>> Therapists(int tenantId, DateOnly from, DateOnly to, CancellationToken ct)
    {
        await using var connection = connections.Create();
        return (await connection.QueryAsync<TherapistFigures>(Procedure(
            "dbo.usp_GetTherapistPerformance", new { TenantId = tenantId, From = Date(from), To = Date(to) }, ct))).AsList();
    }

    public async Task<SearchResults> Search(int tenantId, string term, CancellationToken ct)
    {
        await using var connection = connections.Create();
        await using var results = await connection.QueryMultipleAsync(Sql.Command(
            """
            SELECT TOP (5) Id, CONCAT(FirstName, N' ', LastName, N' · ', Phone) AS Label FROM dbo.Guests
            WHERE TenantId = @tenantId AND DeletedAtUtc IS NULL
              AND (CONCAT(FirstName, N' ', LastName) LIKE @like OR Phone LIKE @like OR Email LIKE @like)
            ORDER BY LastName, FirstName, Id;
            SELECT TOP (5) Id, CONCAT(FirstName, N' ', LastName) AS Label FROM dbo.Therapists
            WHERE TenantId = @tenantId AND DeletedAtUtc IS NULL AND CONCAT(FirstName, N' ', LastName) LIKE @like
            ORDER BY LastName, FirstName, Id;
            SELECT TOP (5) Id, Name AS Label FROM dbo.Services
            WHERE TenantId = @tenantId AND DeletedAtUtc IS NULL AND Name LIKE @like ORDER BY Name, Id;
            SELECT TOP (5) Id, ReceiptNumber AS Label FROM dbo.Transactions
            WHERE TenantId = @tenantId AND ReceiptNumber LIKE @like ORDER BY Id DESC;
            """, new { tenantId, like = Sql.Contains(term) }, ct));

        async Task<IReadOnlyList<SearchHit>> Next() => (await results.ReadAsync<SearchHit>()).AsList();
        return new SearchResults(await Next(), await Next(), await Next(), await Next());
    }

    public async Task<(IReadOnlyList<Notification>, int)> Notifications(int tenantId, int userId, int? therapistId, CancellationToken ct)
    {
        const string from = """
             FROM dbo.AuditLogs l
             JOIN dbo.Appointments a ON a.TenantId = l.TenantId AND a.Id = l.EntityId
             JOIN dbo.Guests g ON g.TenantId = a.TenantId AND g.Id = a.GuestId
             WHERE l.TenantId = @tenantId AND l.EntityType = 'Appointment'
               AND l.Action IN ('appointment.booked', 'appointment.rescheduled', 'appointment.cancelled')
               AND (@therapistId IS NULL OR a.TherapistId = @therapistId)
            """;
        await using var connection = connections.Create();
        await using var results = await connection.QueryMultipleAsync(Sql.Command(
            $"""
            SELECT TOP (15) l.Id, REPLACE(l.Action, 'appointment.', '') AS Kind, CONCAT(g.FirstName, N' ', g.LastName) AS GuestName,
                   a.BusinessDate AS AppointmentDate, a.StartUtc, l.OccurredAtUtc {from} ORDER BY l.Id DESC;
            -- The badge stops at "99+", so there is no need to count further.
            SELECT COUNT(*) FROM (SELECT TOP (100) l.Id {from}
                AND l.Id > (SELECT LastSeenNotificationId FROM dbo.Users WHERE TenantId = @tenantId AND Id = @userId)) AS unseen;
            """, new { tenantId, userId, therapistId }, ct));

        var items = (await results.ReadAsync<Notification>()).AsList();
        return (items, await results.ReadSingleAsync<int>());
    }

    public async Task MarkRead(int tenantId, int userId, long upToId, CancellationToken ct)
    {
        await using var connection = connections.Create();
        await connection.ExecuteAsync(Sql.Command(
            "UPDATE dbo.Users SET LastSeenNotificationId = @upToId WHERE TenantId = @tenantId AND Id = @userId AND LastSeenNotificationId < @upToId",
            new { tenantId, userId, upToId }, ct));
    }
}
