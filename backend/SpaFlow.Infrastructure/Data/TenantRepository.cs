using Dapper;
using Microsoft.Data.SqlClient;
using SpaFlow.Application.Abstractions;

namespace SpaFlow.Infrastructure.Data;

public sealed class TenantRepository(ISqlConnectionFactory connections) : ITenantRepository
{
    private const string Summary =
        "SELECT Id, Name, Slug, TimeZoneId, CurrencyCode, Status, SubscriptionPlan FROM dbo.Tenants";

    public async Task<TenantSettings?> GetSettings(int tenantId, CancellationToken ct)
    {
        await using var connection = connections.Create();
        return await connection.QuerySingleOrDefaultAsync<TenantSettings>(Sql.Command(
            "SELECT Name, TimeZoneId, CurrencyCode, TaxRate, MaxStaffDiscountRate FROM dbo.Tenants WHERE Id = @tenantId",
            new { tenantId }, ct));
    }

    public async Task UpdateSettings(int tenantId, TenantSettings s, CancellationToken ct)
    {
        await using var connection = connections.Create();
        await connection.ExecuteAsync(Sql.Command(
            """
            UPDATE dbo.Tenants
            SET Name = @Name, TimeZoneId = @TimeZoneId, CurrencyCode = @CurrencyCode, TaxRate = @TaxRate,
                MaxStaffDiscountRate = @MaxStaffDiscountRate, UpdatedAtUtc = SYSUTCDATETIME()
            WHERE Id = @tenantId
            """, new { tenantId, s.Name, s.TimeZoneId, s.CurrencyCode, s.TaxRate, s.MaxStaffDiscountRate }, ct));
    }

    public async Task<Page<TenantSummary>> List(PageRequest page, CancellationToken ct)
    {
        const string filter = " WHERE (@search IS NULL OR Name LIKE @search OR Slug LIKE @search)";
        var number = Math.Max(page.Page, 1);
        var size = Math.Clamp(page.PageSize, 1, 100);

        await using var connection = connections.Create();
        await using var results = await connection.QueryMultipleAsync(Sql.Command(
            $"SELECT COUNT(*) FROM dbo.Tenants{filter}; {Summary}{filter} ORDER BY Name, Id OFFSET @skip ROWS FETCH NEXT @size ROWS ONLY;",
            new { search = Sql.Contains(page.Search), skip = (long)(number - 1) * size, size }, ct));

        var total = await results.ReadSingleAsync<int>();
        var items = (await results.ReadAsync<TenantSummary>()).AsList();
        return new Page<TenantSummary>(items, number, size, total);
    }

    public async Task<TenantSummary?> Find(int tenantId, CancellationToken ct)
    {
        await using var connection = connections.Create();
        return await connection.QuerySingleOrDefaultAsync<TenantSummary>(
            Sql.Command(Summary + " WHERE Id = @tenantId", new { tenantId }, ct));
    }

    public async Task<int?> Create(TenantSettings s, string slug, NewUser admin, CancellationToken ct)
    {
        await using var connection = connections.Create();
        try
        {
            return await connection.ExecuteScalarAsync<int>(Sql.Command(
                """
                SET XACT_ABORT ON;
                BEGIN TRANSACTION;
                INSERT dbo.Tenants (Name, Slug, TimeZoneId, CurrencyCode)
                VALUES (@Name, @slug, @TimeZoneId, @CurrencyCode);
                DECLARE @tenantId INT = SCOPE_IDENTITY();
                INSERT dbo.Users (TenantId, Email, PasswordHash, FirstName, LastName, MustChangePassword)
                VALUES (@tenantId, @Email, @PasswordHash, @FirstName, @LastName, 1);
                DECLARE @userId INT = SCOPE_IDENTITY();
                INSERT dbo.UserRoles (UserId, RoleId) SELECT @userId, Id FROM dbo.Roles WHERE Name = @Role;
                COMMIT;
                SELECT @tenantId;
                """,
                new { s.Name, slug, s.TimeZoneId, s.CurrencyCode, admin.Email, admin.PasswordHash, admin.FirstName, admin.LastName, admin.Role },
                ct));
        }
        catch (SqlException ex) when (UserRepository.IsDuplicate(ex))
        {
            return null;
        }
    }

    public async Task<bool> SetStatus(int tenantId, string status, CancellationToken ct)
    {
        await using var connection = connections.Create();
        return await connection.ExecuteAsync(Sql.Command(
            "UPDATE dbo.Tenants SET Status = @status, UpdatedAtUtc = SYSUTCDATETIME() WHERE Id = @tenantId",
            new { tenantId, status }, ct)) == 1;
    }

    public async Task<PlatformStatistics> Statistics(CancellationToken ct)
    {
        await using var connection = connections.Create();
        return await connection.QuerySingleAsync<PlatformStatistics>(Sql.Command(
            """
            SELECT (SELECT COUNT(*) FROM dbo.Tenants) AS Tenants,
                   (SELECT COUNT(*) FROM dbo.Tenants WHERE Status = 'Active') AS ActiveTenants,
                   (SELECT COUNT(*) FROM dbo.Users WHERE IsActive = 1 AND TenantId IS NOT NULL) AS ActiveUsers
            """, null, ct));
    }
}
