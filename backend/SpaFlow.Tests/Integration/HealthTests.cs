using System.Net;
using System.Net.Http.Json;
using Microsoft.Data.SqlClient;

namespace SpaFlow.Tests.Integration;

public class HealthTests(TestDatabase database) : IClassFixture<TestDatabase>
{
    private sealed record Check(string Name, string Status);
    private sealed record Health(string Status, Check[] Checks);

    [Fact]
    public async Task Ready_is_healthy_when_the_database_answers()
    {
        await using var factory = new ApiFactory(database.ConnectionString);

        var response = await factory.CreateClient().GetAsync("/health/ready");
        var body = await response.Content.ReadFromJsonAsync<Health>();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Healthy", body!.Status);
        Assert.Equal(new Check("database", "Healthy"), Assert.Single(body.Checks));
    }

    [Fact]
    public async Task Ready_returns_503_without_error_details_when_the_database_is_unreachable()
    {
        var broken = new SqlConnectionStringBuilder(database.ConnectionString)
        {
            InitialCatalog = "SpaFlow_DoesNotExist",
            ConnectTimeout = 2,
        }.ConnectionString;
        await using var factory = new ApiFactory(broken);

        var response = await factory.CreateClient().GetAsync("/health/ready");
        var text = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Contains("\"Unhealthy\"", text);
        Assert.DoesNotContain("SpaFlow_DoesNotExist", text);
    }

    [Fact]
    public async Task Live_does_not_depend_on_the_database()
    {
        await using var factory = new ApiFactory("Server=nowhere.invalid;Connect Timeout=1");

        var response = await factory.CreateClient().GetAsync("/health/live");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }
}
