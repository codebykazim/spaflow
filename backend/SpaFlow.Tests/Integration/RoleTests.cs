using System.Net;
using System.Text;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using static SpaFlow.Tests.Integration.TestData;

namespace SpaFlow.Tests.Integration;

/// <summary>
/// Who may call what, written down in one place. A route missing from the table, or one that lets in a role the table
/// does not, fails the test. S = Super Admin, A = Spa Admin, R = Receptionist, T = Therapist.
/// </summary>
public class RoleTests(TestDatabase db) : IClassFixture<TestDatabase>
{
    private static readonly Dictionary<string, string> Allowed = Read("""
        GET api/appointments ART
        POST api/appointments AR
        GET api/appointments/availability AR
        GET api/appointments/{id:int} ART
        PUT api/appointments/{id:int} AR
        DELETE api/appointments/{id:int} AR
        POST api/appointments/{id:int}/reschedule AR
        PATCH api/appointments/{id:int}/status ART
        GET api/dashboard ART
        GET api/guests AR
        POST api/guests AR
        GET api/guests/{id:int} AR
        PUT api/guests/{id:int} AR
        DELETE api/guests/{id:int} AR
        GET api/guests/{id:int}/appointments AR
        GET api/guests/{id:int}/memberships AR
        GET api/guests/{id:int}/packages AR
        GET api/membership-plans AR
        POST api/membership-plans A
        PUT api/membership-plans/{id:int} A
        GET api/notifications ART
        POST api/notifications/read ART
        GET api/packages AR
        POST api/packages A
        PUT api/packages/{id:int} A
        GET api/platform/statistics S
        GET api/platform/tenants S
        POST api/platform/tenants S
        GET api/platform/tenants/{id:int} S
        PATCH api/platform/tenants/{id:int}/status S
        GET api/reports/appointments A
        GET api/reports/popular-services A
        GET api/reports/revenue A
        GET api/reports/revenue-by-method A
        GET api/reports/therapist-performance A
        GET api/room-types AR
        POST api/room-types A
        GET api/rooms AR
        POST api/rooms A
        GET api/rooms/{id:int} AR
        PUT api/rooms/{id:int} A
        DELETE api/rooms/{id:int} A
        PUT api/rooms/{id:int}/services A
        PATCH api/rooms/{id:int}/status A
        GET api/search AR
        GET api/service-categories AR
        POST api/service-categories A
        GET api/services ART
        POST api/services A
        GET api/services/{id:int} ART
        PUT api/services/{id:int} A
        DELETE api/services/{id:int} A
        PUT api/services/{id:int}/therapists A
        GET api/settings/tenant AR
        PUT api/settings/tenant A
        GET api/therapists AR
        POST api/therapists A
        GET api/therapists/{id:int} ART
        PUT api/therapists/{id:int} A
        DELETE api/therapists/{id:int} A
        GET api/therapists/{id:int}/appointments ART
        GET api/therapists/{id:int}/schedule ART
        PUT api/therapists/{id:int}/schedule A
        PUT api/therapists/{id:int}/services A
        POST api/therapists/{id:int}/time-off A
        DELETE api/therapists/{id:int}/time-off/{timeOffId:int} A
        GET api/transactions AR
        POST api/transactions AR
        POST api/transactions/quote AR
        GET api/transactions/{id:int} AR
        GET api/transactions/{id:int}/receipt AR
        POST api/transactions/{id:int}/cancel AR
        POST api/transactions/{id:int}/pay AR
        POST api/transactions/{id:int}/refund A
        GET api/users A
        POST api/users A
        PUT api/users/{id:int} A
        POST api/users/{id:int}/reset-password A
        PATCH api/users/{id:int}/status A
        """);

    private static Dictionary<string, string> Read(string table) => table
        .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
        .ToDictionary(line => line[..line.LastIndexOf(' ')], line => line[(line.LastIndexOf(' ') + 1)..]);

    [Fact]
    public async Task Every_route_admits_exactly_the_roles_listed_for_it()
    {
        await using var factory = new ApiFactory(db.ConnectionString);
        var tenant = await CreateTenant(db);
        var clients = new Dictionary<char, HttpClient>();
        foreach (var (letter, role, tenantId) in new (char, string, int?)[]
                 { ('S', "SuperAdmin", null), ('A', "SpaAdmin", tenant), ('R', "Receptionist", tenant), ('T', "Therapist", tenant) })
        {
            clients[letter] = factory.CreateSecureClient();
            await SignIn(clients[letter], await CreateUser(db, role, tenantId));
        }
        var anonymous = factory.CreateSecureClient();

        var routes = factory.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>()
            .Where(e => e.Metadata.GetMetadata<ControllerActionDescriptor>() is { } action
                        && action.ControllerTypeInfo.Assembly == typeof(Program).Assembly)
            .SelectMany(e => e.Metadata.GetMetadata<HttpMethodMetadata>()!.HttpMethods
                .Select(method => (Method: method, Template: e.RoutePattern.RawText!.TrimStart('/'))))
            .Where(r => !r.Template.StartsWith("api/auth"))
            .ToList();
        var problems = routes.Select(r => $"{r.Method} {r.Template}").Where(key => !Allowed.ContainsKey(key))
            .Select(key => $"not listed: {key}").ToList();

        foreach (var (method, template) in routes.Where(r => Allowed.ContainsKey($"{r.Method} {r.Template}")))
        {
            // An id that exists nowhere, so nothing is changed: only the door is being tested.
            var path = "/" + System.Text.RegularExpressions.Regex.Replace(template, @"\{[^}]+\}", "999999");
            HttpRequestMessage Request() => new(new HttpMethod(method), path)
            {
                Content = method == "GET" ? null : new StringContent("{}", Encoding.UTF8, "application/json"),
            };

            if ((await anonymous.SendAsync(Request())).StatusCode != HttpStatusCode.Unauthorized)
                problems.Add($"open to strangers: {method} {template}");
            foreach (var (letter, client) in clients)
            {
                var status = (await client.SendAsync(Request())).StatusCode;
                var admitted = status != HttpStatusCode.Forbidden;
                if (admitted != Allowed[$"{method} {template}"].Contains(letter) || (int)status >= 500)
                    problems.Add($"{letter} on {method} {template}: {(int)status}");
            }
        }

        Assert.True(problems.Count == 0, string.Join("\n", problems));
    }
}
