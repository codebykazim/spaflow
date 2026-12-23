using System.Net;
using System.Net.Http.Json;
using Dapper;
using Microsoft.Data.SqlClient;
using static SpaFlow.Tests.Integration.TestData;

namespace SpaFlow.Tests.Integration;

public class AuthTests(TestDatabase db) : IClassFixture<TestDatabase>
{
    private static string Cookie(HttpResponseMessage response) =>
        response.Headers.GetValues("Set-Cookie").Single(c => c.StartsWith("spaflow_refresh="));

    private static Task<HttpResponseMessage> PostWithCookie(HttpClient client, string path, string setCookie, string? origin = null)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, path);
        request.Headers.Add("Cookie", setCookie.Split(';')[0]);
        if (origin is not null) request.Headers.Add("Origin", origin);
        return client.SendAsync(request);
    }

    private static HttpClient NoCookies(ApiFactory factory) => factory.CreateDefaultClient(new Uri("https://localhost"));

    [Theory]
    [InlineData("SuperAdmin")]
    [InlineData("SpaAdmin")]
    [InlineData("Receptionist")]
    [InlineData("Therapist")]
    public async Task Each_role_can_sign_in_and_read_its_profile(string role)
    {
        await using var factory = new ApiFactory(db.ConnectionString);
        int? tenant = role == "SuperAdmin" ? null : await CreateTenant(db);
        var account = await CreateUser(db, role, tenant);
        var client = factory.CreateSecureClient();

        await SignIn(client, account);
        var me = await client.GetFromJsonAsync<SessionUser>("/api/auth/me");

        Assert.Equal((role, tenant, account.Email), (me!.Role, me.TenantId, me.Email));
    }

    [Fact]
    public async Task Refresh_cookie_is_locked_down_and_only_its_hash_is_stored()
    {
        await using var factory = new ApiFactory(db.ConnectionString);
        var account = await CreateUser(db, "SpaAdmin", await CreateTenant(db));

        var cookie = Cookie(await Login(factory.CreateSecureClient(), account.Email)).ToLowerInvariant();

        Assert.Contains("httponly", cookie);
        Assert.Contains("secure", cookie);
        Assert.Contains("samesite=strict", cookie);
        Assert.Contains("path=/api/auth", cookie);
        await using var connection = new SqlConnection(db.ConnectionString);
        var stored = await connection.QuerySingleAsync<(int Length, string Password)>(
            """
            SELECT DATALENGTH(r.TokenHash), u.PasswordHash
            FROM dbo.RefreshTokens r JOIN dbo.Users u ON u.Id = r.UserId WHERE u.Id = @UserId
            """, account);
        Assert.Equal(32, stored.Length);
        Assert.DoesNotContain(TestData.Password, stored.Password);
    }

    [Fact]
    public async Task Wrong_password_and_unknown_email_look_the_same()
    {
        await using var factory = new ApiFactory(db.ConnectionString);
        var account = await CreateUser(db, "SpaAdmin", await CreateTenant(db));
        var client = factory.CreateSecureClient();

        var wrong = await Login(client, account.Email, "nope-nope-nope");
        var unknown = await Login(client, "nobody@example.test", "nope-nope-nope");

        Assert.Equal(HttpStatusCode.Unauthorized, wrong.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, unknown.StatusCode);
        Assert.Contains("auth.invalid_credentials", await wrong.Content.ReadAsStringAsync());
        Assert.Contains("auth.invalid_credentials", await unknown.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Five_failures_lock_the_account()
    {
        await using var factory = new ApiFactory(db.ConnectionString);
        var account = await CreateUser(db, "SpaAdmin", await CreateTenant(db));
        var client = factory.CreateSecureClient();

        for (var i = 0; i < 5; i++) await Login(client, account.Email, "nope-nope-nope");

        Assert.Equal(HttpStatusCode.Unauthorized, (await Login(client, account.Email)).StatusCode);
    }

    [Fact]
    public async Task Login_is_rate_limited()
    {
        await using var factory = new ApiFactory(db.ConnectionString, new() { ["Auth:LoginsPerMinute"] = "2" });
        var client = factory.CreateSecureClient();

        await Login(client, "a@example.test", "x");
        await Login(client, "a@example.test", "x");

        Assert.Equal(HttpStatusCode.TooManyRequests, (await Login(client, "a@example.test", "x")).StatusCode);
    }

    [Fact]
    public async Task Refresh_rotates_and_reusing_an_old_token_ends_the_session()
    {
        await using var factory = new ApiFactory(db.ConnectionString, new() { ["Auth:ReuseGraceSeconds"] = "0" });
        var account = await CreateUser(db, "SpaAdmin", await CreateTenant(db));
        var client = NoCookies(factory);
        var first = Cookie(await Login(client, account.Email));

        var rotated = await PostWithCookie(client, "/api/auth/refresh", first);
        var second = Cookie(rotated);
        var replay = await PostWithCookie(client, "/api/auth/refresh", first);
        var afterReplay = await PostWithCookie(client, "/api/auth/refresh", second);

        Assert.Equal(HttpStatusCode.OK, rotated.StatusCode);
        Assert.NotEqual(first.Split(';')[0], second.Split(';')[0]);
        Assert.Equal(HttpStatusCode.Unauthorized, replay.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, afterReplay.StatusCode);
    }

    [Fact]
    public async Task Logout_revokes_the_refresh_token()
    {
        await using var factory = new ApiFactory(db.ConnectionString);
        var account = await CreateUser(db, "SpaAdmin", await CreateTenant(db));
        var client = NoCookies(factory);
        var cookie = Cookie(await Login(client, account.Email));

        var logout = await PostWithCookie(client, "/api/auth/logout", cookie);

        Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await PostWithCookie(client, "/api/auth/refresh", cookie)).StatusCode);
    }

    [Fact]
    public async Task Cookie_endpoints_reject_a_foreign_origin()
    {
        await using var factory = new ApiFactory(db.ConnectionString);
        var account = await CreateUser(db, "SpaAdmin", await CreateTenant(db));
        var client = NoCookies(factory);
        var cookie = Cookie(await Login(client, account.Email));

        var response = await PostWithCookie(client, "/api/auth/refresh", cookie, "https://evil.example");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Suspending_the_tenant_cuts_off_existing_and_new_sessions()
    {
        await using var factory = new ApiFactory(db.ConnectionString);
        var account = await CreateUser(db, "SpaAdmin", await CreateTenant(db));
        var client = factory.CreateSecureClient();
        await SignIn(client, account);

        await using var connection = new SqlConnection(db.ConnectionString);
        await connection.ExecuteAsync("UPDATE dbo.Tenants SET Status = 'Suspended' WHERE Id = @TenantId", account);

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/auth/me")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Login(client, account.Email)).StatusCode);
    }

    [Fact]
    public async Task A_temporary_password_must_be_changed_before_anything_else()
    {
        await using var factory = new ApiFactory(db.ConnectionString);
        var account = await CreateUser(db, "SpaAdmin", await CreateTenant(db));
        await using var connection = new SqlConnection(db.ConnectionString);
        await connection.ExecuteAsync("UPDATE dbo.Users SET MustChangePassword = 1 WHERE Id = @UserId", account);
        var client = factory.CreateSecureClient();
        await SignIn(client, account);

        var blocked = await client.GetAsync("/api/users");
        var changed = await client.PutAsJsonAsync("/api/auth/password",
            new { currentPassword = TestData.Password, newPassword = "Brand-New-Passphrase-2" });
        var relogin = await Login(client, account.Email, "Brand-New-Passphrase-2");
        var session = (await relogin.Content.ReadFromJsonAsync<Session>())!;

        Assert.Equal(HttpStatusCode.Forbidden, blocked.StatusCode);
        Assert.Contains("auth.password_change_required", await blocked.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.NoContent, changed.StatusCode);
        Assert.False(session.User.MustChangePassword);
        // The token issued before the change no longer works.
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/auth/me")).StatusCode);
    }
}
