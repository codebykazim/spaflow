using System.Net.Http.Headers;
using System.Net.Http.Json;
using Dapper;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.SqlClient;

namespace SpaFlow.Tests.Integration;

public sealed record Account(int UserId, int? TenantId, string Email);
public sealed record Session(string AccessToken, SessionUser User);
public sealed record SessionUser(int Id, string Email, string Role, int? TenantId, string? TenantName, bool MustChangePassword);

/// <summary>Creates isolated rows directly, so each test owns its tenants and users.</summary>
public static class TestData
{
    public const string Password = "Correct-Horse-Battery-1";

    public static async Task<int> CreateTenant(TestDatabase db)
    {
        await using var connection = new SqlConnection(db.ConnectionString);
        var slug = $"t-{Guid.NewGuid():N}";
        return await connection.ExecuteScalarAsync<int>(
            """
            INSERT dbo.Tenants (Name, Slug, TimeZoneId, CurrencyCode)
            OUTPUT INSERTED.Id VALUES (@slug, @slug, 'Asia/Karachi', 'PKR')
            """, new { slug });
    }

    public static async Task<Account> CreateUser(TestDatabase db, string role, int? tenantId)
    {
        await using var connection = new SqlConnection(db.ConnectionString);
        var email = $"u-{Guid.NewGuid():N}@example.test";
        var hash = new PasswordHasher<object>().HashPassword(new object(), Password);
        var id = await connection.ExecuteScalarAsync<int>(
            """
            INSERT dbo.Users (TenantId, Email, PasswordHash, FirstName, LastName)
            VALUES (@tenantId, @email, @hash, N'Test', N'User');
            DECLARE @id INT = SCOPE_IDENTITY();
            INSERT dbo.UserRoles (UserId, RoleId) SELECT @id, Id FROM dbo.Roles WHERE Name = @role;
            SELECT @id;
            """, new { tenantId, email, hash, role });
        return new Account(id, tenantId, email);
    }

    public static Task<HttpResponseMessage> Login(HttpClient client, string email, string password = Password) =>
        client.PostAsJsonAsync("/api/auth/login", new { email, password });

    public static async Task<Session> SignIn(HttpClient client, Account account)
    {
        var response = await Login(client, account.Email);
        response.EnsureSuccessStatusCode();
        var session = (await response.Content.ReadFromJsonAsync<Session>())!;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", session.AccessToken);
        return session;
    }
}
