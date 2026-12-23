using System.Security.Cryptography;
using Microsoft.AspNetCore.Identity;
using SpaFlow.Application.Abstractions;
using SpaFlow.Domain;

namespace SpaFlow.Application.Auth;

public interface IAccessTokenIssuer
{
    string Issue(UserAccount user);
}

public sealed record AuthOptions
{
    public int RefreshDays { get; init; } = 7;
    public int MaxFailedLogins { get; init; } = 5;
    public int LockoutMinutes { get; init; } = 15;
    /// <summary>A just-rotated token is refused without ending the session, for requests that raced each other.</summary>
    public int ReuseGraceSeconds { get; init; } = 10;
}

public sealed record SessionUser(
    int Id, string Email, string FirstName, string LastName, string Role, int? TenantId, string? TenantName,
    bool MustChangePassword)
{
    public static SessionUser From(UserAccount u) =>
        new(u.Id, u.Email, u.FirstName, u.LastName, u.Role, u.TenantId, u.TenantName, u.MustChangePassword);
}

public sealed record Session(string AccessToken, SessionUser User);

public sealed record IssuedSession(Session Session, string RefreshToken, DateTime RefreshExpiresUtc);

public sealed class AuthService(
    IAuthRepository repository, IAccessTokenIssuer tokens, IAuditLog audit, IPasswordHasher<object> hasher,
    AuthOptions options, TimeProvider clock)
{
    private static readonly object NoUser = new();
    // Verified against when the email is unknown, so both failures take similar time.
    private static readonly string DummyHash = new PasswordHasher<object>().HashPassword(NoUser, Guid.NewGuid().ToString());

    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    public static bool CanSignIn(UserAccount user) => user.IsActive && user.TenantStatus is null or "Active";

    public async Task<IssuedSession> Login(string email, string password, CancellationToken ct)
    {
        var user = await repository.FindByEmail(email.Trim(), ct);
        var verified = hasher.VerifyHashedPassword(NoUser, user?.PasswordHash ?? DummyHash, password)
            != PasswordVerificationResult.Failed;

        if (user is null || user.LockoutEndUtc > Now || !CanSignIn(user))
            throw InvalidCredentials();

        if (!verified)
        {
            await repository.RecordFailedLogin(user.Id, options.MaxFailedLogins, Now.AddMinutes(options.LockoutMinutes), ct);
            await audit.Write(user.TenantId, user.Id, "auth.login_failed", "User", user.Id, ct);
            throw InvalidCredentials();
        }

        await repository.ResetFailedLogins(user.Id, ct);
        var (token, hash, expires) = NewRefreshToken();
        await repository.AddRefreshToken(user.Id, hash, Guid.NewGuid(), expires, ct);
        await audit.Write(user.TenantId, user.Id, "auth.login", "User", user.Id, ct);
        return Result(user, token, expires);
    }

    public async Task<IssuedSession> Refresh(string? refreshToken, CancellationToken ct)
    {
        var current = await Find(refreshToken, ct) ?? throw SessionExpired();

        if (current.RevokedAtUtc is { } revokedAt)
        {
            // Reusing a rotated token means two parties hold it, so the whole family is revoked.
            var withinGrace = options.ReuseGraceSeconds > 0
                && Now - revokedAt <= TimeSpan.FromSeconds(options.ReuseGraceSeconds);
            if (current.ReplacedById is not null && !withinGrace)
                await repository.RevokeFamily(current.FamilyId, Now, ct);
            throw SessionExpired();
        }

        var user = await repository.FindById(current.UserId, ct);
        if (current.ExpiresAtUtc <= Now || user is null || !CanSignIn(user))
            throw SessionExpired();

        var (token, hash, expires) = NewRefreshToken();
        if (!await repository.RotateRefreshToken(current, hash, expires, Now, ct))
            throw SessionExpired();
        return Result(user, token, expires);
    }

    public async Task Logout(string? refreshToken, CancellationToken ct)
    {
        if (await Find(refreshToken, ct) is { } current)
            await repository.RevokeFamily(current.FamilyId, Now, ct);
    }

    public async Task<SessionUser> Me(int userId, CancellationToken ct) =>
        SessionUser.From(await repository.FindById(userId, ct) ?? throw AppException.NotFound());

    public async Task ChangePassword(int userId, string currentPassword, string newPassword, CancellationToken ct)
    {
        var user = await repository.FindById(userId, ct) ?? throw AppException.NotFound();
        if (hasher.VerifyHashedPassword(NoUser, user.PasswordHash, currentPassword) == PasswordVerificationResult.Failed)
            throw new AppException(ErrorKind.Rule, "auth.wrong_password", "The current password is not correct.");

        await repository.ChangePassword(userId, hasher.HashPassword(NoUser, newPassword), mustChange: false, Now, ct);
        await audit.Write(user.TenantId, userId, "auth.password_changed", "User", userId, ct);
    }

    private Task<RefreshToken?> Find(string? token, CancellationToken ct) =>
        string.IsNullOrEmpty(token)
            ? Task.FromResult<RefreshToken?>(null)
            : repository.FindRefreshToken(Hash(token), ct);

    private (string Token, byte[] Hash, DateTime Expires) NewRefreshToken()
    {
        var token = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        return (token, Hash(token), Now.AddDays(options.RefreshDays));
    }

    private static byte[] Hash(string token) => SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(token));

    private IssuedSession Result(UserAccount user, string refreshToken, DateTime expires) =>
        new(new Session(tokens.Issue(user), SessionUser.From(user)), refreshToken, expires);

    private static AppException InvalidCredentials() =>
        new(ErrorKind.Unauthorized, "auth.invalid_credentials", "The email or password is not correct.");

    private static AppException SessionExpired() =>
        new(ErrorKind.Unauthorized, "auth.session_expired", "Please sign in again.");
}
