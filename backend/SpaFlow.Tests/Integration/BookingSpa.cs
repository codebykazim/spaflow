using System.Net.Http.Json;
using System.Text.Json;
using static SpaFlow.Tests.Integration.TestData;

namespace SpaFlow.Tests.Integration;

/// <summary>A spa in Asia/Karachi (UTC+5) ready to take bookings 09:00 to 17:00 every day.</summary>
internal sealed record BookingSpa(Spa Spa, CatalogueIds Ids, int Guest)
{
    public static readonly DateOnly Date = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(10);

    public HttpClient Client => Spa.Client;

    /// <summary>An instant on the booking date, given in the spa's local time.</summary>
    public static DateTime At(int hour, int minute = 0, int addDays = 0) =>
        Date.AddDays(addDays).ToDateTime(new TimeOnly(hour, minute), DateTimeKind.Utc).AddHours(-5);

    public static async Task<BookingSpa> Create(TestDatabase db, ApiFactory factory)
    {
        var account = await CreateUser(db, "SpaAdmin", await CreateTenant(db));
        var client = factory.CreateSecureClient();
        await SignIn(client, account);
        var spa = new Spa(client, account);
        var ids = await spa.Catalogue();
        await MakeBookable(spa, ids.Service, ids.Therapist, ids.Room);
        var guest = await spa.Create("/api/guests", new { firstName = "Amna", lastName = "Shah", phone = "1" });
        return new BookingSpa(spa, ids, guest);
    }

    private static async Task MakeBookable(Spa spa, int service, int therapist, int room)
    {
        (await spa.Client.PutAsJsonAsync($"/api/therapists/{therapist}/services", new { serviceIds = new[] { service } })).EnsureSuccessStatusCode();
        (await spa.Client.PutAsJsonAsync($"/api/rooms/{room}/services", new { serviceIds = new[] { service } })).EnsureSuccessStatusCode();
        var shifts = Enumerable.Range(0, 7).Select(day => new { dayOfWeek = day, start = "09:00:00", end = "17:00:00" });
        (await spa.Client.PutAsJsonAsync($"/api/therapists/{therapist}/schedule", new { shifts, breaks = Array.Empty<object>() })).EnsureSuccessStatusCode();
    }

    public async Task<(int Therapist, int Room)> AddSecondTherapistAndRoom()
    {
        var therapist = await Spa.Create("/api/therapists", new { firstName = "Second", lastName = "T", phone = "2" });
        var room = await Spa.Create("/api/rooms", new { name = "Room 2", roomTypeId = Ids.RoomType, capacity = 1 });
        (await Client.PutAsJsonAsync($"/api/therapists/{therapist}/services", new { serviceIds = new[] { Ids.Service } })).EnsureSuccessStatusCode();
        (await Client.PutAsJsonAsync($"/api/rooms/{room}/services", new { serviceIds = new[] { Ids.Service } })).EnsureSuccessStatusCode();
        var shifts = Enumerable.Range(0, 7).Select(day => new { dayOfWeek = day, start = "09:00:00", end = "17:00:00" });
        (await Client.PutAsJsonAsync($"/api/therapists/{therapist}/schedule", new { shifts, breaks = Array.Empty<object>() })).EnsureSuccessStatusCode();
        return (therapist, room);
    }

    public object Request(DateTime startUtc, int? therapist = null, int? room = null, int? guest = null) => new
    {
        guestId = guest ?? Guest, serviceId = Ids.Service, therapistId = therapist ?? Ids.Therapist,
        roomId = room ?? Ids.Room, startUtc,
    };

    public Task<HttpResponseMessage> Book(DateTime startUtc, int? therapist = null, int? room = null) =>
        Client.PostAsJsonAsync("/api/appointments", Request(startUtc, therapist, room));

    public Task<int> Booked(DateTime startUtc) => Spa.Create("/api/appointments", Request(startUtc));

    public Task<JsonElement> Read(int id) => Spa.Get($"/api/appointments/{id}");

    /// <summary>Puts a booked appointment on today, as if the day had arrived.</summary>
    public async Task ArriveFor(TestDatabase db, int id)
    {
        await using var connection = new Microsoft.Data.SqlClient.SqlConnection(db.ConnectionString);
        await Dapper.SqlMapper.ExecuteAsync(connection,
            "UPDATE dbo.Appointments SET BusinessDate = CAST(DATEADD(HOUR, 5, SYSUTCDATETIME()) AS DATE) WHERE Id = @id", new { id });
    }

    public async Task<HttpResponseMessage> SetStatus(int id, string status, HttpClient? client = null)
    {
        var version = (await Read(id)).GetProperty("rowVersion").GetString();
        return await (client ?? Client).PatchAsJsonAsync($"/api/appointments/{id}/status", new { status, rowVersion = version });
    }
}
