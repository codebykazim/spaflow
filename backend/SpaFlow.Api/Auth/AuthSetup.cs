using System.Security.Claims;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.IdentityModel.Tokens;
using SpaFlow.Application.Abstractions;
using SpaFlow.Application.Auth;

namespace SpaFlow.Api.Auth;

public static class AuthSetup
{
    public const string LoginRateLimit = "login";

    public static IServiceCollection AddSpaFlowAuth(this IServiceCollection services)
    {
        // Options are read when first used, so hosting and test overrides are already applied.
        services.AddSingleton(p => p.GetRequiredService<IConfiguration>().GetSection("Jwt").Get<JwtOptions>() ?? new JwtOptions());
        services.AddSingleton(p => p.GetRequiredService<IConfiguration>().GetSection("Auth").Get<AuthOptions>() ?? new AuthOptions());
        services.AddSingleton<IAccessTokenIssuer, JwtIssuer>();
        services.AddMemoryCache();

        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
        services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme).Configure<JwtOptions>((bearer, jwt) =>
        {
            bearer.MapInboundClaims = false;
            bearer.TokenValidationParameters = new TokenValidationParameters
            {
                ValidIssuer = JwtOptions.Issuer,
                ValidAudience = JwtOptions.Audience,
                IssuerSigningKey = jwt.Key,
                ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
                ClockSkew = TimeSpan.FromSeconds(30),
                NameClaimType = ClaimNames.Subject,
                RoleClaimType = ClaimNames.Role,
            };
            bearer.Events = new JwtBearerEvents { OnTokenValidated = RejectStaleSessions };
        });

        // Everything requires sign-in unless it says otherwise.
        services.AddAuthorizationBuilder()
            .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());

        services.AddRateLimiter(limiter =>
        {
            limiter.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            limiter.AddPolicy(LoginRateLimit, context => RateLimitPartition.GetFixedWindowLimiter(
                context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = context.RequestServices.GetRequiredService<IConfiguration>()
                        .GetValue("Auth:LoginsPerMinute", 10),
                    Window = TimeSpan.FromMinutes(1),
                }));
        });

        return services;
    }

    /// <summary>A deactivated user, changed password or suspended tenant ends access within the cache time.</summary>
    private static async Task RejectStaleSessions(TokenValidatedContext context)
    {
        var services = context.HttpContext.RequestServices;
        var cache = services.GetRequiredService<IMemoryCache>();
        var seconds = services.GetRequiredService<IConfiguration>().GetValue("Auth:StatusCacheSeconds", 60);
        var userId = context.Principal!.UserId();
        var stamp = context.Principal!.FindFirstValue(ClaimNames.Stamp);

        if (!cache.TryGetValue((userId, stamp), out bool valid))
        {
            var user = await services.GetRequiredService<IAuthRepository>()
                .FindById(userId, context.HttpContext.RequestAborted);
            valid = user is not null && AuthService.CanSignIn(user) && user.SecurityStamp.ToString() == stamp;
            if (seconds > 0) cache.Set((userId, stamp), valid, TimeSpan.FromSeconds(seconds));
        }

        if (!valid) context.Fail("The session is no longer valid.");
    }

    /// <summary>With a temporary password, only the sign-in endpoints work.</summary>
    public static IApplicationBuilder UsePasswordChangeGate(this IApplicationBuilder app) => app.Use(async (context, next) =>
    {
        if (context.User.HasClaim(ClaimNames.MustChangePassword, "true") && !context.Request.Path.StartsWithSegments("/api/auth"))
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            await context.RequestServices.GetRequiredService<IProblemDetailsService>().WriteAsync(new ProblemDetailsContext
            {
                HttpContext = context,
                ProblemDetails = new ProblemDetails
                {
                    Status = StatusCodes.Status403Forbidden,
                    Title = "Change your temporary password first.",
                    Extensions = { ["code"] = "auth.password_change_required" },
                },
            });
            return;
        }

        await next(context);
    });
}
