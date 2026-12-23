using Dapper;
using Microsoft.Data.SqlClient;
using SpaFlow.Application.Abstractions;

namespace SpaFlow.Infrastructure.Data;

public sealed class UserRepository(ISqlConnectionFactory connections) : IUserRepository
{
    private const string Select = """
        SELECT u.Id, u.Email, u.FirstName, u.LastName, r.Name AS Role, u.IsActive
        FROM dbo.Users u
        JOIN dbo.UserRoles ur ON ur.UserId = u.Id
        JOIN dbo.Roles r ON r.Id = ur.RoleId
        WHERE u.TenantId = @tenantId
        """;

    public async Task<Page<UserSummary>> List(int tenantId, PageRequest page, CancellationToken ct)
    {
        const string filter = " AND (@search IS NULL OR u.Email LIKE @search OR CONCAT(u.FirstName, N' ', u.LastName) LIKE @search)";
        var number = Math.Max(page.Page, 1);
        var size = Math.Clamp(page.PageSize, 1, 100);
        var args = new
        {
            tenantId,
            search = Sql.Contains(page.Search),
            sort = page.Sort,
            desc = string.Equals(page.Dir, "desc", StringComparison.OrdinalIgnoreCase),
            skip = (long)(number - 1) * size,
            size,
        };

        await using var connection = connections.Create();
        await using var results = await connection.QueryMultipleAsync(Sql.Command(
            $"""
            SELECT COUNT(*) FROM dbo.Users u WHERE u.TenantId = @tenantId{filter};
            {Select}{filter}
            ORDER BY
                CASE WHEN @desc = 0 THEN CASE @sort WHEN 'email' THEN u.Email WHEN 'role' THEN r.Name ELSE u.LastName END END,
                CASE WHEN @desc = 1 THEN CASE @sort WHEN 'email' THEN u.Email WHEN 'role' THEN r.Name ELSE u.LastName END END DESC,
                u.Id
            OFFSET @skip ROWS FETCH NEXT @size ROWS ONLY;
            """, args, ct));

        var total = await results.ReadSingleAsync<int>();
        var items = (await results.ReadAsync<UserSummary>()).AsList();
        return new Page<UserSummary>(items, number, size, total);
    }

    public async Task<UserSummary?> Find(int tenantId, int userId, CancellationToken ct)
    {
        await using var connection = connections.Create();
        return await connection.QuerySingleOrDefaultAsync<UserSummary>(
            Sql.Command(Select + " AND u.Id = @userId", new { tenantId, userId }, ct));
    }

    public async Task<int?> Create(int tenantId, NewUser user, CancellationToken ct)
    {
        await using var connection = connections.Create();
        try
        {
            return await connection.ExecuteScalarAsync<int>(Sql.Command(
                """
                SET XACT_ABORT ON;
                BEGIN TRANSACTION;
                INSERT dbo.Users (TenantId, Email, PasswordHash, FirstName, LastName, MustChangePassword)
                VALUES (@tenantId, @Email, @PasswordHash, @FirstName, @LastName, 1);
                DECLARE @id INT = SCOPE_IDENTITY();
                INSERT dbo.UserRoles (UserId, RoleId) SELECT @id, Id FROM dbo.Roles WHERE Name = @Role;
                COMMIT;
                SELECT @id;
                """, new { tenantId, user.Email, user.PasswordHash, user.FirstName, user.LastName, user.Role }, ct));
        }
        catch (SqlException ex) when (IsDuplicate(ex))
        {
            return null;
        }
    }

    public async Task Update(int tenantId, int userId, string firstName, string lastName, string role, CancellationToken ct)
    {
        await using var connection = connections.Create();
        // A new stamp makes existing access tokens, which carry the old role, stop working.
        await connection.ExecuteAsync(Sql.Command(
            """
            SET XACT_ABORT ON;
            BEGIN TRANSACTION;
            UPDATE dbo.Users
            SET FirstName = @firstName, LastName = @lastName, UpdatedAtUtc = SYSUTCDATETIME(),
                SecurityStamp = CASE WHEN EXISTS (
                    SELECT 1 FROM dbo.UserRoles ur JOIN dbo.Roles r ON r.Id = ur.RoleId
                    WHERE ur.UserId = @userId AND r.Name = @role) THEN SecurityStamp ELSE NEWID() END
            WHERE TenantId = @tenantId AND Id = @userId;
            IF @@ROWCOUNT = 1
                UPDATE dbo.UserRoles SET RoleId = (SELECT Id FROM dbo.Roles WHERE Name = @role) WHERE UserId = @userId;
            COMMIT;
            """, new { tenantId, userId, firstName, lastName, role }, ct));
    }

    public async Task SetActive(int tenantId, int userId, bool isActive, CancellationToken ct)
    {
        await using var connection = connections.Create();
        await connection.ExecuteAsync(Sql.Command(
            "UPDATE dbo.Users SET IsActive = @isActive, UpdatedAtUtc = SYSUTCDATETIME() WHERE TenantId = @tenantId AND Id = @userId",
            new { tenantId, userId, isActive }, ct));
    }

    internal static bool IsDuplicate(SqlException ex) => ex.Number is 2601 or 2627;
}
