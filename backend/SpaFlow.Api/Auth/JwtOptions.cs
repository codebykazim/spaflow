using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.IdentityModel.Tokens;
using SpaFlow.Application.Abstractions;
using SpaFlow.Application.Auth;

namespace SpaFlow.Api.Auth;

public static class ClaimNames
{
    public const string Subject = "sub";
    public const string Role = "role";
    public const string Tenant = "tenant_id";
    public const string Stamp = "stamp";
    public const string MustChangePassword = "mcp";

    public static int UserId(this ClaimsPrincipal user) => int.Parse(user.FindFirstValue(Subject)!);

    /// <summary>The only source of the tenant: the validated token, never the request.</summary>
    public static int TenantId(this ClaimsPrincipal user) => int.Parse(user.FindFirstValue(Tenant)!);
}

public sealed class JwtOptions
{
    public const string Issuer = "spaflow";
    public const string Audience = "spaflow-web";

    public string SigningKey { get; init; } = "";
    public int AccessMinutes { get; init; } = 15;

    public SymmetricSecurityKey Key => SigningKey.Length >= 32
        ? new SymmetricSecurityKey(Encoding.UTF8.GetBytes(SigningKey))
        : throw new InvalidOperationException("Jwt:SigningKey must be set and at least 32 characters long.");
}

public sealed class JwtIssuer(JwtOptions options, TimeProvider clock) : IAccessTokenIssuer
{
    public string Issue(UserAccount user)
    {
        var claims = new List<Claim>
        {
            new(ClaimNames.Subject, user.Id.ToString()),
            new(ClaimNames.Role, user.Role),
            new(ClaimNames.Stamp, user.SecurityStamp.ToString()),
        };
        if (user.TenantId is { } tenantId) claims.Add(new(ClaimNames.Tenant, tenantId.ToString()));
        if (user.MustChangePassword) claims.Add(new(ClaimNames.MustChangePassword, "true"));

        var now = clock.GetUtcNow().UtcDateTime;
        var token = new JwtSecurityToken(JwtOptions.Issuer, JwtOptions.Audience, claims, now,
            now.AddMinutes(options.AccessMinutes),
            new SigningCredentials(options.Key, SecurityAlgorithms.HmacSha256));
        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}
