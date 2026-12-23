using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Dapper;
using Microsoft.Data.SqlClient;
using static SpaFlow.Tests.Integration.BookingSpa;
using static SpaFlow.Tests.Integration.TestData;

namespace SpaFlow.Tests.Integration;

/// <summary>Every expected figure below is worked out by hand from the rows inserted here.</summary>
public class InsightTests(TestDatabase db) : IClassFixture<TestDatabase>
{
    private const string Range = "from=2026-11-01&to=2026-11-30";

    private sealed class Data(SqlConnection connection, BookingSpa spa, int therapist2, int service2)
    {
        public async Task Appointment(string date, int therapist, int service, string status, decimal price, DateTime? startUtc = null)
        {
            var start = startUtc ?? DateTime.Parse(date).AddHours(5);
            await connection.ExecuteAsync(
                """
                INSERT dbo.Appointments (TenantId, GuestId, ServiceId, TherapistId, RoomId, BusinessDate, StartUtc, EndUtc, Status, Price, CreatedByUserId)
                VALUES (@TenantId, @guest, @service, @therapist, @room, @date, @start, DATEADD(HOUR, 1, @start), @status, @price, @UserId)
                """,
                new
                {
                    spa.Spa.Account.TenantId, spa.Spa.Account.UserId, guest = spa.Guest, room = spa.Ids.Room,
                    service = service == 1 ? spa.Ids.Service : service2, therapist = therapist == 1 ? spa.Ids.Therapist : therapist2,
                    date, start, status, price,
                });
        }

        public Task Payment(string date, string method, decimal amount) => connection.ExecuteAsync(
            """
            INSERT dbo.Transactions (TenantId, ReceiptNumber, Status, Subtotal, DiscountTotal, TaxRate, TaxTotal, Total, BusinessDate, CreatedByUserId)
            VALUES (@TenantId, @number, 'Paid', 0, 0, 0, 0, 0, @date, @UserId);
            INSERT dbo.Payments (TenantId, TransactionId, Method, Amount, BusinessDate, PaidAtUtc, ReceivedByUserId)
            VALUES (@TenantId, SCOPE_IDENTITY(), @method, @amount, @date, SYSUTCDATETIME(), @UserId);
            """,
            new { spa.Spa.Account.TenantId, spa.Spa.Account.UserId, number = Guid.NewGuid().ToString("N")[..12], date, method, amount });
    }

    private async Task<(ApiFactory, BookingSpa, Data, SqlConnection)> NewSpa()
    {
        var factory = new ApiFactory(db.ConnectionString);
        var spa = await BookingSpa.Create(db, factory);
        var (therapist2, _) = await spa.AddSecondTherapistAndRoom();
        var service2 = await spa.Spa.Create("/api/services", Spa.Service(spa.Ids.Category, spa.Ids.RoomType, "Facial"));
        var connection = new SqlConnection(db.ConnectionString);
        return (factory, spa, new Data(connection, spa, therapist2, service2), connection);
    }

    private static async Task Seed(Data data)
    {
        await data.Appointment("2026-11-02", 1, 1, "Completed", 1000);
        await data.Appointment("2026-11-02", 2, 2, "Completed", 500);
        await data.Appointment("2026-11-03", 1, 1, "Cancelled", 1000);
        await data.Appointment("2026-11-15", 1, 1, "Completed", 1000);
        await data.Appointment("2026-11-16", 2, 2, "NoShow", 500);
        await data.Appointment("2026-10-31", 1, 1, "Completed", 999);
        await data.Payment("2026-11-02", "Cash", 1500);
        await data.Payment("2026-11-15", "Card", 1000);
        await data.Payment("2026-11-16", "Card", -1000);
        await data.Payment("2026-10-31", "Cash", 999);
    }

    [Fact]
    public async Task Reports_match_the_seeded_figures()
    {
        var (factory, spa, data, connection) = await NewSpa();
        await using var _f = factory;
        await using var _c = connection;
        await Seed(data);

        var daily = await spa.Spa.Get($"/api/reports/revenue?{Range}&groupBy=day");
        var monthly = await spa.Spa.Get($"/api/reports/revenue?from=2026-10-01&to=2026-11-30&groupBy=month");
        var methods = await spa.Spa.Get($"/api/reports/revenue-by-method?{Range}");
        var stats = await spa.Spa.Get($"/api/reports/appointments?{Range}");
        var services = await spa.Spa.Get($"/api/reports/popular-services?{Range}");
        var therapists = await spa.Spa.Get($"/api/reports/therapist-performance?{Range}");

        Assert.Equal(30, daily.GetArrayLength());
        Assert.Equal(1500m, daily.EnumerateArray().Sum(d => d.GetProperty("amount").GetDecimal()));
        Assert.Equal(("2026-11-16", -1000m), (daily[15].GetProperty("period").GetString(), daily[15].GetProperty("amount").GetDecimal()));
        Assert.Equal([999m, 1500m], monthly.EnumerateArray().Select(m => m.GetProperty("amount").GetDecimal()));
        Assert.Equal(["Cash:1500", "Card:0"], methods.EnumerateArray().Select(m => $"{m.GetProperty("method").GetString()}:{m.GetProperty("amount").GetDecimal():0}"));
        Assert.Equal((5, 3, 1, 1, 0.2m), (stats.GetProperty("total").GetInt32(), stats.GetProperty("completed").GetInt32(),
            stats.GetProperty("cancelled").GetInt32(), stats.GetProperty("noShow").GetInt32(), stats.GetProperty("cancellationRate").GetDecimal()));
        Assert.Equal(["Swedish:2", "Facial:1"], services.EnumerateArray().Select(s => $"{s.GetProperty("name").GetString()}:{s.GetProperty("bookings").GetInt32()}"));
        Assert.Equal(["Hina K:2:120:2000", "Second T:1:60:500"], therapists.EnumerateArray().Select(t =>
            $"{t.GetProperty("name").GetString()}:{t.GetProperty("completed").GetInt32()}:{t.GetProperty("minutes").GetInt32()}:{t.GetProperty("value").GetDecimal():0}"));
    }

    [Fact]
    public async Task The_dashboard_counts_today_and_hides_money_from_therapists()
    {
        var (factory, spa, data, connection) = await NewSpa();
        await using var _f = factory;
        await using var _c = connection;
        var today = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(5)).ToString("yyyy-MM-dd");
        var tomorrow = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(29)).ToString("yyyy-MM-dd");
        await data.Appointment(today, 1, 1, "InProgress", 1000, DateTime.UtcNow.AddMinutes(-30));
        await data.Appointment(tomorrow, 2, 1, "Confirmed", 1000, DateTime.UtcNow.AddDays(1));
        await data.Payment(today, "Cash", 200);
        var login = await CreateUser(db, "Therapist", spa.Spa.Account.TenantId);
        await connection.ExecuteAsync("UPDATE dbo.Therapists SET UserId = @UserId WHERE Id = @id", new { login.UserId, id = spa.Ids.Therapist });
        var therapist = factory.CreateSecureClient();
        await SignIn(therapist, login);

        var admin = await spa.Spa.Get("/api/dashboard");
        var own = await therapist.GetFromJsonAsync<JsonElement>("/api/dashboard");

        Assert.Equal(1, admin.GetProperty("todayAppointments").GetInt32());
        Assert.Equal(200m, admin.GetProperty("todayRevenue").GetDecimal());
        Assert.Equal(200m, admin.GetProperty("monthRevenue").GetDecimal());
        Assert.Equal(1, admin.GetProperty("totalGuests").GetInt32());
        Assert.Equal((1, 2), (admin.GetProperty("occupiedRooms").GetInt32(), admin.GetProperty("totalRooms").GetInt32()));
        Assert.Equal(1, admin.GetProperty("upcoming").GetArrayLength());
        Assert.Equal(JsonValueKind.Null, own.GetProperty("todayRevenue").ValueKind);
        Assert.Equal(JsonValueKind.Null, own.GetProperty("totalGuests").ValueKind);
        Assert.Equal(1, own.GetProperty("todayAppointments").GetInt32());
        Assert.Equal(0, own.GetProperty("upcoming").GetArrayLength());
    }

    [Theory]
    [InlineData("Receptionist", "/api/reports/revenue?from=2026-11-01&to=2026-11-30", HttpStatusCode.Forbidden)]
    [InlineData("Therapist", "/api/search?q=a", HttpStatusCode.Forbidden)]
    [InlineData("SpaAdmin", "/api/reports/revenue?from=2026-11-30&to=2026-11-01", HttpStatusCode.UnprocessableEntity)]
    [InlineData("SpaAdmin", "/api/reports/revenue?from=2020-01-01&to=2026-11-01", HttpStatusCode.UnprocessableEntity)]
    public async Task Reports_are_for_admins_over_a_sensible_range(string role, string path, HttpStatusCode expected)
    {
        await using var factory = new ApiFactory(db.ConnectionString);
        var client = factory.CreateSecureClient();
        await SignIn(client, await CreateUser(db, role, await CreateTenant(db)));

        Assert.Equal(expected, (await client.GetAsync(path)).StatusCode);
    }

    [Fact]
    public async Task Search_finds_only_this_spas_records()
    {
        var (factory, spa, _, connection) = await NewSpa();
        await using var _f = factory;
        await using var _c = connection;
        var other = await BookingSpa.Create(db, factory);

        var mine = await spa.Spa.Get("/api/search?q=amna");
        var theirs = await other.Spa.Get("/api/search?q=facial");

        Assert.Equal(spa.Guest, Assert.Single(mine.GetProperty("guests").EnumerateArray()).GetProperty("id").GetInt32());
        Assert.Equal(0, theirs.GetProperty("services").GetArrayLength());
    }

    [Fact]
    public async Task Booking_changes_appear_as_unread_notifications_until_seen()
    {
        var (factory, spa, _, connection) = await NewSpa();
        await using var _f = factory;
        await using var _c = connection;
        var other = await BookingSpa.Create(db, factory);
        var id = await spa.Booked(At(10));
        await spa.Client.DeleteAsync($"/api/appointments/{id}");

        var before = await spa.Spa.Get("/api/notifications");
        await spa.Client.PostAsJsonAsync("/api/notifications/read", new { upToId = before.GetProperty("items")[0].GetProperty("id").GetInt64() });
        var after = await spa.Spa.Get("/api/notifications");

        Assert.Equal(2, before.GetProperty("unread").GetInt32());
        Assert.Equal("cancelled", before.GetProperty("items")[0].GetProperty("kind").GetString());
        Assert.Equal(0, after.GetProperty("unread").GetInt32());
        Assert.Equal(0, (await other.Spa.Get("/api/notifications")).GetProperty("items").GetArrayLength());
    }
}
