using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.RateLimiting;
using SpaFlow.Api.Auth;
using SpaFlow.Application.Auth;

namespace SpaFlow.Api.Controllers;

/// <summary>Refuses cross-site calls to endpoints that act on the refresh cookie.</summary>
public sealed class SameOriginAttribute : ActionFilterAttribute
{
    public override void OnActionExecuting(ActionExecutingContext context)
    {
        var request = context.HttpContext.Request;
        var origin = request.Headers.Origin.ToString();
        if (origin.Length == 0 || origin == $"{request.Scheme}://{request.Host}") return;

        var allowed = context.HttpContext.RequestServices.GetRequiredService<IConfiguration>()
            .GetSection("App:AllowedOrigins").Get<string[]>() ?? [];
        if (!allowed.Contains(origin)) context.Result = new StatusCodeResult(StatusCodes.Status403Forbidden);
    }
}

[ApiController]
[Route("api/auth")]
public sealed class AuthController(AuthService auth) : ControllerBase
{
    private const string Cookie = "spaflow_refresh";

    private static CookieOptions CookieOptions(DateTime? expires = null) => new()
    {
        HttpOnly = true,
        Secure = true,
        SameSite = SameSiteMode.Strict,
        Path = "/api/auth",
        Expires = expires,
    };

    [AllowAnonymous, HttpPost("login"), EnableRateLimiting(AuthSetup.LoginRateLimit)]
    public async Task<Session> Login(LoginRequest request, CancellationToken ct) =>
        SetCookie(await auth.Login(request.Email, request.Password, ct));

    [AllowAnonymous, HttpPost("refresh"), SameOrigin]
    public async Task<Session> Refresh(CancellationToken ct) =>
        SetCookie(await auth.Refresh(Request.Cookies[Cookie], ct));

    [AllowAnonymous, HttpPost("logout"), SameOrigin]
    public async Task<IActionResult> Logout(CancellationToken ct)
    {
        await auth.Logout(Request.Cookies[Cookie], ct);
        Response.Cookies.Delete(Cookie, CookieOptions());
        return NoContent();
    }

    [HttpGet("me")]
    public Task<SessionUser> Me(CancellationToken ct) => auth.Me(User.UserId(), ct);

    [HttpPut("password"), EnableRateLimiting(AuthSetup.LoginRateLimit)]
    public async Task<IActionResult> ChangePassword(ChangePasswordRequest request, CancellationToken ct)
    {
        await auth.ChangePassword(User.UserId(), request.CurrentPassword, request.NewPassword, ct);
        Response.Cookies.Delete(Cookie, CookieOptions());
        return NoContent();
    }

    private Session SetCookie(IssuedSession result)
    {
        Response.Cookies.Append(Cookie, result.RefreshToken, CookieOptions(result.RefreshExpiresUtc));
        Response.Headers.CacheControl = "no-store";
        return result.Session;
    }
}
