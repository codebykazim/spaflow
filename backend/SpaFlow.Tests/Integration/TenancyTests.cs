using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using static SpaFlow.Tests.Integration.TestData;

namespace SpaFlow.Tests.Integration;

public class TenancyTests(TestDatabase db) : IClassFixture<TestDatabase>
{
    private sealed record UserDto(int Id, string Email, string Role, bool IsActive);
    private sealed record UserPage(UserDto[] Items, int TotalCount);
    private sealed record Created(UserDto User, string TemporaryPassword);

    /// <summary>Every tenant route that takes an ID. A new one without an entry here fails the test below.</summary>
    private static readonly string[] IdRoutes =
    [
        "PUT api/users/{id:int}", "PATCH api/users/{id:int}/status", "POST api/users/{id:int}/reset-password",
        "GET api/services/{id:int}", "PUT api/services/{id:int}", "DELETE api/services/{id:int}",
        "PUT api/services/{id:int}/therapists",
        "GET api/rooms/{id:int}", "PUT api/rooms/{id:int}", "DELETE api/rooms/{id:int}",
        "PATCH api/rooms/{id:int}/status", "PUT api/rooms/{id:int}/services",
        "GET api/therapists/{id:int}", "PUT api/therapists/{id:int}", "DELETE api/therapists/{id:int}",
        "PUT api/therapists/{id:int}/services", "GET api/therapists/{id:int}/schedule",
        "PUT api/therapists/{id:int}/schedule", "POST api/therapists/{id:int}/time-off",
        "DELETE api/therapists/{id:int}/time-off/{timeOffId:int}",
        "GET api/guests/{id:int}", "PUT api/guests/{id:int}", "DELETE api/guests/{id:int}",
        "GET api/guests/{id:int}/appointments", "GET api/therapists/{id:int}/appointments",
        "GET api/appointments/{id:int}", "PUT api/appointments/{id:int}", "DELETE api/appointments/{id:int}",
        "POST api/appointments/{id:int}/reschedule", "PATCH api/appointments/{id:int}/status",
        "PUT api/membership-plans/{id:int}", "PUT api/packages/{id:int}",
        "GET api/guests/{id:int}/memberships", "GET api/guests/{id:int}/packages",
        "GET api/transactions/{id:int}", "GET api/transactions/{id:int}/receipt", "POST api/transactions/{id:int}/pay",
        "POST api/transactions/{id:int}/cancel", "POST api/transactions/{id:int}/refund",
    ];

    /// <summary>A valid body for each write route, so that only ownership can cause the refusal.</summary>
    private static object? Body(string route, CatalogueIds own) => route switch
    {
        "PUT api/users/{id:int}" => new { firstName = "X", lastName = "Y", role = "Receptionist" },
        "PATCH api/users/{id:int}/status" => new { isActive = false },
        "PUT api/services/{id:int}" => Spa.Service(own.Category, own.RoomType, "Z"),
        "PUT api/services/{id:int}/therapists" => new { therapistIds = Array.Empty<int>() },
        "PUT api/rooms/{id:int}" => new { name = "Z", roomTypeId = own.RoomType, capacity = 1 },
        "PATCH api/rooms/{id:int}/status" => new { status = "Maintenance" },
        "PUT api/rooms/{id:int}/services" or "PUT api/therapists/{id:int}/services" => new { serviceIds = Array.Empty<int>() },
        "PUT api/therapists/{id:int}" => new { firstName = "X", lastName = "Y", phone = "1" },
        "PUT api/therapists/{id:int}/schedule" => new { shifts = Array.Empty<object>(), breaks = Array.Empty<object>() },
        "POST api/therapists/{id:int}/time-off" => new { startDate = "2027-01-01", endDate = "2027-01-02" },
        "PUT api/guests/{id:int}" => new { firstName = "X", lastName = "Y", phone = "1" },
        "PUT api/appointments/{id:int}" => new { notes = "x", rowVersion = "AAAAAAAAAAE=" },
        "POST api/appointments/{id:int}/reschedule" => new { therapistId = own.Therapist, roomId = own.Room, startUtc = BookingSpa.At(12), rowVersion = "AAAAAAAAAAE=" },
        "PATCH api/appointments/{id:int}/status" => new { status = "Confirmed", rowVersion = "AAAAAAAAAAE=" },
        "PUT api/membership-plans/{id:int}" => new { name = "Z", price = 1, durationDays = 1, serviceDiscountRate = 0 },
        "PUT api/packages/{id:int}" => new { name = "Z", serviceId = own.Service, sessionCount = 1, price = 1, validityDays = 1 },
        "POST api/transactions/{id:int}/pay" => new { method = "Cash", amount = 1 },
        _ => null,
    };

    private async Task<(ApiFactory, HttpClient, Account)> SignedIn(string role)
    {
        var factory = new ApiFactory(db.ConnectionString);
        var account = await CreateUser(db, role, role == "SuperAdmin" ? null : await CreateTenant(db));
        var client = factory.CreateSecureClient();
        await SignIn(client, account);
        return (factory, client, account);
    }

    [Fact]
    public async Task Another_tenants_ids_are_not_found_on_every_id_route()
    {
        var (factory, client, admin) = await SignedIn("SpaAdmin");
        await using var _f = factory;
        var booking = await BookingSpa.Create(db, factory);
        var (victim, theirs, guest, victimAdmin) = (booking.Spa, booking.Ids, booking.Guest, booking.Spa.Account);
        var appointment = await booking.Booked(BookingSpa.At(10));
        var timeOff = await victim.Create($"/api/therapists/{theirs.Therapist}/time-off", new { startDate = "2027-06-01", endDate = "2027-06-02" });
        var plan = await victim.Create("/api/membership-plans", new { name = "Gold", price = 10, durationDays = 30, serviceDiscountRate = 0.1 });
        var package = await booking.Package(2);
        var sale = await booking.Sale(Till.ServiceItem(theirs.Service));
        var own = await new Spa(client, admin).Catalogue();
        var victimIds = new Dictionary<string, int>
        {
            ["users"] = victimAdmin.UserId, ["services"] = theirs.Service, ["rooms"] = theirs.Room,
            ["therapists"] = theirs.Therapist, ["guests"] = guest, ["appointments"] = appointment, ["membership-plans"] = plan, ["packages"] = package, ["transactions"] = sale,
        };

        var routes = factory.Services.GetRequiredService<EndpointDataSource>().Endpoints
            .OfType<RouteEndpoint>()
            .Where(e => e.RoutePattern.RawText!.Contains("{id") && !e.RoutePattern.RawText.StartsWith("api/platform"))
            .SelectMany(e => e.Metadata.GetMetadata<HttpMethodMetadata>()!.HttpMethods
                .Select(method => $"{method} {e.RoutePattern.RawText}"))
            .Order().ToArray();
        Assert.Equal(IdRoutes.Order(), routes);

        foreach (var route in IdRoutes)
        {
            var parts = route.Split(' ');
            var path = "/" + parts[1]
                .Replace("{id:int}", victimIds[parts[1].Split('/')[1]].ToString())
                .Replace("{timeOffId:int}", timeOff.ToString());
            var request = new HttpRequestMessage(new HttpMethod(parts[0]), path);
            if (Body(route, own) is { } body) request.Content = JsonContent.Create(body);
            request.Headers.Add("Idempotency-Key", "cross-tenant");
            var status = (await client.SendAsync(request)).StatusCode;
            Assert.True(status == HttpStatusCode.NotFound, $"{route} returned {status}");
        }

        // Nothing of theirs changed.
        Assert.Equal("Swedish", (await victim.Get($"/api/services/{theirs.Service}")).GetProperty("name").GetString());
    }

    [Fact]
    public async Task The_user_list_honours_the_page_in_the_query_string()
    {
        var (factory, client, admin) = await SignedIn("SpaAdmin");
        await using var _f = factory;
        await CreateUser(db, "Receptionist", admin.TenantId);

        var page = await client.GetFromJsonAsync<UserPage>("/api/users?page=2&pageSize=1");

        Assert.Equal(2, page!.TotalCount);
        Assert.NotEqual(admin.Email, Assert.Single(page.Items).Email);
    }

    [Fact]
    public async Task User_list_contains_only_the_callers_tenant()
    {
        var (factory, client, admin) = await SignedIn("SpaAdmin");
        await using var _f = factory;
        await CreateUser(db, "Receptionist", await CreateTenant(db));

        var page = await client.GetFromJsonAsync<UserPage>("/api/users");

        Assert.Equal(admin.Email, Assert.Single(page!.Items).Email);
        Assert.Equal(1, page.TotalCount);
    }

    [Theory]
    [InlineData("Receptionist", "/api/users")]
    [InlineData("Therapist", "/api/users")]
    [InlineData("Therapist", "/api/settings/tenant")]
    [InlineData("SpaAdmin", "/api/platform/tenants")]
    [InlineData("SuperAdmin", "/api/users")]
    [InlineData("SuperAdmin", "/api/settings/tenant")]
    public async Task Roles_are_enforced(string role, string path)
    {
        var (factory, client, _) = await SignedIn(role);
        await using var _f = factory;

        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync(path)).StatusCode);
    }

    [Theory]
    [InlineData("/api/users")]
    [InlineData("/api/platform/tenants")]
    [InlineData("/api/auth/me")]
    public async Task Anonymous_callers_are_rejected(string path)
    {
        await using var factory = new ApiFactory(db.ConnectionString);

        Assert.Equal(HttpStatusCode.Unauthorized, (await factory.CreateSecureClient().GetAsync(path)).StatusCode);
    }

    [Fact]
    public async Task Admin_creates_staff_in_their_own_tenant_but_never_a_super_admin()
    {
        var (factory, client, _) = await SignedIn("SpaAdmin");
        await using var _f = factory;
        var user = new { email = $"{Guid.NewGuid():N}@example.test", firstName = "A", lastName = "B", role = "Receptionist" };

        var created = await client.PostAsJsonAsync("/api/users", user);
        var body = (await created.Content.ReadFromJsonAsync<Created>())!;
        var duplicate = await client.PostAsJsonAsync("/api/users", user);
        var escalation = await client.PostAsJsonAsync("/api/users", user with { email = "x@example.test", role = "SuperAdmin" });
        var smuggled = await client.PostAsJsonAsync("/api/users",
            new { email = "y@example.test", firstName = "A", lastName = "B", role = "Receptionist", tenantId = 1 });
        var login = await Login(factory.CreateSecureClient(), user.email, body.TemporaryPassword);

        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, escalation.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, smuggled.StatusCode);
        Assert.True((await login.Content.ReadFromJsonAsync<Session>())!.User.MustChangePassword);
    }

    [Fact]
    public async Task Admin_cannot_change_their_own_role_or_status()
    {
        var (factory, client, admin) = await SignedIn("SpaAdmin");
        await using var _f = factory;

        var status = await client.PatchAsJsonAsync($"/api/users/{admin.UserId}/status", new { isActive = false });
        var role = await client.PutAsJsonAsync($"/api/users/{admin.UserId}",
            new { firstName = "A", lastName = "B", role = "Receptionist" });

        Assert.Equal(HttpStatusCode.UnprocessableEntity, status.StatusCode);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, role.StatusCode);
    }

    [Fact]
    public async Task Deactivating_a_user_ends_their_session()
    {
        var (factory, client, admin) = await SignedIn("SpaAdmin");
        await using var _f = factory;
        var staff = await CreateUser(db, "Receptionist", admin.TenantId);
        var staffClient = factory.CreateSecureClient();
        await SignIn(staffClient, staff);

        var response = await client.PatchAsJsonAsync($"/api/users/{staff.UserId}/status", new { isActive = false });

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await staffClient.GetAsync("/api/auth/me")).StatusCode);
    }

    [Fact]
    public async Task Super_admin_creates_a_tenant_with_its_first_admin()
    {
        var (factory, client, _) = await SignedIn("SuperAdmin");
        await using var _f = factory;
        var request = new
        {
            name = "Lotus Spa", slug = $"lotus-{Guid.NewGuid():N}", timeZoneId = "Asia/Karachi", currencyCode = "PKR",
            adminEmail = $"{Guid.NewGuid():N}@example.test", adminFirstName = "Sara", adminLastName = "Khan",
        };

        var response = await client.PostAsJsonAsync("/api/platform/tenants", request);
        var badZone = await client.PostAsJsonAsync("/api/platform/tenants",
            request with { slug = "other", adminEmail = "z@example.test", timeZoneId = "Mars/Base" });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Contains("temporaryPassword", await response.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.BadRequest, badZone.StatusCode);
    }

    [Fact]
    public async Task Admin_updates_their_own_tenant_settings()
    {
        var (factory, client, _) = await SignedIn("SpaAdmin");
        await using var _f = factory;
        var settings = new { name = "Renamed", timeZoneId = "Europe/London", currencyCode = "GBP", taxRate = 0.2m, maxStaffDiscountRate = 0.1m };

        var updated = await client.PutAsJsonAsync("/api/settings/tenant", settings);
        var invalid = await client.PutAsJsonAsync("/api/settings/tenant", settings with { taxRate = 2m });
        var read = await client.GetStringAsync("/api/settings/tenant");

        Assert.Equal(HttpStatusCode.NoContent, updated.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        Assert.Contains("Renamed", read);
    }
}
