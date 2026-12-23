using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace SpaFlow.Api;

public static class HealthResponseWriter
{
    // Names and statuses only: exception text could reveal server or database names.
    public static Task WriteAsync(HttpContext context, HealthReport report) =>
        context.Response.WriteAsJsonAsync(new
        {
            status = report.Status.ToString(),
            checks = report.Entries.Select(e => new { name = e.Key, status = e.Value.Status.ToString() }),
        });
}
