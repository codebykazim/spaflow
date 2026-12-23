using System.Data;
using Dapper;
using Microsoft.Data.SqlClient;
using SpaFlow.Application.Abstractions;
using SpaFlow.Domain;

namespace SpaFlow.Infrastructure.Data;

public sealed class MoneyRepository(ISqlConnectionFactory connections) : IMoneyRepository
{
    private static DateTime Date(DateOnly date) => date.ToDateTime(TimeOnly.MinValue);

    public Task<IReadOnlyList<MembershipPlan>> Plans(int tenantId, CancellationToken ct) => Many<MembershipPlan>(
        "SELECT Id, Name, Price, DurationDays, ServiceDiscountRate, BenefitsText, IsActive FROM dbo.MembershipPlans WHERE TenantId = @tenantId ORDER BY Name, Id",
        new { tenantId }, ct);

    public Task<int?> SavePlan(int tenantId, int? id, MembershipPlanInput i, CancellationToken ct) => Scalar<int?>(
        id is null
            ? """
              INSERT dbo.MembershipPlans (TenantId, Name, Price, DurationDays, ServiceDiscountRate, BenefitsText, IsActive)
              OUTPUT INSERTED.Id VALUES (@tenantId, @Name, @Price, @DurationDays, @ServiceDiscountRate, @BenefitsText, @IsActive)
              """
            : """
              UPDATE dbo.MembershipPlans SET Name = @Name, Price = @Price, DurationDays = @DurationDays,
                  ServiceDiscountRate = @ServiceDiscountRate, BenefitsText = @BenefitsText, IsActive = @IsActive
              OUTPUT INSERTED.Id WHERE TenantId = @tenantId AND Id = @id
              """,
        new
        {
            tenantId, id, Name = i.Name.Trim(), i.Price, i.DurationDays, i.ServiceDiscountRate,
            BenefitsText = i.BenefitsText?.Trim() ?? "", i.IsActive,
        }, ct);

    public Task<IReadOnlyList<Package>> Packages(int tenantId, CancellationToken ct) => Many<Package>(
        "SELECT Id, Name, ServiceId, SessionCount, Price, ValidityDays, IsActive FROM dbo.Packages WHERE TenantId = @tenantId ORDER BY Name, Id",
        new { tenantId }, ct);

    public Task<int?> SavePackage(int tenantId, int? id, PackageInput i, CancellationToken ct) => SqlErrors.Translate(() => Scalar<int?>(
        """
        IF NOT EXISTS (SELECT 1 FROM dbo.Services WHERE TenantId = @tenantId AND Id = @ServiceId AND DeletedAtUtc IS NULL)
           AND (@id IS NULL OR EXISTS (SELECT 1 FROM dbo.Packages WHERE TenantId = @tenantId AND Id = @id))
            THROW 50001, 'Unknown service.', 1;

        """ + (id is null
            ? """
              INSERT dbo.Packages (TenantId, Name, ServiceId, SessionCount, Price, ValidityDays, IsActive)
              OUTPUT INSERTED.Id VALUES (@tenantId, @Name, @ServiceId, @SessionCount, @Price, @ValidityDays, @IsActive)
              """
            : """
              UPDATE dbo.Packages SET Name = @Name, ServiceId = @ServiceId, SessionCount = @SessionCount, Price = @Price,
                  ValidityDays = @ValidityDays, IsActive = @IsActive
              OUTPUT INSERTED.Id WHERE TenantId = @tenantId AND Id = @id
              """),
        new { tenantId, id, Name = i.Name.Trim(), i.ServiceId, i.SessionCount, i.Price, i.ValidityDays, i.IsActive }, ct));

    public Task<IReadOnlyList<GuestMembershipView>> GuestMemberships(int tenantId, int guestId, DateOnly today, CancellationToken ct) =>
        Map<MembershipRow, GuestMembershipView>(r => new(r.Id, r.PlanName, DateOnly.FromDateTime(r.StartDate), DateOnly.FromDateTime(r.EndDate), r.DiscountRate, r.Status),
            """
            SELECT m.Id, p.Name AS PlanName, m.StartDate, m.EndDate, m.DiscountRate,
                   CASE WHEN m.Status = 'Cancelled' THEN 'Cancelled' WHEN m.EndDate < @today THEN 'Expired'
                        WHEN m.StartDate > @today THEN 'Upcoming' ELSE 'Active' END AS Status
            FROM dbo.GuestMemberships m JOIN dbo.MembershipPlans p ON p.TenantId = m.TenantId AND p.Id = m.PlanId
            WHERE m.TenantId = @tenantId AND m.GuestId = @guestId ORDER BY m.StartDate DESC, m.Id DESC
            """, new { tenantId, guestId, today = Date(today) }, ct);

    public Task<IReadOnlyList<GuestPackageView>> GuestPackages(int tenantId, int guestId, DateOnly today, CancellationToken ct) =>
        Map<PackageRow, GuestPackageView>(r => new(r.Id, r.PackageName, r.ServiceId, r.SessionsTotal, r.SessionsLeft, DateOnly.FromDateTime(r.ExpiresOn)),
            """
            SELECT pp.Id, p.Name AS PackageName, p.ServiceId, pp.SessionsTotal, pp.SessionsTotal - pp.SessionsUsed AS SessionsLeft,
                   pp.ExpiresOn
            FROM dbo.PackagePurchases pp JOIN dbo.Packages p ON p.TenantId = pp.TenantId AND p.Id = pp.PackageId
            WHERE pp.TenantId = @tenantId AND pp.GuestId = @guestId AND pp.VoidedAtUtc IS NULL AND pp.ExpiresOn >= @today
            ORDER BY pp.ExpiresOn, pp.Id
            """, new { tenantId, guestId, today = Date(today) }, ct);

    public Task<bool> GuestExists(int tenantId, int guestId, CancellationToken ct) => Scalar<bool>(
        "SELECT CAST(COUNT(*) AS BIT) FROM dbo.Guests WHERE TenantId = @tenantId AND Id = @guestId AND DeletedAtUtc IS NULL",
        new { tenantId, guestId }, ct);

    public async Task<ActiveMembership?> CurrentMembership(int tenantId, int guestId, DateOnly today, CancellationToken ct) =>
        (await Many<ActiveMembership>(
            """
            SELECT TOP (1) Id, DiscountRate FROM dbo.GuestMemberships
            WHERE TenantId = @tenantId AND GuestId = @guestId AND Status = 'Active' AND @today BETWEEN StartDate AND EndDate
            ORDER BY DiscountRate DESC, Id
            """, new { tenantId, guestId, today = Date(today) }, ct)).FirstOrDefault();

    public async Task<BillableAppointment?> Appointment(int tenantId, int appointmentId, CancellationToken ct) =>
        (await Many<BillableAppointment>(
            """
            SELECT a.GuestId, a.ServiceId, s.Name AS ServiceName, a.Price, a.Status
            FROM dbo.Appointments a JOIN dbo.Services s ON s.TenantId = a.TenantId AND s.Id = a.ServiceId
            WHERE a.TenantId = @tenantId AND a.Id = @appointmentId
            """, new { tenantId, appointmentId }, ct)).FirstOrDefault();

    public Task<string> ServiceName(int tenantId, int serviceId, CancellationToken ct) => Scalar<string>(
        "SELECT Name FROM dbo.Services WHERE TenantId = @tenantId AND Id = @serviceId", new { tenantId, serviceId }, ct);

    public async Task<int> CreateSale(int tenantId, NewSale s, CancellationToken ct)
    {
        await using var connection = connections.Create();
        await connection.OpenAsync(ct);
        await using var transaction = await connection.BeginTransactionAsync(ct);

        // The row lock on the counter serializes numbering until commit, so numbers are unique and have no gaps.
        var id = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            """
            DECLARE @number INT;
            UPDATE dbo.TenantSequences WITH (UPDLOCK, SERIALIZABLE)
            SET @number = NextValue, NextValue = NextValue + 1 WHERE TenantId = @tenantId AND Name = 'receipt';
            IF @@ROWCOUNT = 0
            BEGIN
                SET @number = 1;
                INSERT dbo.TenantSequences (TenantId, Name, NextValue) VALUES (@tenantId, 'receipt', 2);
            END
            INSERT dbo.Transactions (TenantId, GuestId, ReceiptNumber, Subtotal, DiscountTotal, TaxRate, TaxTotal, Total, BusinessDate, CreatedByUserId)
            VALUES (@tenantId, @GuestId, CONCAT('R-', FORMAT(@number, '000000')), @Subtotal, @DiscountTotal, @TaxRate, @TaxTotal, @Total, @date, @UserId);
            SELECT CAST(SCOPE_IDENTITY() AS INT);
            """,
            new { tenantId, s.GuestId, s.Subtotal, s.DiscountTotal, s.TaxRate, s.TaxTotal, s.Total, date = Date(s.BusinessDate), s.UserId },
            transaction, cancellationToken: ct));

        await connection.ExecuteAsync(new CommandDefinition(
            """
            INSERT dbo.TransactionItems (TenantId, TransactionId, ItemType, ServiceId, PackageId, PlanId, AppointmentId,
                PackagePurchaseId, MembershipId, Description, Quantity, UnitPrice, DiscountAmount, TaxAmount, LineTotal)
            VALUES (@tenantId, @id, @ItemType, @ServiceId, @PackageId, @PlanId, @AppointmentId,
                @PackagePurchaseId, @MembershipId, @Description, @Quantity, @UnitPrice, @DiscountAmount, @TaxAmount, @LineTotal)
            """,
            s.Items.Select(i => new
            {
                tenantId, id, i.ItemType, i.ServiceId, i.PackageId, i.PlanId, i.AppointmentId, i.PackagePurchaseId,
                i.MembershipId, i.Description, i.Quantity, i.UnitPrice, i.DiscountAmount, i.TaxAmount, i.LineTotal,
            }),
            transaction, cancellationToken: ct));

        await transaction.CommitAsync(ct);
        return id;
    }

    public async Task<Page<SaleSummary>> Sales(int tenantId, PageRequest page, CancellationToken ct)
    {
        const string from = """
             FROM dbo.Transactions t LEFT JOIN dbo.Guests g ON g.TenantId = t.TenantId AND g.Id = t.GuestId
             WHERE t.TenantId = @tenantId
               AND (@search IS NULL OR t.ReceiptNumber LIKE @search OR CONCAT(g.FirstName, N' ', g.LastName) LIKE @search)
            """;
        var number = Math.Max(page.Page, 1);
        var size = Math.Clamp(page.PageSize, 1, 100);

        await using var connection = connections.Create();
        await using var results = await connection.QueryMultipleAsync(Sql.Command(
            $"""
            SELECT COUNT(*){from};
            SELECT t.Id, t.ReceiptNumber, NULLIF(CONCAT(g.FirstName, N' ', g.LastName), N' ') AS GuestName, t.Status, t.Total, t.BusinessDate
            {from} ORDER BY t.Id DESC OFFSET @skip ROWS FETCH NEXT @size ROWS ONLY;
            """, new { tenantId, search = Sql.Contains(page.Search), skip = (long)(number - 1) * size, size }, ct));

        var total = await results.ReadSingleAsync<int>();
        var items = (await results.ReadAsync<SaleRow>())
            .Select(r => new SaleSummary(r.Id, r.ReceiptNumber, r.GuestName, r.Status, r.Total, DateOnly.FromDateTime(r.BusinessDate)))
            .ToList();
        return new Page<SaleSummary>(items, number, size, total);
    }

    public async Task<SaleDetail?> FindSale(int tenantId, int id, CancellationToken ct)
    {
        await using var connection = connections.Create();
        await using var results = await connection.QueryMultipleAsync(Sql.Command(
            """
            SELECT t.Id, t.ReceiptNumber, t.GuestId, NULLIF(CONCAT(g.FirstName, N' ', g.LastName), N' ') AS GuestName, t.Status,
                   t.Subtotal, t.DiscountTotal, t.TaxRate, t.TaxTotal, t.Total, t.BusinessDate,
                   (SELECT TOP (1) Method FROM dbo.Payments p WHERE p.TenantId = t.TenantId AND p.TransactionId = t.Id ORDER BY p.Id) AS Method
            FROM dbo.Transactions t LEFT JOIN dbo.Guests g ON g.TenantId = t.TenantId AND g.Id = t.GuestId
            WHERE t.TenantId = @tenantId AND t.Id = @id;
            SELECT Description, Quantity, UnitPrice, DiscountAmount, TaxAmount, LineTotal
            FROM dbo.TransactionItems WHERE TenantId = @tenantId AND TransactionId = @id ORDER BY Id;
            """, new { tenantId, id }, ct));

        var r = await results.ReadSingleOrDefaultAsync<DetailRow>();
        if (r is null) return null;
        var items = (await results.ReadAsync<SaleLine>()).AsList();
        return new SaleDetail(r.Id, r.ReceiptNumber, r.GuestId, r.GuestName, r.Status, r.Subtotal, r.DiscountTotal, r.TaxRate,
            r.TaxTotal, r.Total, DateOnly.FromDateTime(r.BusinessDate), r.Method, items);
    }

    public Task Pay(int tenantId, int id, string key, string method, decimal amount, int userId, DateOnly today, DateTime nowUtc, CancellationToken ct) =>
        Procedure("dbo.usp_CompleteTransaction",
            new { TenantId = tenantId, Id = id, Key = key, Method = method, Amount = amount, UserId = userId, Today = Date(today), Now = nowUtc }, ct);

    public Task Refund(int tenantId, int id, int userId, DateOnly today, DateTime nowUtc, CancellationToken ct) =>
        Procedure("dbo.usp_RefundTransaction", new { TenantId = tenantId, Id = id, UserId = userId, Today = Date(today), Now = nowUtc }, ct);

    public async Task<bool> Cancel(int tenantId, int id, CancellationToken ct)
    {
        await using var connection = connections.Create();
        return await connection.ExecuteAsync(Sql.Command(
            "UPDATE dbo.Transactions SET Status = 'Cancelled' WHERE TenantId = @tenantId AND Id = @id AND Status = 'Pending'",
            new { tenantId, id }, ct)) == 1;
    }

    private async Task Procedure(string name, object args, CancellationToken ct)
    {
        await using var connection = connections.Create();
        try
        {
            await connection.ExecuteAsync(new CommandDefinition(
                name, args, commandType: CommandType.StoredProcedure, commandTimeout: 15, cancellationToken: ct));
        }
        catch (SqlException ex) when (ex.Number is 2601 or 2627)
        {
            throw new AppException(ErrorKind.Conflict, "sale.duplicate", "That payment or session has already been recorded.");
        }
        catch (SqlException ex) when (ex.Number is 51000 or >= 52000 and < 52100)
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
            52000 => AppException.NotFound(),
            52001 => Conflict("sale.not_pending", "This sale has already been paid or cancelled."),
            52002 => Rule("sale.wrong_amount", "The payment must equal the total."),
            52003 => Conflict("sale.already_billed", "That appointment has already been paid for."),
            52004 => Rule("sale.appointment_invalid", "That appointment can no longer be billed."),
            52005 => Rule("sale.membership_changed", "The membership no longer applies. Create the sale again."),
            52006 => Rule("sale.package_unusable", "The package has no session left or has expired."),
            52007 => Conflict("sale.not_paid", "Only a paid sale can be refunded."),
            52008 => Rule("sale.sessions_used", "Sessions from this package have been used. Refund those sales first."),
            _ => Conflict("sale.busy", "The till is busy. Try again."),
        };
    }

    private async Task<IReadOnlyList<T>> Many<T>(string sql, object args, CancellationToken ct)
    {
        await using var connection = connections.Create();
        return (await connection.QueryAsync<T>(Sql.Command(sql, args, ct))).AsList();
    }

    private async Task<IReadOnlyList<TResult>> Map<TRow, TResult>(Func<TRow, TResult> map, string sql, object args, CancellationToken ct) =>
        (await Many<TRow>(sql, args, ct)).Select(map).ToList();

    private async Task<T> Scalar<T>(string sql, object args, CancellationToken ct)
    {
        await using var connection = connections.Create();
        return (await connection.ExecuteScalarAsync<T>(Sql.Command(sql, args, ct)))!;
    }

    private sealed record MembershipRow(int Id, string PlanName, DateTime StartDate, DateTime EndDate, decimal DiscountRate, string Status);

    private sealed record PackageRow(int Id, string PackageName, int ServiceId, int SessionsTotal, int SessionsLeft, DateTime ExpiresOn);

    private sealed record SaleRow(int Id, string ReceiptNumber, string? GuestName, string Status, decimal Total, DateTime BusinessDate);

    private sealed record DetailRow(
        int Id, string ReceiptNumber, int? GuestId, string? GuestName, string Status, decimal Subtotal, decimal DiscountTotal,
        decimal TaxRate, decimal TaxTotal, decimal Total, DateTime BusinessDate, string? Method);
}
