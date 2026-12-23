using System.Net;
using System.Net.Http.Json;
using Dapper;
using Microsoft.Data.SqlClient;
using static SpaFlow.Tests.Integration.BookingSpa;
using static SpaFlow.Tests.Integration.TestData;

namespace SpaFlow.Tests.Integration;

public class AppointmentTests(TestDatabase db) : IClassFixture<TestDatabase>
{
    private static async Task Refused(HttpResponseMessage response, HttpStatusCode status, string code)
    {
        var text = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == status && text.Contains($"\"{code}\""), $"{response.StatusCode}: {text}");
    }

    [Fact]
    public async Task Booking_sets_the_end_price_date_and_local_times_on_the_server()
    {
        await using var factory = new ApiFactory(db.ConnectionString);
        var spa = await BookingSpa.Create(db, factory);

        var appointment = await spa.Read(await spa.Booked(At(10)));

        Assert.Equal("Pending", appointment.GetProperty("status").GetString());
        Assert.Equal(1500.50m, appointment.GetProperty("price").GetDecimal());
        Assert.Equal(At(11), appointment.GetProperty("endUtc").GetDateTime());
        Assert.Equal(Date.ToString("yyyy-MM-dd"), appointment.GetProperty("date").GetString());
        Assert.Equal("10:00:00", appointment.GetProperty("startTime").GetString());
        Assert.Equal("Amna Shah", appointment.GetProperty("guestName").GetString());
    }

    [Fact]
    public async Task A_therapist_or_room_cannot_be_double_booked_but_back_to_back_is_fine()
    {
        await using var factory = new ApiFactory(db.ConnectionString);
        var spa = await BookingSpa.Create(db, factory);
        var (therapist, room) = await spa.AddSecondTherapistAndRoom();
        await spa.Booked(At(10));

        await Refused(await spa.Book(At(10, 30), room: room), HttpStatusCode.Conflict, "appointment.therapist_conflict");
        await Refused(await spa.Book(At(9, 30), therapist), HttpStatusCode.Conflict, "appointment.room_conflict");
        Assert.Equal(HttpStatusCode.Created, (await spa.Book(At(11))).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await spa.Book(At(9))).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await spa.Book(At(10), therapist, room)).StatusCode);
    }

    [Fact]
    public async Task Bookings_must_respect_time_qualification_room_hours_breaks_and_leave()
    {
        await using var factory = new ApiFactory(db.ConnectionString);
        var spa = await BookingSpa.Create(db, factory);
        var unqualified = await spa.Spa.Create("/api/therapists", new { firstName = "New", lastName = "T", phone = "3" });
        var plainRoom = await spa.Spa.Create("/api/rooms", new { name = "Plain", roomTypeId = spa.Ids.RoomType, capacity = 1 });

        await Refused(await spa.Book(At(10, addDays: -20)), HttpStatusCode.UnprocessableEntity, "appointment.in_past");
        await Refused(await spa.Book(At(10), unqualified), HttpStatusCode.UnprocessableEntity, "appointment.not_qualified");
        await Refused(await spa.Book(At(10), room: plainRoom), HttpStatusCode.UnprocessableEntity, "appointment.room_unsuitable");
        await Refused(await spa.Book(At(16, 30)), HttpStatusCode.UnprocessableEntity, "appointment.outside_hours");

        var shifts = Enumerable.Range(0, 7).Select(day => new { dayOfWeek = day, start = "09:00:00", end = "17:00:00" });
        var breaks = Enumerable.Range(0, 7).Select(day => new { dayOfWeek = day, start = "13:00:00", end = "14:00:00" });
        await spa.Client.PutAsJsonAsync($"/api/therapists/{spa.Ids.Therapist}/schedule", new { shifts, breaks });
        await Refused(await spa.Book(At(12, 30)), HttpStatusCode.UnprocessableEntity, "appointment.on_break");

        await spa.Spa.Create($"/api/therapists/{spa.Ids.Therapist}/time-off", new { startDate = Date.AddDays(1), endDate = Date.AddDays(1) });
        await Refused(await spa.Book(At(10, addDays: 1)), HttpStatusCode.UnprocessableEntity, "appointment.therapist_off");

        await spa.Client.PatchAsJsonAsync($"/api/rooms/{spa.Ids.Room}/status", new { status = "Maintenance" });
        await Refused(await spa.Book(At(10)), HttpStatusCode.UnprocessableEntity, "appointment.room_unsuitable");
    }

    [Theory]
    [InlineData("same therapist and room")]
    [InlineData("same therapist only")]
    [InlineData("same room only")]
    public async Task Parallel_requests_for_one_slot_give_exactly_one_booking(string shared)
    {
        await using var factory = new ApiFactory(db.ConnectionString);
        var spa = await BookingSpa.Create(db, factory);
        var (therapist, room) = await spa.AddSecondTherapistAndRoom();

        var responses = await Task.WhenAll(Enumerable.Range(0, 12).Select(i => spa.Book(
            At(10),
            shared == "same room only" && i % 2 == 1 ? therapist : null,
            shared == "same therapist only" && i % 2 == 1 ? room : null)));

        Assert.Equal(1, responses.Count(r => r.StatusCode == HttpStatusCode.Created));
        Assert.Equal(11, responses.Count(r => r.StatusCode == HttpStatusCode.Conflict));
    }

    [Fact]
    public async Task Cancelling_frees_the_slot_and_the_guest_overlap_is_only_a_warning()
    {
        await using var factory = new ApiFactory(db.ConnectionString);
        var spa = await BookingSpa.Create(db, factory);
        var (therapist, room) = await spa.AddSecondTherapistAndRoom();
        var first = await spa.Booked(At(10));

        var overlap = await spa.Book(At(10), therapist, room);
        var cancelled = await spa.Client.DeleteAsync($"/api/appointments/{first}");

        Assert.Contains("\"guestOverlap\":true", await overlap.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.NoContent, cancelled.StatusCode);
        Assert.Equal("Cancelled", (await spa.Read(first)).GetProperty("status").GetString());
        Assert.Equal(HttpStatusCode.Created, (await spa.Book(At(10))).StatusCode);
    }

    [Fact]
    public async Task Rescheduling_revalidates_and_refuses_a_stale_version()
    {
        await using var factory = new ApiFactory(db.ConnectionString);
        var spa = await BookingSpa.Create(db, factory);
        var id = await spa.Booked(At(10));
        await spa.Booked(At(14));
        var version = (await spa.Read(id)).GetProperty("rowVersion").GetString();
        object Move(DateTime start) => new { therapistId = spa.Ids.Therapist, roomId = spa.Ids.Room, startUtc = start, rowVersion = version };

        var clash = await spa.Client.PostAsJsonAsync($"/api/appointments/{id}/reschedule", Move(At(14, 30)));
        var moved = await spa.Client.PostAsJsonAsync($"/api/appointments/{id}/reschedule", Move(At(10, 30)));
        var stale = await spa.Client.PostAsJsonAsync($"/api/appointments/{id}/reschedule", Move(At(12)));

        await Refused(clash, HttpStatusCode.Conflict, "appointment.therapist_conflict");
        // Overlapping only itself is allowed.
        Assert.Equal(HttpStatusCode.NoContent, moved.StatusCode);
        await Refused(stale, HttpStatusCode.Conflict, "appointment.changed");
    }

    [Fact]
    public async Task Statuses_follow_the_rules_and_a_therapist_only_works_their_own()
    {
        await using var factory = new ApiFactory(db.ConnectionString);
        var spa = await BookingSpa.Create(db, factory);
        var login = await CreateUser(db, "Therapist", spa.Spa.Account.TenantId);
        await spa.Client.PutAsJsonAsync($"/api/therapists/{spa.Ids.Therapist}",
            new { firstName = "Hina", lastName = "K", phone = "1", userId = login.UserId });
        var therapist = factory.CreateSecureClient();
        await SignIn(therapist, login);
        var (other, room) = await spa.AddSecondTherapistAndRoom();
        var mine = await spa.Booked(At(10));
        var colleagues = await spa.Spa.Create("/api/appointments", spa.Request(At(12), other, room));

        await Refused(await spa.SetStatus(mine, "Completed"), HttpStatusCode.UnprocessableEntity, "appointment.invalid_status");
        await Refused(await spa.SetStatus(mine, "NoShow"), HttpStatusCode.UnprocessableEntity, "appointment.not_started");
        Assert.Equal(HttpStatusCode.NoContent, (await spa.SetStatus(mine, "Confirmed")).StatusCode);
        await Refused(await spa.SetStatus(mine, "Cancelled", therapist), HttpStatusCode.UnprocessableEntity, "appointment.not_allowed");
        await Refused(await spa.SetStatus(mine, "CheckedIn"), HttpStatusCode.UnprocessableEntity, "appointment.too_early");
        await spa.ArriveFor(db, mine);
        Assert.Equal(HttpStatusCode.NoContent, (await spa.SetStatus(mine, "CheckedIn")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await spa.SetStatus(mine, "InProgress", therapist)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await spa.SetStatus(mine, "Completed", therapist)).StatusCode);

        var list = await therapist.GetStringAsync($"/api/appointments?to={Date:yyyy-MM-dd}&therapistId={other}");
        Assert.Contains($"\"id\":{mine},", list);
        Assert.DoesNotContain($"\"id\":{colleagues},", list);
        Assert.Equal(HttpStatusCode.NotFound, (await therapist.GetAsync($"/api/appointments/{colleagues}")).StatusCode);
    }

    [Fact]
    public async Task Availability_lists_free_times_with_suitable_rooms()
    {
        await using var factory = new ApiFactory(db.ConnectionString);
        var spa = await BookingSpa.Create(db, factory);
        await spa.Booked(At(10));
        var path = $"/api/appointments/availability?serviceId={spa.Ids.Service}&date={Date:yyyy-MM-dd}";

        var slots = (await spa.Spa.Get(path)).EnumerateArray().ToList();
        var times = slots.Select(s => s.GetProperty("startTime").GetString()).ToList();

        Assert.Contains("09:00:00", times);
        Assert.Contains("11:00:00", times);
        Assert.DoesNotContain("09:15:00", times);
        Assert.DoesNotContain("10:30:00", times);
        Assert.Equal(spa.Ids.Room, slots[0].GetProperty("roomIds")[0].GetInt32());
    }

    [Fact]
    public async Task Items_with_upcoming_bookings_cannot_be_deleted_or_sent_on_leave()
    {
        await using var factory = new ApiFactory(db.ConnectionString);
        var spa = await BookingSpa.Create(db, factory);
        await spa.Booked(At(10));

        foreach (var path in new[]
        {
            $"/api/therapists/{spa.Ids.Therapist}", $"/api/rooms/{spa.Ids.Room}",
            $"/api/services/{spa.Ids.Service}", $"/api/guests/{spa.Guest}",
        })
            await Refused(await spa.Client.DeleteAsync(path), HttpStatusCode.Conflict, "resource.has_bookings");

        var leave = await spa.Client.PostAsJsonAsync($"/api/therapists/{spa.Ids.Therapist}/time-off", new { startDate = Date, endDate = Date });
        await Refused(leave, HttpStatusCode.Conflict, "resource.has_bookings");
    }

    [Fact]
    public async Task Another_spas_guest_or_room_cannot_be_booked()
    {
        await using var factory = new ApiFactory(db.ConnectionString);
        var mine = await BookingSpa.Create(db, factory);
        var theirs = await BookingSpa.Create(db, factory);

        var guest = await mine.Client.PostAsJsonAsync("/api/appointments", mine.Request(At(10), guest: theirs.Guest));
        var room = await mine.Book(At(10), room: theirs.Ids.Room);

        await Refused(guest, HttpStatusCode.UnprocessableEntity, "reference.invalid");
        await Refused(room, HttpStatusCode.UnprocessableEntity, "appointment.room_unsuitable");
        await using var connection = new SqlConnection(db.ConnectionString);
        Assert.Equal(0, await connection.ExecuteScalarAsync<int>(
            "SELECT COUNT(*) FROM dbo.Appointments WHERE TenantId = @TenantId", mine.Spa.Account));
    }
}
