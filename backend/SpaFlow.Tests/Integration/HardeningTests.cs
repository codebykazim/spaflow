using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Dapper;
using Microsoft.Data.SqlClient;
using SpaFlow.Database;
using static SpaFlow.Tests.Integration.BookingSpa;

namespace SpaFlow.Tests.Integration;

public class HardeningTests(TestDatabase db) : IClassFixture<TestDatabase>
{
    private static async Task Refused(HttpResponseMessage response, HttpStatusCode status, string code)
    {
        var text = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == status && text.Contains($"\"{code}\""), $"{response.StatusCode}: {text}");
    }

    private async Task<(ApiFactory, BookingSpa)> NewSpa()
    {
        var factory = new ApiFactory(db.ConnectionString);
        return (factory, await BookingSpa.Create(db, factory));
    }

    [Fact]
    public async Task A_paid_appointment_must_be_refunded_before_it_can_be_cancelled()
    {
        var (factory, spa) = await NewSpa();
        await using var _f = factory;
        var appointment = await spa.Booked(At(10));
        var sale = await spa.Sale(Till.ServiceItem(spa.Ids.Service, appointment));
        await spa.Paid(sale);

        var paid = await spa.Read(appointment);
        var refused = await spa.SetStatus(appointment, "Cancelled");
        (await spa.Client.PostAsync($"/api/transactions/{sale}/refund", null)).EnsureSuccessStatusCode();
        var allowed = await spa.SetStatus(appointment, "Cancelled");

        Assert.True(paid.GetProperty("isPaid").GetBoolean());
        await Refused(refused, HttpStatusCode.UnprocessableEntity, "appointment.paid");
        Assert.Equal(HttpStatusCode.NoContent, allowed.StatusCode);
    }

    [Theory]
    [InlineData("therapist")]
    [InlineData("service")]
    [InlineData("room-status")]
    [InlineData("qualification")]
    [InlineData("room-support")]
    [InlineData("hours")]
    [InlineData("break")]
    public async Task A_change_that_would_strand_an_upcoming_booking_is_refused(string change)
    {
        var (factory, spa) = await NewSpa();
        await using var _f = factory;
        var appointment = await spa.Booked(At(10));
        var client = spa.Client;
        var ids = spa.Ids;
        var everyDay = Enumerable.Range(0, 7);

        Task<HttpResponseMessage> Apply() => change switch
        {
            "therapist" => client.PutAsJsonAsync($"/api/therapists/{ids.Therapist}",
                new { firstName = "Hina", lastName = "K", phone = "1", isActive = false }),
            "service" => client.PutAsJsonAsync($"/api/services/{ids.Service}", new
            {
                categoryId = ids.Category, requiredRoomTypeId = ids.RoomType, name = "Swedish", description = "",
                durationMinutes = 60, price = 1500.50m, isActive = false,
            }),
            "room-status" => client.PatchAsJsonAsync($"/api/rooms/{ids.Room}/status", new { status = "Maintenance" }),
            "qualification" => client.PutAsJsonAsync($"/api/therapists/{ids.Therapist}/services", new { serviceIds = Array.Empty<int>() }),
            "room-support" => client.PutAsJsonAsync($"/api/rooms/{ids.Room}/services", new { serviceIds = Array.Empty<int>() }),
            "hours" => client.PutAsJsonAsync($"/api/therapists/{ids.Therapist}/schedule", new
            {
                shifts = everyDay.Select(d => new { dayOfWeek = d, start = "12:00:00", end = "17:00:00" }),
                breaks = Array.Empty<object>(),
            }),
            _ => client.PutAsJsonAsync($"/api/therapists/{ids.Therapist}/schedule", new
            {
                shifts = everyDay.Select(d => new { dayOfWeek = d, start = "09:00:00", end = "17:00:00" }),
                breaks = everyDay.Select(d => new { dayOfWeek = d, start = "10:30:00", end = "11:30:00" }),
            }),
        };

        var refused = await Apply();
        (await client.DeleteAsync($"/api/appointments/{appointment}")).EnsureSuccessStatusCode();
        var allowed = await Apply();

        await Refused(refused, HttpStatusCode.Conflict, "resource.has_bookings");
        Assert.True(allowed.IsSuccessStatusCode, await allowed.Content.ReadAsStringAsync());
    }

    [Theory]
    [InlineData("/api/appointments/availability?serviceId=1&date=0001-01-01")]
    [InlineData("/api/appointments/availability?serviceId=1&date=9999-12-31")]
    [InlineData("/api/appointments?from=0001-01-01&to=9999-12-31&page=2147483647&pageSize=2147483647")]
    [InlineData("/api/reports/revenue?from=9999-12-31&to=9999-12-31")]
    [InlineData("/api/reports/revenue?from=0001-01-01&to=0001-01-01&groupBy=month")]
    [InlineData("/api/guests?page=-5&pageSize=0&sort=;drop&dir=sideways&search=%25_%5B")]
    [InlineData("/api/search?q=%00")]
    public async Task Extreme_input_is_never_a_server_error(string path)
    {
        var (factory, spa) = await NewSpa();
        await using var _f = factory;

        var response = await spa.Client.GetAsync(path.Replace("serviceId=1", $"serviceId={spa.Ids.Service}"));

        Assert.True((int)response.StatusCode < 500, $"{response.StatusCode}: {await response.Content.ReadAsStringAsync()}");
    }

    [Fact]
    public async Task Api_responses_forbid_framing_scripts_and_caching()
    {
        var (factory, spa) = await NewSpa();
        await using var _f = factory;

        var response = await spa.Client.GetAsync("/api/guests");

        Assert.Equal("default-src 'none'; frame-ancestors 'none'", response.Headers.GetValues("Content-Security-Policy").Single());
        Assert.True(response.Headers.CacheControl?.NoStore);
    }

    /// <summary>The API's database login needs no more than this role grants.</summary>
    [Fact]
    public async Task The_application_role_can_use_the_data_but_not_change_the_schema_or_rewrite_the_audit_log()
    {
        await using var connection = new SqlConnection(db.ConnectionString);
        await connection.OpenAsync();
        await connection.ExecuteAsync("CREATE USER app_probe WITHOUT LOGIN; ALTER ROLE spaflow_api ADD MEMBER app_probe;");

        async Task<bool> Allowed(string sql)
        {
            try
            {
                await connection.ExecuteAsync($"EXECUTE AS USER = 'app_probe'; BEGIN TRY {sql}; REVERT; END TRY BEGIN CATCH REVERT; THROW; END CATCH");
                return true;
            }
            catch (SqlException)
            {
                return false;
            }
        }

        Assert.True(await Allowed("SELECT COUNT(*) FROM dbo.Guests"));
        Assert.True(await Allowed("EXEC dbo.usp_GetRevenueReport 1, '2026-01-01', '2026-01-02'"));
        Assert.True(await Allowed("UPDATE dbo.Guests SET Phone = Phone WHERE 1 = 0"));
        Assert.False(await Allowed("DELETE dbo.AuditLogs WHERE 1 = 0"));
        Assert.False(await Allowed("UPDATE dbo.AuditLogs SET Action = 'x' WHERE 1 = 0"));
        Assert.False(await Allowed("ALTER TABLE dbo.Guests ADD Probe INT"));
        Assert.False(await Allowed("DROP PROCEDURE dbo.usp_GetRevenueReport"));
    }

    [Fact]
    public async Task The_migrator_creates_a_limited_login_for_the_api_and_can_be_run_again()
    {
        var login = $"spaflow_test_{Guid.NewGuid():N}";
        await using var connection = new SqlConnection(db.ConnectionString);
        try
        {
            // A quote in the password must not end the SQL string.
            ApplicationLogin.Ensure(db.ConnectionString, login, "Aa1!'; DROP TABLE dbo.Guests;--");
            ApplicationLogin.Ensure(db.ConnectionString, login, "Another-Passw0rd-'quoted'");

            var roles = await connection.QueryAsync<string>(
                """
                SELECT r.name FROM sys.database_role_members m
                JOIN sys.database_principals r ON r.principal_id = m.role_principal_id
                JOIN sys.database_principals u ON u.principal_id = m.member_principal_id
                WHERE u.name = @login
                """, new { login });

            Assert.Equal(["spaflow_api"], roles);
            Assert.Equal(0, await connection.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM dbo.Guests WHERE 1 = 0"));
        }
        finally
        {
            // Generated above from a GUID; identifiers cannot be parameterized.
            await connection.ExecuteAsync(
                $"IF USER_ID('{login}') IS NOT NULL DROP USER [{login}]; IF SUSER_ID('{login}') IS NOT NULL DROP LOGIN [{login}];");
        }
    }
}
