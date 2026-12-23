using Microsoft.AspNetCore.Identity;
using Microsoft.Data.SqlClient;

namespace SpaFlow.Database;

/// <summary>Demo accounts for local use: a Super Admin and two spas. Running it again resets their passwords.</summary>
public static class DevelopmentSeed
{
    private static readonly (string? Slug, string Email, string Role, string FirstName)[] Users =
    [
        (null, "super@spaflow.test", "SuperAdmin", "Platform"),
        ("lotus", "admin@lotus.test", "SpaAdmin", "Sara"),
        ("lotus", "reception@lotus.test", "Receptionist", "Ali"),
        ("lotus", "therapist@lotus.test", "Therapist", "Hina"),
        ("cedar", "admin@cedar.test", "SpaAdmin", "Omar"),
    ];

    public static void Run(string connectionString, string password)
    {
        if (password.Length < 12)
            throw new ArgumentException("The seed password must be at least 12 characters.");

        var hash = new PasswordHasher<object>().HashPassword(new object(), password);
        using var connection = new SqlConnection(connectionString);
        connection.Open();

        foreach (var (slug, name, currency) in new[] { ("lotus", "Lotus Spa", "PKR"), ("cedar", "Cedar Wellness", "GBP") })
        {
            Execute(connection,
                """
                IF NOT EXISTS (SELECT 1 FROM dbo.Tenants WHERE Slug = @slug)
                    INSERT dbo.Tenants (Name, Slug, TimeZoneId, CurrencyCode)
                    VALUES (@name, @slug, CASE @slug WHEN 'lotus' THEN 'Asia/Karachi' ELSE 'Europe/London' END, @currency)
                """, ("slug", slug), ("name", name), ("currency", currency));
        }

        foreach (var user in Users)
        {
            Execute(connection,
                """
                UPDATE dbo.Users
                SET PasswordHash = @hash, SecurityStamp = NEWID(), IsActive = 1, MustChangePassword = 0,
                    FailedLoginCount = 0, LockoutEndUtc = NULL
                WHERE Email = @email;
                IF @@ROWCOUNT = 0
                BEGIN
                    INSERT dbo.Users (TenantId, Email, PasswordHash, FirstName, LastName)
                    VALUES ((SELECT Id FROM dbo.Tenants WHERE Slug = @slug), @email, @hash, @first, N'Demo');
                    DECLARE @id INT = SCOPE_IDENTITY();
                    INSERT dbo.UserRoles (UserId, RoleId) SELECT @id, Id FROM dbo.Roles WHERE Name = @role;
                END
                """, ("slug", user.Slug), ("email", user.Email), ("hash", hash), ("first", user.FirstName), ("role", user.Role));
        }

        Console.WriteLine($"Seeded: {string.Join(", ", Users.Select(u => u.Email))}");
    }

    private static void Execute(SqlConnection connection, string sql, params (string Name, string? Value)[] parameters)
    {
        using var command = new SqlCommand(sql, connection);
        foreach (var (name, value) in parameters)
            command.Parameters.AddWithValue(name, (object?)value ?? DBNull.Value);
        command.ExecuteNonQuery();
    }
}
