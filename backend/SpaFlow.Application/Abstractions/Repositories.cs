namespace SpaFlow.Application.Abstractions;

public sealed record UserAccount(
    int Id, int? TenantId, string Email, string PasswordHash, string FirstName, string LastName, string Role,
    bool IsActive, bool MustChangePassword, DateTime? LockoutEndUtc, Guid SecurityStamp,
    string? TenantName, string? TenantStatus);

public sealed record RefreshToken(
    long Id, int UserId, Guid FamilyId, DateTime ExpiresAtUtc, DateTime? RevokedAtUtc, long? ReplacedById);

public sealed record UserSummary(int Id, string Email, string FirstName, string LastName, string Role, bool IsActive);

public sealed record PageRequest(int Page = 1, int PageSize = 20, string? Search = null, string? Sort = null, string? Dir = null);

public sealed record Page<T>(IReadOnlyList<T> Items, int PageNumber, int PageSize, int TotalCount);

public sealed record TenantSettings(
    string Name, string TimeZoneId, string CurrencyCode, decimal TaxRate, decimal MaxStaffDiscountRate);

public sealed record TenantSummary(
    int Id, string Name, string Slug, string TimeZoneId, string CurrencyCode, string Status, string SubscriptionPlan);

public sealed record PlatformStatistics(int Tenants, int ActiveTenants, int ActiveUsers);

public sealed record NewUser(string Email, string PasswordHash, string FirstName, string LastName, string Role);

public interface IAuthRepository
{
    Task<UserAccount?> FindByEmail(string email, CancellationToken ct);
    Task<UserAccount?> FindById(int userId, CancellationToken ct);
    Task RecordFailedLogin(int userId, int maxAttempts, DateTime lockUntilUtc, CancellationToken ct);
    Task ResetFailedLogins(int userId, CancellationToken ct);
    Task AddRefreshToken(int userId, byte[] hash, Guid familyId, DateTime expiresAtUtc, CancellationToken ct);
    Task<RefreshToken?> FindRefreshToken(byte[] hash, CancellationToken ct);
    /// <summary>False when the old token was already used, so only one caller can rotate it.</summary>
    Task<bool> RotateRefreshToken(RefreshToken old, byte[] newHash, DateTime expiresAtUtc, DateTime nowUtc, CancellationToken ct);
    Task RevokeFamily(Guid familyId, DateTime nowUtc, CancellationToken ct);
    Task ChangePassword(int userId, string passwordHash, bool mustChange, DateTime nowUtc, CancellationToken ct);
}

/// <summary>Staff of one tenant. Every method takes the tenant, so none can reach across tenants.</summary>
public interface IUserRepository
{
    Task<Page<UserSummary>> List(int tenantId, PageRequest page, CancellationToken ct);
    Task<UserSummary?> Find(int tenantId, int userId, CancellationToken ct);
    /// <summary>Null when the email is already taken.</summary>
    Task<int?> Create(int tenantId, NewUser user, CancellationToken ct);
    Task Update(int tenantId, int userId, string firstName, string lastName, string role, CancellationToken ct);
    Task SetActive(int tenantId, int userId, bool isActive, CancellationToken ct);
}

public interface ITenantRepository
{
    Task<TenantSettings?> GetSettings(int tenantId, CancellationToken ct);
    Task UpdateSettings(int tenantId, TenantSettings settings, CancellationToken ct);
    Task<Page<TenantSummary>> List(PageRequest page, CancellationToken ct);
    Task<TenantSummary?> Find(int tenantId, CancellationToken ct);
    /// <summary>Creates the tenant and its first admin together. Null when the slug or email is taken.</summary>
    Task<int?> Create(TenantSettings settings, string slug, NewUser admin, CancellationToken ct);
    Task<bool> SetStatus(int tenantId, string status, CancellationToken ct);
    Task<PlatformStatistics> Statistics(CancellationToken ct);
}

public interface IAuditLog
{
    Task Write(int? tenantId, int? userId, string action, string entityType, int? entityId, CancellationToken ct);
}
