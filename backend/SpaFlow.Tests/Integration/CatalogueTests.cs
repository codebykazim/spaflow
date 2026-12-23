using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using static SpaFlow.Tests.Integration.TestData;

namespace SpaFlow.Tests.Integration;

public class CatalogueTests(TestDatabase db) : IClassFixture<TestDatabase>
{
    private async Task<Spa> NewSpa(ApiFactory factory, string role = "SpaAdmin")
    {
        var account = await CreateUser(db, role, await CreateTenant(db));
        var client = factory.CreateSecureClient();
        await SignIn(client, account);
        return new Spa(client, account);
    }

    [Fact]
    public async Task A_service_room_and_therapist_can_be_set_up_and_linked()
    {
        await using var factory = new ApiFactory(db.ConnectionString);
        var spa = await NewSpa(factory);
        var ids = await spa.Catalogue();

        var links = await spa.Client.PutAsJsonAsync($"/api/therapists/{ids.Therapist}/services", new { serviceIds = new[] { ids.Service } });
        var roomLinks = await spa.Client.PutAsJsonAsync($"/api/rooms/{ids.Room}/services", new { serviceIds = new[] { ids.Service } });
        var service = await spa.Get($"/api/services/{ids.Service}");
        var room = await spa.Get($"/api/rooms/{ids.Room}");

        Assert.Equal(HttpStatusCode.NoContent, links.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, roomLinks.StatusCode);
        Assert.Equal(ids.Therapist, service.GetProperty("therapistIds")[0].GetInt32());
        Assert.Equal(1500.50m, service.GetProperty("price").GetDecimal());
        Assert.Equal(ids.Service, room.GetProperty("serviceIds")[0].GetInt32());
    }

    [Fact]
    public async Task References_to_another_spas_items_are_refused()
    {
        await using var factory = new ApiFactory(db.ConnectionString);
        var mine = await NewSpa(factory);
        var theirs = await NewSpa(factory);
        var own = await mine.Catalogue();
        var other = await theirs.Catalogue();

        var responses = new[]
        {
            await mine.Client.PutAsJsonAsync($"/api/therapists/{own.Therapist}/services", new { serviceIds = new[] { other.Service } }),
            await mine.Client.PutAsJsonAsync($"/api/rooms/{own.Room}/services", new { serviceIds = new[] { other.Service } }),
            await mine.Client.PutAsJsonAsync($"/api/services/{own.Service}/therapists", new { therapistIds = new[] { other.Therapist } }),
            await mine.Client.PostAsJsonAsync("/api/rooms", new { name = "X", roomTypeId = other.RoomType, capacity = 1 }),
            await mine.Client.PostAsJsonAsync("/api/services", Spa.Service(other.Category, own.RoomType, "Y")),
            await mine.Client.PostAsJsonAsync("/api/therapists",
                new { firstName = "A", lastName = "B", phone = "1", userId = theirs.Account.UserId }),
        };

        Assert.All(responses, r => Assert.Equal(HttpStatusCode.UnprocessableEntity, r.StatusCode));
    }

    [Fact]
    public async Task Deleted_items_disappear_and_free_their_name()
    {
        await using var factory = new ApiFactory(db.ConnectionString);
        var spa = await NewSpa(factory);
        var ids = await spa.Catalogue();

        var deleted = await spa.Client.DeleteAsync($"/api/rooms/{ids.Room}");

        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await spa.Client.GetAsync($"/api/rooms/{ids.Room}")).StatusCode);
        Assert.Equal(0, (await spa.Get("/api/rooms")).GetProperty("totalCount").GetInt32());
        await spa.Create("/api/rooms", new { name = "Room 1", roomTypeId = ids.RoomType, capacity = 1 });
    }

    [Fact]
    public async Task Guests_are_searched_and_paged_with_wildcards_taken_literally()
    {
        await using var factory = new ApiFactory(db.ConnectionString);
        var spa = await NewSpa(factory, "Receptionist");
        foreach (var name in new[] { "Amna", "Bilal", "Carla" })
            await spa.Create("/api/guests", new { firstName = name, lastName = "Shah", phone = $"0300-{name}" });

        var page = await spa.Get("/api/guests?page=2&pageSize=2&sort=name");
        var found = await spa.Get("/api/guests?search=bil");
        var wildcard = await spa.Get("/api/guests?search=%25");

        Assert.Equal(3, page.GetProperty("totalCount").GetInt32());
        Assert.Equal("Carla", page.GetProperty("items")[0].GetProperty("firstName").GetString());
        Assert.Equal("Bilal", Assert.Single(found.GetProperty("items").EnumerateArray()).GetProperty("firstName").GetString());
        Assert.Equal(0, wildcard.GetProperty("totalCount").GetInt32());
    }

    [Fact]
    public async Task Guest_input_is_validated_and_email_is_unique_within_a_spa()
    {
        await using var factory = new ApiFactory(db.ConnectionString);
        var spa = await NewSpa(factory);
        var other = await NewSpa(factory);
        var guest = new { firstName = "Zoya", lastName = "Ali", phone = "123", email = "zoya@example.test", dateOfBirth = "1990-04-01" };
        var id = await spa.Create("/api/guests", guest);

        var duplicate = await spa.Client.PostAsJsonAsync("/api/guests", guest);
        var future = await spa.Client.PostAsJsonAsync("/api/guests", guest with { email = "b@example.test", dateOfBirth = "2999-01-01" });
        var blank = await spa.Client.PostAsJsonAsync("/api/guests", new { firstName = "", lastName = "Ali", phone = "" });
        await other.Create("/api/guests", guest);
        var read = await spa.Get($"/api/guests/{id}");

        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, future.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, blank.StatusCode);
        Assert.Equal("1990-04-01", read.GetProperty("dateOfBirth").GetString());
    }

    [Fact]
    public async Task Weekly_hours_and_time_off_round_trip()
    {
        await using var factory = new ApiFactory(db.ConnectionString);
        var spa = await NewSpa(factory);
        var ids = await spa.Catalogue();
        var path = $"/api/therapists/{ids.Therapist}";

        var saved = await spa.Client.PutAsJsonAsync($"{path}/schedule", new
        {
            shifts = new[] { new { dayOfWeek = 1, start = "09:00:00", end = "17:00:00" } },
            breaks = new[] { new { dayOfWeek = 1, start = "13:00:00", end = "14:00:00" } },
        });
        var overlap = await spa.Client.PutAsJsonAsync($"{path}/schedule", new
        {
            shifts = new[] { new { dayOfWeek = 1, start = "09:00:00", end = "12:00:00" }, new { dayOfWeek = 1, start = "11:00:00", end = "14:00:00" } },
            breaks = Array.Empty<object>(),
        });
        var off = await spa.Create($"{path}/time-off", new { startDate = "2027-01-04", endDate = "2027-01-06", reason = "Leave" });
        var schedule = await spa.Get($"{path}/schedule");
        var removed = await spa.Client.DeleteAsync($"{path}/time-off/{off}");

        Assert.Equal(HttpStatusCode.NoContent, saved.StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, overlap.StatusCode);
        Assert.Equal("09:00:00", schedule.GetProperty("shifts")[0].GetProperty("start").GetString());
        Assert.Equal(1, schedule.GetProperty("breaks").GetArrayLength());
        Assert.Equal("2027-01-06", schedule.GetProperty("timeOff")[0].GetProperty("endDate").GetString());
        Assert.Equal(HttpStatusCode.NoContent, removed.StatusCode);
    }

    [Fact]
    public async Task A_therapist_sees_only_their_own_profile()
    {
        await using var factory = new ApiFactory(db.ConnectionString);
        var admin = await NewSpa(factory);
        var login = await CreateUser(db, "Therapist", admin.Account.TenantId);
        var mine = await admin.Create("/api/therapists", new { firstName = "Me", lastName = "T", phone = "1", userId = login.UserId });
        var colleague = await admin.Create("/api/therapists", new { firstName = "Other", lastName = "T", phone = "2" });
        var client = factory.CreateSecureClient();
        await SignIn(client, login);

        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync($"/api/therapists/{mine}")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync($"/api/therapists/{mine}/schedule")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/api/therapists/{colleague}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/api/therapists/{colleague}/schedule")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/therapists")).StatusCode);
    }

    [Theory]
    [InlineData("Receptionist", "/api/services")]
    [InlineData("Receptionist", "/api/rooms")]
    [InlineData("Receptionist", "/api/therapists")]
    [InlineData("Therapist", "/api/guests")]
    public async Task Only_admins_may_change_the_catalogue_and_therapists_have_no_guest_access(string role, string path)
    {
        await using var factory = new ApiFactory(db.ConnectionString);
        var spa = await NewSpa(factory, role);

        Assert.Equal(HttpStatusCode.Forbidden, (await spa.Client.PostAsJsonAsync(path, new { })).StatusCode);
    }
}

internal sealed record CatalogueIds(int Category, int RoomType, int Service, int Room, int Therapist);

internal sealed record Spa(HttpClient Client, Account Account)
{
    public static object Service(int categoryId, int requiredRoomTypeId, string name) =>
        new { categoryId, requiredRoomTypeId, name, description = "", durationMinutes = 60, price = 1500.50m };

    public async Task<int> Create(string path, object body)
    {
        var response = await Client.PostAsJsonAsync(path, body);
        Assert.True(response.StatusCode == HttpStatusCode.Created, $"{path}: {await response.Content.ReadAsStringAsync()}");
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32();
    }

    public Task<JsonElement> Get(string path) => Client.GetFromJsonAsync<JsonElement>(path);

    public async Task<CatalogueIds> Catalogue()
    {
        var category = await Create("/api/service-categories", new { name = "Massage" });
        var roomType = await Create("/api/room-types", new { name = "Treatment" });
        var service = await Create("/api/services", Service(category, roomType, "Swedish"));
        var room = await Create("/api/rooms", new { name = "Room 1", roomTypeId = roomType, capacity = 1 });
        var therapist = await Create("/api/therapists", new { firstName = "Hina", lastName = "K", phone = "1" });
        return new CatalogueIds(category, roomType, service, room, therapist);
    }
}
