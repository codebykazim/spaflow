using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;

namespace SpaFlow.Tests.Integration;

[ApiController]
[Route("api/test-only")]
[Microsoft.AspNetCore.Authorization.AllowAnonymous]
public sealed class ThrowingController : ControllerBase
{
    [HttpGet("throw")]
    public IActionResult Throw() => throw new InvalidOperationException("secret internal detail");
}

public class ErrorHandlingTests
{
    [Fact]
    public async Task Unhandled_exceptions_become_problem_details_without_internals()
    {
        await using var factory = new ApiFactory("Server=unused");

        var response = await factory.CreateClient().GetAsync("/api/test-only/throw");
        var text = await response.Content.ReadAsStringAsync();
        var body = JsonDocument.Parse(text).RootElement;

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal("server.unexpected_error", body.GetProperty("code").GetString());
        Assert.False(string.IsNullOrEmpty(body.GetProperty("traceId").GetString()));
        Assert.DoesNotContain("secret internal detail", text);
        Assert.DoesNotContain("InvalidOperationException", text);
    }
}
