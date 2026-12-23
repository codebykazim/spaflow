using Dapper;
using SpaFlow.Application.Abstractions;

namespace SpaFlow.Infrastructure.Data;

internal static class Sql
{
    public static CommandDefinition Command(string sql, object? args, CancellationToken ct) =>
        new(sql, args, commandTimeout: 15, cancellationToken: ct);

    /// <summary>Makes a search term literal inside LIKE.</summary>
    public static string? Contains(string? term) => string.IsNullOrWhiteSpace(term)
        ? null
        : "%" + term.Trim().Replace("[", "[[]").Replace("%", "[%]").Replace("_", "[_]") + "%";
}

public sealed class AuthRepository(ISqlConnectionFactory connections) : IAuthRepository, IAuditLog
{
    private const string SelectAccount = """
        SELECT u.Id, u.TenantId, u.Email, u.PasswordHash, u.FirstName, u.LastName, r.Name AS Role,
               u.IsActive, u.MustChangePassword, u.LockoutEndUtc, u.SecurityStamp,
               t.Name AS TenantName, t.Status AS TenantStatus
        FROM dbo.Users u
        JOIN dbo.UserRoles ur ON ur.UserId = u.Id
        JOIN dbo.Roles r ON r.Id = ur.RoleId
        LEFT JOIN dbo.Tenants t ON t.Id = u.TenantId
        """;

    public Task<UserAccount?> FindByEmail(string email, CancellationToken ct) =>
        Single<UserAccount>(SelectAccount + " WHERE u.Email = @email", new { email }, ct);

    public Task<UserAccount?> FindById(int userId, CancellationToken ct) =>
        Single<UserAccount>(SelectAccount + " WHERE u.Id = @userId", new { userId }, ct);

    // One statement, so parallel guesses cannot lose a count.
    public Task RecordFailedLogin(int userId, int maxAttempts, DateTime lockUntilUtc, CancellationToken ct) => Execute(
        """
        UPDATE dbo.Users
        SET LockoutEndUtc = CASE WHEN FailedLoginCount + 1 >= @maxAttempts THEN @lockUntilUtc ELSE LockoutEndUtc END,
            FailedLoginCount = CASE WHEN FailedLoginCount + 1 >= @maxAttempts THEN 0 ELSE FailedLoginCount + 1 END
        WHERE Id = @userId
        """, new { userId, maxAttempts, lockUntilUtc }, ct);

    public Task ResetFailedLogins(int userId, CancellationToken ct) => Execute(
        "UPDATE dbo.Users SET FailedLoginCount = 0, LockoutEndUtc = NULL WHERE Id = @userId", new { userId }, ct);

    public Task AddRefreshToken(int userId, byte[] hash, Guid familyId, DateTime expiresAtUtc, CancellationToken ct) => Execute(
        "INSERT dbo.RefreshTokens (UserId, TokenHash, FamilyId, ExpiresAtUtc) VALUES (@userId, @hash, @familyId, @expiresAtUtc)",
        new { userId, hash, familyId, expiresAtUtc }, ct);

    public Task<RefreshToken?> FindRefreshToken(byte[] hash, CancellationToken ct) => Single<RefreshToken>(
        "SELECT Id, UserId, FamilyId, ExpiresAtUtc, RevokedAtUtc, ReplacedById FROM dbo.RefreshTokens WHERE TokenHash = @hash",
        new { hash }, ct);

    public async Task<bool> RotateRefreshToken(
        RefreshToken old, byte[] newHash, DateTime expiresAtUtc, DateTime nowUtc, CancellationToken ct)
    {
        await using var connection = connections.Create();
        return await connection.ExecuteScalarAsync<bool>(Sql.Command(
            """
            SET XACT_ABORT ON;
            BEGIN TRANSACTION;
            UPDATE dbo.RefreshTokens SET RevokedAtUtc = @nowUtc WHERE Id = @Id AND RevokedAtUtc IS NULL;
            IF @@ROWCOUNT = 0
            BEGIN
                ROLLBACK;
                SELECT CAST(0 AS BIT);
                RETURN;
            END;
            INSERT dbo.RefreshTokens (UserId, TokenHash, FamilyId, ExpiresAtUtc)
            VALUES (@UserId, @newHash, @FamilyId, @expiresAtUtc);
            UPDATE dbo.RefreshTokens SET ReplacedById = SCOPE_IDENTITY() WHERE Id = @Id;
            COMMIT;
            SELECT CAST(1 AS BIT);
            """, new { old.Id, old.UserId, old.FamilyId, newHash, expiresAtUtc, nowUtc }, ct));
    }

    public Task RevokeFamily(Guid familyId, DateTime nowUtc, CancellationToken ct) => Execute(
        "UPDATE dbo.RefreshTokens SET RevokedAtUtc = @nowUtc WHERE FamilyId = @familyId AND RevokedAtUtc IS NULL",
        new { familyId, nowUtc }, ct);

    public Task ChangePassword(int userId, string passwordHash, bool mustChange, DateTime nowUtc, CancellationToken ct) => Execute(
        """
        SET XACT_ABORT ON;
        BEGIN TRANSACTION;
        UPDATE dbo.Users
        SET PasswordHash = @passwordHash, MustChangePassword = @mustChange, SecurityStamp = NEWID(),
            FailedLoginCount = 0, LockoutEndUtc = NULL, UpdatedAtUtc = @nowUtc
        WHERE Id = @userId;
        UPDATE dbo.RefreshTokens SET RevokedAtUtc = @nowUtc WHERE UserId = @userId AND RevokedAtUtc IS NULL;
        COMMIT;
        """, new { userId, passwordHash, mustChange, nowUtc }, ct);

    public Task Write(int? tenantId, int? userId, string action, string entityType, int? entityId, CancellationToken ct) => Execute(
        "INSERT dbo.AuditLogs (TenantId, UserId, Action, EntityType, EntityId) VALUES (@tenantId, @userId, @action, @entityType, @entityId)",
        new { tenantId, userId, action, entityType, entityId }, ct);

    private async Task<T?> Single<T>(string sql, object args, CancellationToken ct)
    {
        await using var connection = connections.Create();
        return await connection.QuerySingleOrDefaultAsync<T>(Sql.Command(sql, args, ct));
    }

    private async Task Execute(string sql, object args, CancellationToken ct)
    {
        await using var connection = connections.Create();
        await connection.ExecuteAsync(Sql.Command(sql, args, ct));
    }
}
