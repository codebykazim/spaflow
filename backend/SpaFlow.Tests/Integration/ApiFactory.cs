using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace SpaFlow.Tests.Integration;

public sealed class ApiFactory(string connectionString, Dictionary<string, string>? settings = null)
    : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Production");
        builder.UseSetting("ConnectionStrings:SpaFlow", connectionString);
        builder.UseSetting("Jwt:SigningKey", Convert.ToBase64String(Guid.NewGuid().ToByteArray()) + "-test-only-signing-key");
        builder.UseSetting("Auth:StatusCacheSeconds", "0");
        builder.UseSetting("Auth:LoginsPerMinute", "1000");
        foreach (var (key, value) in settings ?? [])
            builder.UseSetting(key, value);
        // Adds controllers that exist only for tests.
        builder.ConfigureTestServices(services =>
            services.AddControllers().AddApplicationPart(typeof(ApiFactory).Assembly));
    }

    /// <summary>HTTPS so that the Secure refresh cookie is sent back.</summary>
    public HttpClient CreateSecureClient() =>
        CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
}
